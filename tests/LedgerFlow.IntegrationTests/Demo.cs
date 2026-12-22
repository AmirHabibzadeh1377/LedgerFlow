using LedgerFlow.Application;
using Microsoft.EntityFrameworkCore;
using Dapper;
using Xunit;
public partial class Flow
{
    [Fact]
    public async Task ReferenceDemo()
    {
        time.Advance(TimeSpan.FromDays(1));
        var a = await Register();
        var b = await Register();
        var first = await Register("Finance");
        var second = await Register("Finance");
        var auditor = await Register("Auditor");
        var analyst = await Register("Analyst");
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        var from = time.GetUtcNow().UtcDateTime.ToString("O");
        var dep = await Deposit(a, sourceWalletId, "10000000");
        var tx = Id(await Call("CreateTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            amountMinor = "3000000",
            currency = "IRR",
            reference = "demo-t1"
        }, a));
        await Call("RefundTransfer", new
        {
            id = tx,
            amountMinor = "1000000",
            currency = "IRR",
            reference = "demo-r1",
            reason = "demo refund"
        }, b);
        var wd = await Withdraw(a, sourceWalletId, "1500000");
        Assert.Equal("6500000", await Balance(a, sourceWalletId, "availableMinor"));
        await Pump();
        var providerRef = Body(await Call("GetWithdrawal", new
        {
            id = wd
        }, a))["providerRef"]!.ToString();
        await Call("SimulateWithdrawal", new
        {
            id = wd,
            providerRef,
            outcome = "Success"
        }, await Register("Simulator"));
        await Pump();
        Assert.Equal("6500000", await Balance(a, sourceWalletId));
        Assert.Equal("2000000", await Balance(b, destinationWalletId));
        var cutoff = from;
        time.Advance(TimeSpan.FromSeconds(1));
        // Allocate previously posted fixtures separately.
        var older = DateTime.Parse(from).ToUniversalTime().AddTicks(-1).ToString("O");
        try
        {
            await Call("CreateSettlement", new
            {
                currency = "IRR",
                cutoff = older
            }, first);
        }
        catch (Fault f) when (f.Status == 409) { }
        var batch = await Call("CreateSettlement", new
        {
            currency = "IRR",
            cutoff
        }, first);
        Assert.Equal("8500000", Body(batch)["netMinor"]!.ToString());
        var id = Id(batch);
        await Call("ListSettlements", a: first);
        await Call("ListSettlementItems", new
        {
            id
        }, first);
        var approval = new
        {
            id,
            reason = "verified demo"
        };
        Assert.Equal(403, (await Assert.ThrowsAsync<Fault>(() => Call("ApproveSettlement", approval, first))).Status);
        await Call("ApproveSettlement", approval, second);
        await Call("ExecuteSettlement", new
        {
            id
        }, first);
        await using (var failureDb = Open())
        {
            var connection=failureDb.Database.GetDbConnection();
            var items=(await connection.QueryAsync<Guid>("select TransactionId from Items where BatchId=@id order by TransactionId",new{id})).ToArray();
            Assert.Equal(2,items.Length);
            var job=await connection.QuerySingleAsync("select EventId,Payload from OutboxMessages where AggregateId=@id and Type='SettlementRequested'",new{id});
            var consumer=new LedgerFlow.Persistence.Dispatcher(failureDb,time,new Tokens());
            var trigger="RejectBatch"+Guid.NewGuid().ToString("N");
            try
            {
                await connection.ExecuteAsync($"create trigger {trigger} on JournalEntries after insert as if exists(select 1 from inserted where SettlementId='{id}') throw 51402,'Injected settlement failure',1");
                foreach(var seconds in new[]{5,30,120,600,1800,0})
                {
                    var error=await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(()=>consumer.Consume((string)job.Payload));
                    Assert.Equal(51402,error.Number);
                    Assert.Equal(seconds!=0,consumer.Retry((Guid)job.EventId));
                    if(seconds!=0)
                        Assert.Equal(time.GetUtcNow().UtcDateTime.AddSeconds(seconds),await connection.ExecuteScalarAsync<DateTime>("select NextAttemptAt from OutboxMessages where EventId=@EventId",new{job.EventId}));
                }
            }
            finally{await connection.ExecuteAsync("drop trigger if exists "+trigger);}
            Assert.Equal("Failed",await connection.ExecuteScalarAsync<string>("select Status from Batches where Id=@id",new{id}));
            Assert.Equal(0,await connection.ExecuteScalarAsync<int>("select count(*) from JournalEntries where SettlementId=@id",new{id}));
            Assert.Equal(items,(await connection.QueryAsync<Guid>("select TransactionId from Items where BatchId=@id order by TransactionId",new{id})).ToArray());
        }
        await Call("RetrySettlement", new
        {
            id,
            reason = "demo retry"
        }, first);
        await Pump();
        Assert.Equal("Completed", Body(await Call("GetSettlement", new
        {
            id
        }, first))["status"]!.ToString());
        var asOf = time.GetUtcNow().UtcDateTime.ToString("O");
        var trial = Body(await Call("TrialBalance", new
        {
            currency = "IRR",
            asOf
        }, auditor));
        Assert.Equal(trial["totalDebitMinor"]!.ToString(), trial["totalCreditMinor"]!.ToString());
        await using var db = Open();
        var totals = await db.Database.GetDbConnection().QuerySingleAsync("select count(*) N,sum(iif(l.Side='Debit',l.AmountMinor,0)) Total from JournalLines l join JournalEntries e on l.EntryId=e.Id left join Transactions t on e.TransactionId=t.Id where e.SettlementId=@id or t.SourceWalletId=@sourceWalletId or t.DestinationWalletId=@sourceWalletId", new
        {
            id,
            sourceWalletId
        });
        Assert.Equal(10, (int)totals.N);
        Assert.Equal(24000000L, (long)totals.Total);
        var to = time.GetUtcNow().UtcDateTime.AddSeconds(1).ToString("O");
        var range = new
        {
            from,
            to,
            currency = "IRR"
        };
        var overview = Body(await Call("Summary", range, analyst));
        Assert.Equal("8500000", overview["netFlowMinor"]!.ToString());
        var outstanding = await db.Database.GetDbConnection().ExecuteScalarAsync<decimal>(
            "select sum(convert(decimal(38,0),b.PostedMinor)) from WalletBalances b join Wallets w on w.Id=b.WalletId where w.Currency='IRR'");
        Assert.Equal(outstanding.ToString(),overview["assetsMinor"]!.ToString());
        Assert.Equal(outstanding.ToString(),overview["liabilitiesMinor"]!.ToString());
        Assert.NotEmpty(overview["daily"]!.AsArray());
        Assert.Equal("0", overview["velocityAlerts"]!.ToString());
        Assert.Contains("demo-t1", (await Call("ExportTransactions", range, analyst)).Json);
        await Call("TransactionReport", range, analyst);
        await Call("WalletReport", new
        {
            currency = "IRR",
            asOf
        }, analyst);
        await Call("SettlementReport", range, analyst);
        var log = Body(await Call("ListAudit", new
        {
            from,
            to
        }, auditor))["items"]![0]!;
        await Call("GetAudit", new
        {
            id = log["id"]!.ToString()
        }, auditor);
        await Call("TraceAudit", new
        {
            traceId = log["traceId"]!.ToString()
        }, auditor);
        await Call("ListAccounts", a: auditor);
        var account = trial["accounts"]![0]!["id"]!.ToString();
        await Call("GetAccount", new
        {
            id = account
        }, auditor);
        await Call("ListAccountLines", new
        {
            id = account
        }, auditor);
        await Call("ListEntries", a: auditor);
        var journal = Body(await Call("GetTransaction", new
        {
            id = tx
        }, a))["entryId"]!.ToString();
        Assert.Equal(2, Body(await Call("GetEntry", new
        {
            id = journal
        }, auditor))["lines"]!.AsArray().Count);
        await Call("ListRefunds", new
        {
            id = tx
        }, a);
        var depositRef = Body(await Call("GetDeposit", new
        {
            id = dep
        }, a))["providerRef"]!.ToString();
        foreach (var mismatch in new[] { false, true })
        {
            var rows = new[] { new { providerRef = depositRef, type = "Deposit", amountMinor = "10000000", status = "Success", occurredAt = from }, new { providerRef, type = "Withdrawal", amountMinor = mismatch ? "1" : "1500000", status = "Success", occurredAt = from } };
            var run = Id(await Call("ImportStatement", new
            {
                statementId = Guid.NewGuid().ToString(),
                from,
                to,
                currency = "IRR",
                rows
            }, first));
            await Call("MatchStatement", new
            {
                id = run
            }, first);
            await Pump();
            var counts = Body(await Call("GetRun", new
            {
                id = run
            }, first))["counts"]!;
            Assert.Equal(mismatch ? "1" : "2", counts["matched"]!.ToString());
            Assert.Equal(mismatch ? "1" : "0", counts["differences"]!.ToString());
            await Call("ListRuns", a: first);
            if (mismatch)
            {
                var diff = Body(await Call("ListDiscrepancies", new
                {
                    id = run
                }, first))["items"]![0]!;
                Assert.Equal("AmountMismatch", diff["kind"]!.ToString());
                await Call("DifferenceReport", range, analyst);
                await Call("ResolveDifference", new
                {
                    id = diff["id"]!.ToString(),
                    reason = "synthetic mismatch",
                    evidence = "synthetic evidence"
                }, second);
            }
        }
        await Balanced();
    }
}
