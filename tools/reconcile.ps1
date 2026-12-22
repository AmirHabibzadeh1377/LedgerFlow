$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Get-Content -LiteralPath "$PSScriptRoot/reconcile.sql" -Raw |
  docker compose -f "$root/deploy/compose.yaml" exec -T sql sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d LedgerFlowSynthetic -b -W'
if ($LASTEXITCODE) { throw 'Ledger verification failed' }
