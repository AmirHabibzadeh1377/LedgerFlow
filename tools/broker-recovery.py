"""Run against the isolated CI Compose stack only. Never accepts an external host."""
import base64,json,ssl,subprocess,time,uuid,urllib.request
from pathlib import Path
deploy=Path(__file__).resolve().parents[1]/'deploy'
def compose(*args):
    subprocess.run(['docker','compose',*args],cwd=deploy,check=True)
base='https://localhost:8443/api/v1/'
headers={'Content-Type':'application/json'}
# The ephemeral nginx container issues a localhost certificate.
opener=urllib.request.build_opener(urllib.request.ProxyHandler({}),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def call(path,body=None,key=None):
    data=None if body is None else json.dumps(body).encode()
    request=urllib.request.Request(base+path,data=data,headers={**headers,'Idempotency-Key':key or str(uuid.uuid4())})
    with opener.open(request,timeout=10) as response:
        return json.load(response)
def management(path,body=None):
    password=next(s.partition('=')[2] for s in (deploy/'.env').read_text().splitlines() if s.startswith('MQ_PASSWORD='))
    auth=base64.b64encode(('ledger:'+password).encode()).decode()
    request=urllib.request.Request('http://127.0.0.1:15672/api/'+path,data=None if body is None else json.dumps(body).encode(),headers={'Authorization':'Basic '+auth,'Content-Type':'application/json'})
    with opener.open(request,timeout=10) as response:
        return json.load(response)
for attempt in range(60):
    try:
        management('queues/%2F/ledger')
        break
    except OSError:
        time.sleep(1)
else:
    raise RuntimeError('Worker queue missing')
before=management('queues/%2F/ledger.dead').get('messages',0)
assert management('exchanges/%2F/amq.default/publish',dict(properties={},routing_key='ledger',payload='invalid envelope',payload_encoding='string'))['routed']
for attempt in range(45):
    if management('queues/%2F/ledger.dead').get('messages',0)>before:
        break
    time.sleep(1)
else:
    raise RuntimeError('Malformed envelope did not reach DLQ')
credentials=dict(email=str(uuid.uuid4())+'@example.invalid',password=uuid.uuid4().hex)
call('auth/register',credentials)
headers['Authorization']='Bearer '+call('auth/login',credentials)['accessToken']
key=str(uuid.uuid4())
wallet=call('wallets',dict(currency='IRR'),key)['id']
def check_logs():
    logs=subprocess.check_output(['docker','compose','logs','--no-color','api','web','worker'],cwd=deploy)
    sensitive=[credentials['password'],headers['Authorization'].split()[1],key]
    sensitive.extend(line.split('=',1)[1] for line in (deploy/'.env').read_text().splitlines() if '=' in line)
    assert not any(value and value.encode() in logs for value in sensitive), 'Credential material in service logs'
compose('stop','rabbitmq','redis')
try:
    assert len(call('wallets/currencies')['items'])==2
    tx=call('deposits',dict(walletId=wallet,amountMinor='500',currency='IRR',reference='offline'))
    assert tx['status']=='Pending'
    assert call('wallets/'+wallet+'/balance')['postedMinor']=='0'
finally:
    compose('start','rabbitmq','redis')
for i in range(90):
    status=call('deposits/'+tx['id'])
    if status['status']=='Processing':
        break
    time.sleep(1)
assert status['status']=='Processing' and status['providerRef']
assert call('wallets/'+wallet+'/balance')['postedMinor']=='0'
assert len(call('transactions/'+tx['id']+'/timeline')['items'])==2
print('Broker backlog dispatched exactly once. Redis outage did not block the SQL transaction.')
check_logs()
# Recreate services with the same named volumes. Do not remove any data.
compose('stop','web','api','worker','sql')
compose('-f','compose.yaml','-f','compose.ci.yaml','up','-d','--force-recreate','sql','migrator','api','worker','web')
for attempt in range(90):
    try:
        assert call('wallets/'+wallet)['id']==wallet
        break
    except OSError:
        time.sleep(1)
else:
    raise RuntimeError('Restart failed to restore the wallet or session')
assert call('wallets',dict(currency='IRR'),key)['id']==wallet
assert call('deposits/'+tx['id'])['providerRef']==status['providerRef']
assert len(call('wallets/currencies')['items'])==2
try:
    call('deposits',dict(walletId=wallet,amountMinor='500',currency='IRR',reference='offline'))
except urllib.error.HTTPError as error:
    assert error.code==409 and json.load(error)['code']=='REFERENCE_EXISTS'
else:
    raise AssertionError('Reference accepted twice')
assert len(call('deposits')['items'])==1
check_logs()
print('T15 and T48: persisted reference, idempotency key and provider identity survived recreation.')
