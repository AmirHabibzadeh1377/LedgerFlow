# Use only the sandbox Compose stack. This stops and recreates its containers while retaining volumes.
param([switch]$UseLocalImages)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Set-Location $root
New-Item -ItemType Directory -Force .local | Out-Null
if($UseLocalImages){
 if(!(Test-Path deploy/.env)){throw 'Initialize deploy/.env before using existing images'}
 docker compose -f deploy/compose.yaml -f deploy/compose.ci.yaml up -d --no-build
 if($LASTEXITCODE){throw 'Compose startup failed'}
}else{
 & "$root/deploy/bootstrap.ps1" -NoEnrollment -Acceptance
}
Set-Location $root
$config=Get-Content deploy/.env -Raw | ConvertFrom-StringData
$env:TestSql="Server=127.0.0.1,11433;Database=LedgerFlowSyntheticStack$([guid]::NewGuid().ToString('N'));User ID=sa;Password=$($config.SA_PASSWORD);TrustServerCertificate=True"
$env:TestBroker="amqp://ledger:$($config.MQ_PASSWORD)@127.0.0.1:15673/"
$env:LedgerHttp='1'
$env:CoverageFile="$root/.local/stack-coverage.txt"
Set-Content $env:CoverageFile ''
function Assert-Passed([string]$step){if($LASTEXITCODE){throw "$step failed"}}
try{
 curl.exe -kfsS --retry 30 --retry-delay 4 --retry-all-errors https://localhost:8443/health/ready
 Assert-Passed 'Readiness'
 dotnet restore --locked-mode
 Assert-Passed 'Restore'
 dotnet test -c Release --no-restore
 Assert-Passed 'Core suite'
 python tools/coverage.py $env:CoverageFile
 Assert-Passed 'HTTP coverage'
 Remove-Item Env:CoverageFile
 python tools/broker-recovery.py
 Assert-Passed 'Broker and restart checks'
 & "$root/tools/reconcile.ps1"
 $env:TestSql=$env:TestSql.Replace('SyntheticStack','SyntheticTransport')
 dotnet test tests/LedgerFlow.IntegrationTests -c Release --no-build --filter Category=Transport -p:RunSettingsFilePath=
 Assert-Passed 'AMQP redelivery'
 $env:BASE_URL='https://localhost:8443'
 $env:EDGE='1'
 $env:LEDGER_STAFF_TEST='1'
 Set-Location web/admin
 node node_modules/@playwright/test/cli.js test --workers=1 --reporter=list
 Assert-Passed 'Playwright'
 Set-Location $root
 $env:TestSql=$env:TestSql.Replace('SyntheticTransport','SyntheticLoad')
 $env:LoadReport="$root/docs/load-sql2022.json"
 dotnet test tests/LedgerFlow.IntegrationTests -c Release --no-build --filter Category=Load -p:RunSettingsFilePath=
 Assert-Passed 'HTTP load'
}finally{
 Set-Location $root
 Remove-Item Env:TestSql,Env:TestBroker,Env:LedgerHttp,Env:CoverageFile,Env:BASE_URL,Env:EDGE,Env:LEDGER_STAFF_TEST,Env:LoadReport -ErrorAction SilentlyContinue
}
