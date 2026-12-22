# LocalDB-only rehearsal. The restore target and files are always new.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Set-Location $root
$id=[guid]::NewGuid().ToString('N')
$source='LedgerFlowSyntheticBrowser'
$target="LedgerFlowRehearsal$id"
$dir=New-Item -ItemType Directory -Path ".local/recovery-$id"
$path=$dir.FullName.Replace("'","''")
$query=@"
IF DB_ID(N'$source') IS NULL OR DB_ID(N'$target') IS NOT NULL THROW 51000,'Unexpected source or target',1;
BACKUP DATABASE [$source] TO DISK=N'$path\sandbox.bak' WITH COPY_ONLY,CHECKSUM;
RESTORE VERIFYONLY FROM DISK=N'$path\sandbox.bak' WITH CHECKSUM;
RESTORE DATABASE [$target] FROM DISK=N'$path\sandbox.bak' WITH CHECKSUM,
 MOVE N'$source' TO N'$path\copy.mdf',
 MOVE N'${source}_log' TO N'$path\copy_log.ldf';
GO
DBCC CHECKDB([$target]) WITH NO_INFOMSGS;
USE [$target];
IF (SELECT count(*) FROM Wallets)<>(SELECT count(*) FROM [$source].dbo.Wallets) THROW 51000,'Wallet count mismatch',1;
IF EXISTS(SELECT 1 FROM JournalEntries e WHERE (SELECT COUNT(*) FROM JournalLines WHERE EntryId=e.Id)<>2 OR (SELECT SUM(IIF(Side='Debit',AmountMinor,-AmountMinor)) FROM JournalLines WHERE EntryId=e.Id)<>0) THROW 51000,'Unbalanced journal',1;
SELECT DB_NAME() RestoredDatabase, COUNT(*) WalletCount FROM Wallets;
"@
sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -Q $query
if($LASTEXITCODE){throw 'Local restore rehearsal failed'}
