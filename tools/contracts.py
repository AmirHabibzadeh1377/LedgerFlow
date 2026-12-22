from pathlib import Path
import json
root=Path(__file__).resolve().parents[1]
ops=[]
controllers={}
for line in (root/'docs/ledgerflow/API.txt').read_text().splitlines():
    parts=line.split()
    if len(parts)==1:
        controller=line
        controllers[controller]=[]
        continue
    verb,path,name,scope,*fields,status,dto=parts
    ops.append(dict(controller=controller,verb=verb,path=path,name=name,scope=scope,fields=[] if fields==['-'] else fields,status=int(status),dto=dto))
    controllers[controller].append(f' [Http{verb.title()}("{path}", Name="{name}")] public Task<IActionResult> {name}()=>Dispatch("{name}");')
code='using Microsoft.AspNetCore.Mvc;\nnamespace LedgerFlow.Api;\n'
for k,actions in controllers.items():
    code+=f'[ApiController,Route("api/v1")] public sealed class {k}Controller(EndpointService service): Gateway(service){{\n'+'\n'.join(actions)+'\n}\n'
(root/'src/LedgerFlow.Api/Controllers.g.cs').write_text(code)
data=json.dumps(ops,indent=1)
(root/'web/admin/src').mkdir(exist_ok=True,parents=True)
(root/'web/admin/src/operations.ts').write_text('export const operations='+data+';\n')
(root/'src/LedgerFlow.Contracts/catalog.json').write_text(data)
