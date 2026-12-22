using Dapper;
using Microsoft.EntityFrameworkCore.Storage;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using LedgerFlow.Persistence;
public class Checks(IServiceScopeFactory scopes, ILogger<Checks> log) : BackgroundService
{
    static readonly Meter Meter = new("LedgerFlow");
    readonly Histogram<long> counts = Meter.CreateHistogram<long>("ledgerflow.queue.count");
    readonly Histogram<long> age = Meter.CreateHistogram<long>("ledgerflow.outbox.age", "s");
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        DateTime? last = null;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<Store>();
                var c = db.Database.GetDbConnection();
                var stats = await c.QuerySingleAsync("""
 select coalesce(datediff_big(second,min(CreatedAt),sysutcdatetime()),0) AgeSeconds,
 (select count_big(*) from OutboxMessages where DeadAt is not null) Dead,
 (select count_big(*) from Transactions where Status='Unknown') UnknownCount,
 (select count_big(*) from Discrepancies where Status='Open') Differences
 from OutboxMessages where PublishedAt is null and DeadAt is null
 """);
                age.Record((long)stats.AgeSeconds);
                counts.Record((long)stats.Dead, new KeyValuePair<string, object?>("kind", "dead"));
                counts.Record((long)stats.UnknownCount, new KeyValuePair<string, object?>("kind", "unknown"));
                counts.Record((long)stats.Differences, new KeyValuePair<string, object?>("kind", "differences"));
                if (last != DateTime.UtcNow.Date)
                {
                    using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                    var violations = await c.ExecuteScalarAsync<int>("""
 select
 (select count(*) from WalletBalances b where b.PostedMinor<>coalesce((select sum(iif(l.Side='Debit',-convert(decimal(38,0),l.AmountMinor),convert(decimal(38,0),l.AmountMinor))) from JournalLines l join Accounts a on l.AccountId=a.Id where a.WalletId=b.WalletId),0)
 or b.HeldMinor<>coalesce((select sum(AmountMinor) from BalanceHolds where WalletId=b.WalletId and Status='Active'),0))
 +(select count(*) from Transactions t where Status='Posted' and not exists(select 1 from JournalEntries e where e.TransactionId=t.Id))
 +(select count(*) from Batches b where Status='Completed' and NetMinor<>0 and not exists(select 1 from JournalEntries e where e.SettlementId=b.Id))
 +(select count(*) from JournalEntries e where (select count(*) from JournalLines where EntryId=e.Id)<>2 or (select sum(iif(Side='Debit',AmountMinor,-AmountMinor)) from JournalLines where EntryId=e.Id)<>0)
 """, transaction: tx.GetDbTransaction());
                    await tx.CommitAsync(ct);
                    if (violations != 0)
                        log.LogCritical("Ledger check found {Count} inconsistencies", violations);
                    last = DateTime.UtcNow.Date;
                }
            }
            catch (Exception e) { log.LogWarning("Monitoring unavailable {Error}", e.GetType().Name); }
            await Task.Delay(TimeSpan.FromMinutes(1), ct);
        }
    }
}
