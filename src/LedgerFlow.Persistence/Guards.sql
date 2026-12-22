DENY DELETE ON Transactions TO LedgerRuntime;
DENY DELETE ON BalanceHolds TO LedgerRuntime;
DENY DELETE ON Wallets TO LedgerRuntime;
DENY DELETE ON Accounts TO LedgerRuntime;
DENY UPDATE,DELETE ON Items TO LedgerRuntime;
DENY UPDATE,DELETE ON IdempotencyKeys TO LedgerRuntime;
DENY UPDATE,DELETE ON Permissions TO LedgerRuntime;
DENY UPDATE,DELETE ON Currencies TO LedgerRuntime;
DENY UPDATE,DELETE ON StatementRows TO LedgerRuntime;
DENY DELETE ON ProviderEvents TO LedgerRuntime;
DENY DELETE ON Batches TO LedgerRuntime;
DENY DELETE ON Discrepancies TO LedgerRuntime;
DENY DELETE ON Runs TO LedgerRuntime;
DENY DELETE ON PaymentAttempts TO LedgerRuntime;
DENY DELETE ON OutboxMessages TO LedgerRuntime;
DENY DELETE ON InboxMessages TO LedgerRuntime;
DENY INSERT,UPDATE,DELETE ON __EFMigrationsHistory TO LedgerRuntime;
GO
CREATE TRIGGER ZeroBalance ON WalletBalances AFTER INSERT AS
IF EXISTS(select 1 from inserted where PostedMinor<>0 or HeldMinor<>0)
 THROW 51500,'New wallets must start empty',1;
GO
CREATE TRIGGER FinalTransactions ON Transactions AFTER UPDATE AS
IF EXISTS(select 1 from deleted where Status in ('Posted','Failed','Cancelled'))
 THROW 51501,'Final transaction is immutable',1;
GO
CREATE TRIGGER ProtectWalletOwner ON Wallets AFTER UPDATE AS
IF UPDATE(UserId) OR UPDATE(Currency)
 THROW 51502,'Wallet owner and currency are immutable',1;
