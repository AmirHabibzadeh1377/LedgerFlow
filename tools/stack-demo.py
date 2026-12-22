"""Exercise the local Compose services with disposable synthetic identities."""
import base64, datetime, hashlib, hmac, json, os, secrets, ssl, struct, subprocess, time, urllib.error, urllib.request, uuid
from pathlib import Path
from urllib.parse import urlparse, parse_qs

root = Path(__file__).resolve().parents[1]
def guid():
    return str(uuid.uuid4())

def now():
    return datetime.datetime.now(datetime.timezone.utc).isoformat().replace('+00:00','Z')

def otp(key):
    step = struct.pack('>Q', int(time.time())//30)
    value = hmac.new(base64.b32decode(key), step, hashlib.sha1).digest()
    start = value[-1] & 15
    return f'{(int.from_bytes(value[start:start+4],"big") & 0x7fffffff)%1000000:06}'

opener = urllib.request.build_opener(urllib.request.ProxyHandler({}),urllib.request.HTTPSHandler(context=ssl._create_unverified_context()))
def api(token,path,data=None,key=None):
    headers = {'Content-Type':'application/json','Idempotency-Key':key or guid()}
    if token: headers['Authorization']='Bearer '+token
    url = 'https://localhost:8443/api/v1/'+path
    req = urllib.request.Request(url, data=None if data is None else json.dumps(data).encode(),headers=headers)
    try:
        with opener.open(req,timeout=20) as res:
            return json.load(res)
    except urllib.error.HTTPError as error:
        print(path,error.code,json.load(error).get('code'))
        raise

def account(role):
    email = guid()+'@example.invalid'
    password = secrets.token_hex(24)
    fields = dict(email=email,password=password)
    if role=='Customer':
        api(None,'auth/register',fields)
    else:
        with subprocess.Popen(['docker','compose','exec','-T','api','dotnet','LedgerFlow.Api.dll','enroll',role,email],
                              cwd=root/'deploy',text=True,stdin=subprocess.PIPE,stdout=subprocess.PIPE) as proc:
            proc.stdin.write(password+'\n')
            proc.stdin.flush()
            for line in proc.stdout:
                if 'otpauth://' in line:
                    secret = parse_qs(urlparse(line.split()[-1]).query)['secret'][0]
                    proc.stdin.write(otp(secret)+'\n')
                    proc.stdin.flush()
                    break
            proc.stdin.close()
            assert proc.wait(timeout=45)==0
    login=api(None,'auth/login',fields)
    if role!='Customer':
        assert login['mfaRequired'] and 'accessToken' not in login
        login=api(None,'auth/mfa/verify',dict(challengeId=login['challengeId'],code=otp(secret)))
    return login['accessToken']

def poll(token,path,status):
    for _ in range(80):
        result=api(token,path)
        if result['status']==status:return result
        time.sleep(0.5)
    raise RuntimeError(path+' did not reach '+status)

def run():
    a,b,sim,f1,f2,auditor=[account(role) for role in ['Customer','Customer','Simulator','Finance','Finance','Auditor']]
    currency='IRR'
    x,y=[api(user,'wallets',dict(currency=currency))['id'] for user in (a,b)]
    start=now()
    def payment(kind,value):
        body=dict(walletId=x,reference=guid(),currency=currency,amountMinor=str(value))
        if kind=='withdrawals':
            body['beneficiaryId']=next(i['beneficiaryId'] for i in api(a,'users/me')['beneficiaries'] if i['currency']==currency)
        path=kind+'/'+api(a,kind,body)['id']
        ref=poll(a,path,'Processing')['providerRef']
        if kind=='withdrawals':
            balance=api(a,'wallets/'+x+'/balance')
            assert (balance['heldMinor'],balance['availableMinor'])==('1500000','6500000')
        api(sim,path+'/simulate',dict(outcome='Success',providerRef=ref))
        tx=poll(a,path,'Posted')
        return dict(type=tx['type'],amountMinor=str(value),providerRef=ref,status='Success',occurredAt=tx['postedAt'])
    deposit=payment('deposits',10000000)
    body=dict(sourceWalletId=x,destinationWalletId=y,currency=currency,amountMinor='3000000',reference=guid())
    key=guid()
    transfer=api(a,'transfers',body,key)
    assert transfer==api(a,'transfers',body,key)
    api(b,'transactions/'+transfer['id']+'/refunds',dict(currency=currency,amountMinor='1000000',reference=guid(),reason='Synthetic refund'))
    withdrawal=payment('withdrawals',1500000)
    assert [api(user,'wallets/'+wallet+'/balance')['postedMinor'] for user,wallet in [(a,x),(b,y)]]==['6500000','2000000']
    end=now()
    time.sleep(1)
    batch=api(f1,'settlements',dict(currency=currency,cutoff=end))
    assert batch['itemCount']==2 and batch['netMinor']=='8500000'
    path='settlements/'+batch['id']
    api(f2,path+'/approve',dict(reason='Reviewed synthetic items'))
    api(f1,path+'/execute',{})
    poll(f1,path,'Completed')
    for count in (0,1):
        rows=[deposit,withdrawal if count==0 else dict(withdrawal,amountMinor='1')]
        statement={'statementId':guid(),'currency':currency,'from':start,'to':end,'rows':rows}
        run_id=api(f1,'reconciliation/imports',statement)['id']
        path='reconciliation/runs/'+run_id
        api(f1,path+'/match',{})
        assert poll(f1,path,'Completed')['counts']=={'matched':2-count,'differences':count}
    totals=api(auditor,'ledger/trial-balance?currency=IRR&asOf='+now())
    assert totals['totalDebitMinor']==totals['totalCreditMinor']
    print('Compose reference demo passed: deposits, duplicate transfer, refund, withdrawal, independent settlement and two reconciliation runs.')
if __name__=='__main__':run()
