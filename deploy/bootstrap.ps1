param([switch]$NoEnrollment,[switch]$Acceptance)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function New-DemoSecret { 'Lf9!'+[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) }
if(!(Test-Path .env)){
 @("SA_PASSWORD=$(New-DemoSecret)","APP_PASSWORD=$(New-DemoSecret)","JWT_KEY=$(New-DemoSecret)","MQ_PASSWORD=$((New-DemoSecret).Replace('!','a'))")|Set-Content .env
}
if($Acceptance){
 docker compose -f compose.yaml -f compose.ci.yaml up -d --build
}else{
 docker compose up -d --build
}
if($LASTEXITCODE){throw 'Compose startup failed'}
if(!$NoEnrollment){docker compose exec api dotnet LedgerFlow.Api.dll demo}
