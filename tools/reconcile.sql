-- Read-only, local synthetic data only. Report aggregate figures without customer identifiers.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 10000;
IF DB_NAME() <> 'LedgerFlowSynthetic' THROW 51001, 'Expected local LedgerFlowSynthetic database', 1;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRANSACTION;

DECLARE @brokenEntries bigint, @brokenWallets bigint, @brokenPostings bigint, @brokenBatches bigint;

SELECT @brokenEntries=COUNT_BIG(*) FROM (
    SELECT e.Id FROM JournalEntries e LEFT JOIN JournalLines l ON l.EntryId=e.Id
    GROUP BY e.Id
    HAVING COUNT(l.Id)<>2 OR COUNT(DISTINCT l.AccountId)<>2
        OR SUM(CASE WHEN l.Side='Debit' THEN l.AmountMinor ELSE -l.AmountMinor END)<>0
) invalid;

WITH balances AS (
    SELECT a.WalletId, SUM(CASE WHEN l.Side='Credit' THEN CONVERT(decimal(38,0),l.AmountMinor)
        ELSE -CONVERT(decimal(38,0),COALESCE(l.AmountMinor,0)) END) Posted
    FROM Accounts a LEFT JOIN JournalLines l ON a.Id=l.AccountId
    WHERE a.Kind='Liability' GROUP BY a.WalletId
), holds AS (
    SELECT WalletId, SUM(CONVERT(decimal(38,0),AmountMinor)) Held
    FROM BalanceHolds WHERE Status='Active' GROUP BY WalletId
)
SELECT @brokenWallets=COUNT_BIG(*) FROM Wallets w
LEFT JOIN WalletBalances b ON b.WalletId=w.Id
LEFT JOIN balances a ON a.WalletId=w.Id
LEFT JOIN holds h ON h.WalletId=w.Id
WHERE b.Id IS NULL OR a.WalletId IS NULL OR b.PostedMinor<>COALESCE(a.Posted,0)
    OR b.HeldMinor<>COALESCE(h.Held,0) OR b.HeldMinor>b.PostedMinor;

SELECT @brokenPostings=COUNT_BIG(*) FROM Transactions t
LEFT JOIN JournalEntries e ON e.TransactionId=t.Id
LEFT JOIN JournalLines l ON l.EntryId=e.Id AND l.Side='Debit'
WHERE (t.Status='Posted' AND (e.Id IS NULL OR t.AmountMinor<>l.AmountMinor OR t.Currency<>e.Currency))
    OR (t.Status<>'Posted' AND e.Id IS NOT NULL);

SELECT @brokenBatches=COUNT_BIG(*) FROM Batches b
LEFT JOIN JournalEntries e ON e.SettlementId=b.Id
LEFT JOIN JournalLines l ON l.EntryId=e.Id AND l.Side='Debit'
WHERE b.CreatedBy=b.ApprovedBy
    OR (b.Status='Completed' AND b.NetMinor<>0 AND (e.Id IS NULL OR ABS(b.NetMinor)<>l.AmountMinor OR b.Currency<>e.Currency))
    OR ((b.Status<>'Completed' OR b.NetMinor=0) AND e.Id IS NOT NULL);

SELECT Currency,COUNT_BIG(*) JournalLines,
 SUM(CASE WHEN Side='Debit' THEN CONVERT(decimal(38,0),AmountMinor) ELSE 0 END) Debits,
 SUM(CASE WHEN Side='Credit' THEN CONVERT(decimal(38,0),AmountMinor) ELSE 0 END) Credits
FROM JournalLines GROUP BY Currency ORDER BY Currency;
SELECT @brokenEntries InvalidEntries,@brokenWallets WalletMismatches,
       @brokenPostings TransactionMismatches,@brokenBatches SettlementMismatches;
SELECT (SELECT COUNT_BIG(*) FROM Discrepancies WHERE Status='Open') OpenDifferences,
       (SELECT COUNT_BIG(*) FROM Transactions WHERE Status='Unknown') UnknownTransactions,
       (SELECT COUNT_BIG(*) FROM OutboxMessages WHERE DeadAt IS NOT NULL) DeadOutboxMessages;
COMMIT;
IF @brokenEntries+@brokenWallets+@brokenPostings+@brokenBatches>0
    THROW 51002, 'Reconciliation failed. Investigate before processing additional payments.', 1;
