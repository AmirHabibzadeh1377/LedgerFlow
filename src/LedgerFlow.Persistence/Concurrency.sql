-- Allow posting under the shared gate only with both account locks.
DECLARE @body nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID('Accounting.PostEntry'));
IF @body IS NULL THROW 51510,'Missing posting procedure',1;
SET @body=REPLACE(@body,'CREATE PROCEDURE Accounting.PostEntry','ALTER PROCEDURE Accounting.PostEntry');
SET @body=REPLACE(@body,'APPLOCK_MODE(''public'',''LedgerFlow:serial'',''Transaction'')<>''Exclusive''','APPLOCK_MODE(''public'',''LedgerFlow:serial'',''Transaction'') NOT IN (''Shared'',''Exclusive'')');
SET @body=REPLACE(@body,'IF @kind=''Withdrawal''',N'IF APPLOCK_MODE(''public'',''LedgerFlow:serial'',''Transaction'')=''Shared''
 AND (APPLOCK_MODE(''public'',concat(''account:'',lower(convert(varchar(36),@dr))),''Transaction'')<>''Exclusive''
 OR APPLOCK_MODE(''public'',concat(''account:'',lower(convert(varchar(36),@cr))),''Transaction'')<>''Exclusive'')
 THROW 51511,''Missing account locks'',1;
 IF @kind=''Withdrawal''');
SET @body=REPLACE(@body,'SELECT @amount=NetMinor',N'IF APPLOCK_MODE(''public'',''LedgerFlow:serial'',''Transaction'')<>''Exclusive'' THROW 51512,''Batch requires an exclusive lock'',1;
 SELECT @amount=NetMinor');
IF charindex('Missing account locks',@body)=0 THROW 51510,'Unrecognized posting procedure',1;
EXEC sp_executesql @body;
