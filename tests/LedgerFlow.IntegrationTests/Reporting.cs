using LedgerFlow.Application;
using Xunit;
using Dapper;
using Microsoft.EntityFrameworkCore;
public partial class Flow
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task T32T34SignedSettlement(bool negative)
    {
        direct = true;
        var finance = await Register("Finance");
        var other = await Register("Finance");
        var a = await Register();
        var w = await Wallet(a);
        await Deposit(a, w);
        async Task<Response> Batch(string cutoff) => await Call("CreateSettlement", new
        {
            currency = "IRR",
            cutoff
        }, finance);
        var t = time.GetUtcNow().UtcDateTime;
        time.Advance(TimeSpan.FromSeconds(1));
        try
        {
            await Batch((negative ? t : t.AddTicks(-1)).ToString("O"));
        }
        catch (Fault f) when (f.Status == 409 && !negative) { }
        var id = await Withdraw(a, w, "100");
        await Pump();
        var providerRef = Body(await Call("GetWithdrawal", new
        {
            id
        }, a))["providerRef"]!.ToString();
        await Call("SimulateWithdrawal", new
        {
            id,
            providerRef,
            outcome = "Success"
        }, await Register("Simulator"));
        await Pump();
        var cutoff = time.GetUtcNow().UtcDateTime.ToString("O");
        time.Advance(TimeSpan.FromSeconds(1));
        var created = new System.Collections.Concurrent.ConcurrentBag<Response>();
        async Task Create() => created.Add(await Batch(cutoff));
        Assert.Equal(new[] { 200, 409 }, (await Race(Create, Create)).Order());
        var batch = Assert.Single(created);
        id = Id(batch);
        Assert.Equal(negative ? "-100" : "0", Body(batch)["netMinor"]!.ToString());
        await Assert.ThrowsAsync<Fault>(() => Call("ExecuteSettlement", new { id }, finance));
        await Call("ApproveSettlement", new
        {
            id,
            reason = "demo approval"
        }, other);
        await Call("ExecuteSettlement", new
        {
            id
        }, finance);
        await Pump();
        await using var db = Open();
        var lines = await db.Database.GetDbConnection().QueryAsync<string>("select a.Kind from JournalLines l join JournalEntries e on l.EntryId=e.Id join Accounts a on l.AccountId=a.Id where e.SettlementId=@id and l.Side='Debit'", new
        {
            id
        });
        if (negative)
            Assert.Equal("GatewayClearing", Assert.Single(lines));
        else
            Assert.Empty(lines);
        await Balanced();
    }
    [Fact]
    public async Task T36T37Kinds()
    {
        var a = await Register();
        var w = await Wallet(a);
        var finance = await Register("Finance");
        var id = await Deposit(a, w);
        var p = Body(await Call("GetDeposit", new
        {
            id
        }, a))["providerRef"]!.ToString();
        var from = time.GetUtcNow().UtcDateTime.ToString("O");
        var to = time.GetUtcNow().UtcDateTime.AddTicks(1).ToString("O");
        foreach (var kind in new[] { "DuplicateExternal", "OnlyExternal", "OnlyInternal", "StatusMismatch" })
        {
            var row = new
            {
                providerRef = kind == "OnlyExternal" ? "other" : p,
                type = "Deposit",
                amountMinor = "100",
                status = kind == "StatusMismatch" ? "Failed" : "Success",
                occurredAt = from
            };
            var rows = kind == "DuplicateExternal" ? new[] { row, row } : kind == "OnlyInternal" ? Array.Empty<object>() : new[] { row };
            var run = Id(await Call("ImportStatement", new
            {
                statementId = Guid.NewGuid().ToString(),
                currency = "IRR",
                from,
                to,
                rows
            }, finance));
            await Call("MatchStatement", new
            {
                id = run
            }, finance);
            await Pump();
            var diffs = Body(await Call("ListDiscrepancies", new
            {
                id = run
            }, finance))["items"]!.AsArray();
            var difference=Assert.Single(diffs, d => d!["kind"]!.ToString() == kind);
            var resolution=Body(await Call("ResolveDifference",new{id=difference!["id"]!.ToString(),reason="reviewed discrepancy",evidence="synthetic receipt "+kind},finance));
            Assert.Equal("Resolved",resolution["status"]!.ToString());
            Assert.Equal("100",await Balance(a,w));
            if(kind=="DuplicateExternal"){
                await using var db=Open();
                Assert.Equal(2,await db.Database.GetDbConnection().ExecuteScalarAsync<int>("select count(*) from StatementRows where RunId=@run",new{run}));
            }
        }
        await Balanced();
    }
    [Fact]
    public async Task T43T44Boundaries()
    {
        var a = await Register();
        var other = await Register();
        var analyst = await Register("Analyst");
        var first = Body(await Call("MyPermissions", new
        {
            limit = "1"
        }, a));
        await Assert.ThrowsAsync<Fault>(() => Call("MyPermissions", new { limit = "1", cursor = first["nextCursor"]!.ToString() }, other));
        var id = await Wallet(a);
        var from = time.GetUtcNow().UtcDateTime.ToString("O");
        var to = time.GetUtcNow().UtcDateTime.AddTicks(1).ToString("O");
        await Call("CreateDeposit", new
        {
            walletId = id,
            amountMinor = "1",
            currency = "IRR",
            reference = "-formula"
        }, a);
        time.Advance(TimeSpan.FromTicks(1));
        await Call("CreateDeposit", new
        {
            walletId = id,
            amountMinor = "2",
            currency = "IRR",
            reference = "outside"
        }, a);
        var csv = (await Call("ExportTransactions", new
        {
            from,
            to,
            currency = "IRR"
        }, analyst)).Json;
        Assert.Contains("'-formula", csv);
        Assert.DoesNotContain("outside", csv);
    }
}
