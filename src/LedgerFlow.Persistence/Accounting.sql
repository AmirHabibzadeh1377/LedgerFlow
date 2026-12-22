CREATE TABLE Wallets(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, UserId uniqueidentifier references AspNetUsers not null,Currency char(3) not null references Currencies(Code),Status nvarchar(10) not null check(Status in ('Active','Frozen','Closed')),ClosedAt datetime2,unique(UserId,Currency),unique(Id,Currency));
CREATE TABLE WalletBalances(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, WalletId uniqueidentifier references Wallets unique not null,PostedMinor bigint not null default 0,HeldMinor bigint not null default 0,check(HeldMinor>=0 and PostedMinor between HeldMinor and 1000000000000000));
CREATE TABLE WalletLimits(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, WalletId uniqueidentifier references Wallets unique,PerTransferMinor bigint,DailyMinor bigint,check(PerTransferMinor>0 and PerTransferMinor<=DailyMinor));
CREATE TABLE Transactions(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, Type nvarchar(16) not null,Status nvarchar(16) not null check(Status in ('Pending','Processing','Posted','Unknown','Failed','Cancelled')),ActorId uniqueidentifier references AspNetUsers,SourceWalletId uniqueidentifier references Wallets,DestinationWalletId uniqueidentifier references Wallets,AmountMinor bigint not null check(AmountMinor between 1 and 1000000000000),Currency char(3) not null references Currencies(Code),Reference nvarchar(64) collate Latin1_General_100_BIN2 not null,ParentId uniqueidentifier references Transactions,Reason nvarchar(400),PostedAt datetime2,FinalAt datetime2,unique(ActorId,Type,Reference),
check((Type='Deposit' and SourceWalletId is null and DestinationWalletId is not null and ParentId is null) or (Type='Withdrawal' and SourceWalletId is not null and DestinationWalletId is null and ParentId is null) or (Type in ('Transfer','Refund','Reversal') and SourceWalletId is not null and DestinationWalletId is not null and SourceWalletId<>DestinationWalletId and ((Type='Transfer' and ParentId is null) or (Type<>'Transfer' and ParentId is not null)))));
CREATE UNIQUE INDEX UX_Reversal ON Transactions(ParentId) where Type='Reversal' and Status='Posted';
CREATE INDEX IX_Source ON Transactions(SourceWalletId,CreatedAt,Id) include(AmountMinor,Status,Type);
CREATE INDEX IX_Destination ON Transactions(DestinationWalletId,CreatedAt,Id) include(AmountMinor,Status,Type);
CREATE INDEX IX_Parent ON Transactions(ParentId,Type,Status);
CREATE INDEX IX_Posted ON Transactions(Status,Currency,PostedAt,Id);
CREATE TABLE BalanceHolds(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, WalletId uniqueidentifier references Wallets not null,WithdrawalTransactionId uniqueidentifier references Transactions,AmountMinor bigint not null check(AmountMinor between 1 and 1000000000000),Kind nvarchar(12),Status nvarchar(12) check(Status in ('Active','Expired','Released','Consumed')),Reason nvarchar(400),ExpiresAt datetime2,EndedAt datetime2,check((Kind='Manual' and ExpiresAt is not null and WithdrawalTransactionId is null) or (Kind='Withdrawal' and ExpiresAt is null and WithdrawalTransactionId is not null)));
CREATE UNIQUE INDEX UX_reserved ON BalanceHolds(WithdrawalTransactionId) where WithdrawalTransactionId is not null;
CREATE INDEX IX_active ON BalanceHolds(WalletId,Status);
CREATE INDEX IX_expiry ON BalanceHolds(Status,ExpiresAt);
CREATE TABLE Batches(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(),UpdatedAt datetime2 not null default sysutcdatetime(),RowVersion rowversion, Currency char(3) not null references Currencies(Code),Cutoff datetime2,Status nvarchar(16) check(Status in ('Draft','Approved','Processing','Completed','Failed')),NetMinor decimal(38,0),CreatedBy uniqueidentifier references AspNetUsers,ApprovedBy uniqueidentifier references AspNetUsers,ApprovedAt datetime2,CompletedAt datetime2,FailureCode nvarchar(48),check(CreatedBy<>ApprovedBy));
CREATE TABLE Items(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(), BatchId uniqueidentifier references Batches,TransactionId uniqueidentifier references Transactions unique,SignedMinor bigint);
CREATE TABLE Accounts(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(), Code nvarchar(64) unique,Kind nvarchar(20),Currency char(3) not null references Currencies(Code),WalletId uniqueidentifier,unique(Id,Currency),foreign key(WalletId,Currency) references Wallets(Id,Currency),check((Kind='Liability' and WalletId is not null) or (Kind in ('Bank','GatewayClearing') and WalletId is null)));
CREATE UNIQUE INDEX UX_wallet ON Accounts(WalletId) where WalletId is not null;
CREATE UNIQUE INDEX UX_control ON Accounts(Currency,Kind) where WalletId is null;
INSERT Accounts(Code,Kind,Currency) select concat(k,'-',Code),k,Code from Currencies cross join(values('Bank'),('GatewayClearing'))a(k);
CREATE TABLE JournalEntries(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(), TransactionId uniqueidentifier references Transactions,SettlementId uniqueidentifier references Batches,Currency char(3) not null references Currencies(Code),PostedAt datetime2 not null,CorrelationId nvarchar(128),unique(Id,Currency),check((TransactionId is null and SettlementId is not null) or (TransactionId is not null and SettlementId is null)));
CREATE UNIQUE INDEX UX_transaction ON JournalEntries(TransactionId) where TransactionId is not null;
CREATE UNIQUE INDEX UX_settlement ON JournalEntries(SettlementId) where SettlementId is not null;
CREATE INDEX IX_history ON JournalEntries(Currency,PostedAt,Id);
CREATE TABLE JournalLines(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(), EntryId uniqueidentifier not null,[LineNo] smallint not null check([LineNo] in (1,2)),AccountId uniqueidentifier not null,Currency char(3) not null references Currencies(Code),Side nvarchar(6) not null check(Side in ('Debit','Credit')),AmountMinor bigint not null check(AmountMinor between 1 and 1000000000000),unique(EntryId,[LineNo]),unique(EntryId,Side),foreign key(EntryId,Currency) references JournalEntries(Id,Currency),foreign key(AccountId,Currency) references Accounts(Id,Currency));
CREATE INDEX IX_account ON JournalLines(AccountId,EntryId) include(Side,AmountMinor);
CREATE TABLE IdempotencyKeys(Id uniqueidentifier primary key default newid(),CreatedAt datetime2 not null default sysutcdatetime(), ActorId uniqueidentifier references AspNetUsers,Operation nvarchar(64),RequestKey uniqueidentifier,Fingerprint binary(32),ResponseStatus int,ResponseJson nvarchar(max),Location nvarchar(512),ResourceId uniqueidentifier,Tag nvarchar(64),unique(ActorId,Operation,RequestKey));
GO
CREATE SCHEMA Accounting
GO
CREATE PROCEDURE Accounting.PostEntry @tx uniqueidentifier=null,@batch uniqueidentifier=null,@now datetime2,@trace nvarchar(128)
AS
BEGIN
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT=0 OR APPLOCK_MODE('public','LedgerFlow:serial','Transaction')<>'Exclusive' THROW 51000,'Transaction lock required',1;
DECLARE @entry uniqueidentifier=newid(),@amount bigint,@src uniqueidentifier,@dst uniqueidentifier,@dr uniqueidentifier,@cr uniqueidentifier,@currency char(3),@kind nvarchar(16);
IF @tx IS NOT NULL AND @batch IS NULL
BEGIN
 SELECT @amount=AmountMinor,@src=SourceWalletId,@dst=DestinationWalletId,@currency=Currency,@kind=Type FROM Transactions WHERE Id=@tx and ((Type in ('Deposit','Withdrawal') and Status in ('Processing','Unknown')) or (Type in ('Refund','Transfer','Reversal') and Status='Pending'));
 SELECT @dr=Id from Accounts where Currency=@currency and (WalletId=@src or (@src is null and Kind='GatewayClearing'));
 SELECT @cr=Id from Accounts where Currency=@currency and (WalletId=@dst or (@dst is null and Kind='GatewayClearing'));
 IF @kind='Withdrawal'
 BEGIN
 UPDATE BalanceHolds set Status='Consumed',EndedAt=@now,UpdatedAt=@now where WithdrawalTransactionId=@tx and Status='Active' and AmountMinor=@amount and WalletId=@src;
 IF @@ROWCOUNT<>1 THROW 51000,'Invalid hold',1;
 END
 IF @src is not null
 BEGIN
 DECLARE @held bigint=iif(@kind='Withdrawal',@amount,0);
 UPDATE WalletBalances set PostedMinor=PostedMinor-@amount,HeldMinor=HeldMinor-@held,UpdatedAt=@now where WalletId=@src and PostedMinor-HeldMinor+@held>=@amount;
 IF @@ROWCOUNT<>1 THROW 51001,'Insufficient funds',1;
 END
 IF @dst is not null
 BEGIN
 UPDATE WalletBalances set PostedMinor=PostedMinor+@amount,UpdatedAt=@now where WalletId=@dst and PostedMinor<=1000000000000000-@amount;
 IF @@ROWCOUNT<>1 THROW 51002,'Capacity exceeded',1;
 END
