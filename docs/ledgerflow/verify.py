from pathlib import Path
import re
root=Path(__file__).parent
controllers=set()
ops=set()
routes=set()
for line in (root/'API.txt').read_text(encoding='utf8').splitlines():
    parts=line.split()
    if len(parts)==1:
        assert line not in controllers
        controllers.add(line)
        continue
    verb,path,op,scope,*fields,status,dto=parts
    key=(verb,re.sub(r'{[^}]+}','{}',path))
    assert verb in ('GET','POST','PUT','DELETE') and key not in routes
    assert op not in ops and fields and status in {'200','201','202','204'}
    assert (status=='204') == (dto=='-')
    routes.add(key)
    ops.add(op)
tests=re.findall(r'^T(\d+) \|', (root/'TESTS.md').read_text(encoding='utf8'),re.M)
assert (len(controllers),len(ops))==(15,82)
assert list(map(int,tests))==list(range(1,51))
print('15 controllers, 82 distinct operations, 50 additional cases. Specification checks only.')
# Reference balances: positive = debit, negative = credit.
from collections import Counter
ledger=Counter()
debits=credits=0
for dr,cr,amount,expected in [
    ('Clearing','A',10000000,(10000000,0)),
    ('A','B',3000000,(7000000,3000000)),
    ('B','A',1000000,(8000000,2000000)),
    ('A','Clearing',1500000,(6500000,2000000)),
    ('Bank','Clearing',8500000,(6500000,2000000))]:
    ledger[dr]+=amount
    ledger[cr]-=amount
    debits+=amount
    credits+=amount
    assert (-ledger['A'],-ledger['B'])==expected
    assert sum(ledger.values())==0
assert ledger['Bank']==8500000 and ledger['Clearing']==0
assert debits==credits==24000000
print('Reference example balanced.')
