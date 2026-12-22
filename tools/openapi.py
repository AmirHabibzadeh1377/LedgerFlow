from contracts import ops,root,json
import re
def ref(t):return {'$ref':'#/components/schemas/'+t}
def schema(k):
    if k in ('roleIds','permissionIds'):return dict(type='array',maxItems=100,uniqueItems=True,items=schema('id'))
    if k=='rows':return dict(type='array',items=ref('StatementRow'),maxItems=5000)
    if k=='lines':return dict(type='array',items=ref('Line'))
    if k in ('accounts','roles','beneficiaries'):return dict(type='array',items=dict(type='string' if k=='roles' else 'object'))
    if k in ('errors','counts','byType','byStatus','expected'):return dict(type='object')
    if k in ('actual',):return {}
    if k in ('statementId','traceId'):return dict(type='string',maxLength=128)
    if k=='id' or k.endswith('Id') or k in ('createdBy','approvedBy'):return dict(type='string',format='uuid')
    if k.endswith('At') or k in ('asOf','at','from','to','cutoff'):return dict(type='string',format='date-time')
    if k in ('current','eligible','mfaEnabled','mfaRequired','isSystem'):return dict(type='boolean')
    if k in ('itemCount','scale','limit'):return dict(type='integer')
    if k=='currency':return dict(type='string',enum=['IRR','USD'])
    if k.endswith('Minor'):return dict(type='string',pattern='^-?[0-9]+$')
    if k in ('reference','providerRef'):return dict(type='string',pattern='^[a-zA-Z0-9_-]{1,64}$')
    return dict(type='string')
def obj(fields):return dict(type='object',properties={k:schema(k) for k in fields})
schemas={}
for row in """User email status roles mfaEnabled beneficiaries
Role name family isSystem permissionIds
Permission code family
Session expiresAt current
Wallet currency status version
Currency code scale
Limits dailyMinor perTransferMinor version
Hold walletId kind amountMinor currency status expiresAt
Transaction type status currency amountMinor reference sourceWalletId destinationWalletId parentId entryId updatedAt postedAt providerRef remainingMinor
Event type at status
Account code kind currency
Entry transactionId settlementId currency postedAt lines
Line accountId side amountMinor
Batch status currency cutoff netMinor itemCount createdBy approvedBy
Item transactionId signedMinor
Run statementId status currency from to counts
Difference kind providerRef expected actual status evidence
Audit actorId action targetId outcome traceId at
:Token accessToken expiresAt
:Challenge challengeId expiresAt mfaRequired
:Setup otpauthUri
:Balance walletId currency postedMinor heldMinor availableMinor asOf
:Quote amountMinor feeMinor totalMinor currency eligible
:Receipt eventId status
:Trial currency asOf accounts totalDebitMinor totalCreditMinor
:Summary currency byType byStatus postedVolumeMinor netFlowMinor
:StatementRow providerRef type amountMinor status occurredAt
:Problem type title status code traceId errors""".splitlines():
    name,*fields=row.split()
    schemas[name.lstrip(':')]=obj(fields if name.startswith(':') else ['id','createdAt']+fields)
schemas['Problem']['properties']['status']={'type':'integer'}
schemas['Token']['required']=['accessToken']
schemas['Challenge']['required']=['challengeId']
schemas['LoginResult']={'oneOf':[ref('Token'),ref('Challenge')]}
def generate(sim):
    paths={}
    examples=['@host = https://localhost:8443']
    for op in ops:
        name,verb,path,fields,dto,scope=[op[k] for k in ('name','verb','path','fields','dto','scope')]
        if not sim and scope=='simulator':continue
        path='/api/v1/'+path
        response=dict(description=dto)
        if dto=='CSV':response['content']={'text/csv':dict(schema=dict(type='string'))}
        elif dto!='-':
            shape=ref(dto)
            if dto.endswith('[]'):shape=dict(type='object',properties=dict(items=dict(type='array',items=ref(dto[:-2])),nextCursor=dict(type=['string','null'])))
            response['content']={'application/json':dict(schema=shape)}
        params=[]
        spec=dict(operationId=name,tags=[op['controller']],parameters=params,responses={str(op['status']):response,'default':dict(description='Error',content={'application/problem+json':dict(schema=ref('Problem'))})})
        paths.setdefault(path,{})[verb.lower()]=spec
        def add(k,where,required=True,kind=None):params.append({'in':where,'name':k,'required':required,'schema':kind or schema(k)})
        for k in re.findall(r'{(\w+)}',path):add(k,'path')
        if scope=='public':spec['security']=[]
        elif scope=='cookie':
            spec['security']=[{'refresh':[]}]
            add('X-CSRF','header');add('Origin','header')
        if name=='SetLimits' or (verb=='POST' and name!='QuoteTransfer' and op['controller'] not in ['Auth','Roles']):add('Idempotency-Key','header',True,schema('id'))
        if verb=='PUT' or name=='DeleteRole':add('If-Match','header')
        if dto.endswith('[]'):add('limit','query',False);add('cursor','query',False)
        if name=='ListTransactions':
            for k in 'type status walletId reference from to currency'.split():add(k,'query',False)
        if verb=='GET':
            for k in fields:add(k,'query')
        elif fields:
            shape=obj(fields);shape.update(required=fields,additionalProperties=False)
            spec['requestBody']=dict(required=True,content={'application/json':dict(schema=shape)})
        url=re.sub(r'{(\w+)}',r'{{\1}}',path)
        if verb=='GET' and fields:url+='?'+'&'.join(k+'={{'+k+'}}' for k in fields)
        examples.extend(['','### '+name,verb+' {{host}}'+url])
        if scope not in ('cookie','public'):examples.append('Authorization: Bearer {{accessToken}}')
        for p in params:
            if p['in']=='header':examples.append(p['name']+': {{'+p['name'].replace('-','')+'}}')
        if verb!='GET' and fields:examples.extend(['Content-Type: application/json','',json.dumps({k:[] if schema(k)['type']=='array' else '{{'+k+'}}' for k in fields})])
    doc=dict(openapi='3.1.0',info=dict(title='LedgerFlow Sandbox',version='1.0.0'),paths=paths,security=[{'bearer':[]}],components=dict(schemas=schemas,securitySchemes={'bearer':dict(type='http',scheme='bearer',bearerFormat='JWT'),'refresh':{'type':'apiKey','name':'refresh','in':'cookie'}}))
    (root/'src/LedgerFlow.Contracts'/('sandbox.json' if sim else 'public.json')).write_text(json.dumps(doc,indent=2)+'\n')
    if sim:(root/'docs/ledgerflow.http').write_text('\n'.join(examples)+'\n')
generate(False)
generate(True)
