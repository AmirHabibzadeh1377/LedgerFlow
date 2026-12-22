param([ValidateSet("Debug","Release")][string]$Configuration="Debug")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Set-Location $root
$env:ASPNETCORE_ENVIRONMENT='Test'
$env:ASPNETCORE_URLS='http://localhost:5281'
$env:Origin='http://localhost:5281'
$env:SigningKey=[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Sql='Server=(localdb)\MSSQLLocalDB;Database=LedgerFlowSyntheticBrowser;Integrated Security=true;TrustServerCertificate=True'
$env:StaticRoot="$root/web/admin/dist/admin/browser"
$env:EDGE='1'
$env:Simulator='true'
$api="src/LedgerFlow.Api/bin/$Configuration/net10.0/LedgerFlow.Api.dll"
dotnet $api migrate
if($LASTEXITCODE){throw 'Migration failed'}
$p=Start-Process dotnet -ArgumentList $api -PassThru -WindowStyle Hidden -RedirectStandardOutput .local/ui.log -RedirectStandardError .local/ui-err.log
try{
 for($i=0;$i -lt 30;$i++){
 if($p.HasExited){throw "API stopped"}
 try{Invoke-RestMethod "$env:ASPNETCORE_URLS/health/ready" | Out-Null;break}catch{Start-Sleep -Seconds 1}
 }
 Set-Location web/admin
 node node_modules/@playwright/test/cli.js test --reporter=list
 if($LASTEXITCODE){throw 'Playwright failed'}
}finally{if(!$p.HasExited){Stop-Process -InputObject $p};Set-Location $root}