END
ELSE IF @batch IS NOT NULL AND @tx IS NULL
BEGIN
 SELECT @amount=NetMinor,@currency=Currency from Batches where Id=@batch and Status='Processing' and NetMinor=(select sum(cast(SignedMinor as decimal(38,0))) from Items where BatchId=@batch);
 SELECT @dr=Id from Accounts where Currency=@currency and Kind=iif(@amount>0,'Bank','GatewayClearing');
 SELECT @cr=Id from Accounts where Currency=@currency and Kind=iif(@amount>0,'GatewayClearing','Bank');
 SET @amount=abs(@amount);
END
IF @amount is null or @amount<=0 or @dr is null or @cr is null or @dr=@cr THROW 51000,'Invalid entry',1;
INSERT JournalEntries(Id,CreatedAt,TransactionId,SettlementId,Currency,PostedAt,CorrelationId) values(@entry,@now,@tx,@batch,@currency,@now,@trace);
INSERT JournalLines(CreatedAt,EntryId,[LineNo],AccountId,Currency,Side,AmountMinor) values(@now,@entry,1,@dr,@currency,'Debit',@amount),(@now,@entry,2,@cr,@currency,'Credit',@amount);
END
GO
CREATE ROLE LedgerRuntime;
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO LedgerRuntime;
DENY INSERT, UPDATE, DELETE ON JournalLines TO LedgerRuntime;
DENY INSERT, UPDATE, DELETE ON JournalEntries TO LedgerRuntime;
DENY UPDATE,DELETE ON AuditLogs TO LedgerRuntime;
DENY DELETE ON WalletBalances TO LedgerRuntime;
DENY UPDATE ON WalletBalances(PostedMinor) TO LedgerRuntime;
GRANT EXECUTE ON Accounting.PostEntry TO LedgerRuntime;
