using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
using LedgerFlow.Application;
using Xunit;
using Dapper;
public partial class Flow
{
    async Task Pump()
    {
        for (int i = 0; i < 500; i++)
        {
            await using var db = Open();
            var bus = new Dispatcher(db, time, new Tokens());
            var d = bus.Lease();
            if (d == null)
                return;
            await bus.Consume(d.Payload);
            await bus.Consume(d.Payload);
            bus.Published(d);
        }
        throw new Exception("Backlog");
    }
    async Task<Guid> Deposit(Account a, Guid walletId, string amountMinor = "100")
    {
        var id = Id(await Call("CreateDeposit", new
        {
            walletId,
            amountMinor,
            currency = "IRR",
            reference = "deposit"
        }, a));
        await Pump();
        var providerRef = Body(await Call("GetDeposit", new
        {
            id
        }, a))["providerRef"]!.ToString();
        var sim = await Register("Simulator");
        await Call("SimulateDeposit", new
        {
            id,
            providerRef,
            outcome = "Success"
        }, sim);
        await Pump();
        Assert.Equal("Posted", Body(await Call("GetDeposit", new
        {
            id
        }, a))["status"]!.ToString());
        return id;
    }
    async Task<string> Balance(Account a, Guid id, string field = "postedMinor") => Body(await Call("GetBalance", new { id }, a))[field]!.ToString();
    async Task Balanced()
    {
        await using var db = Open();
        var c = db.Database.GetDbConnection();
        Assert.Equal(0, await c.ExecuteScalarAsync<int>("select count(*) from JournalEntries e where (select count(*) from JournalLines where EntryId=e.Id)<>2 or (select sum(iif(Side='Debit',AmountMinor,-AmountMinor)) from JournalLines where EntryId=e.Id)<>0"));
        Assert.Equal(0, await c.ExecuteScalarAsync<int>("select count(*) from WalletBalances b where PostedMinor<>coalesce((select sum(iif(l.Side='Debit',-AmountMinor,AmountMinor)) from JournalLines l join Accounts a on l.AccountId=a.Id where a.WalletId=b.WalletId),0) or HeldMinor<>coalesce((select sum(AmountMinor) from BalanceHolds where WalletId=b.WalletId and Status='Active'),0) or HeldMinor<0 or HeldMinor>PostedMinor"));
    }
    [Theory, InlineData(false), InlineData(true)]
    public async Task T12T13ConcurrentTransfers(bool same)
    {
        direct = true;
        var a = await Register();
        var b = await Register();
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        var key = Guid.NewGuid().ToString();
        int count = same ? 50 : 2;
        using var barrier = new Barrier(count);
        var receipts = new System.Collections.Concurrent.ConcurrentBag<(Guid Id, string? Location)>();
        async Task<int> Send(int index)
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(30)));
            try
            {
                var receipt = await Call("CreateTransfer", new
                {
                    sourceWalletId,
                    destinationWalletId,
                    amountMinor = "80",
                    currency = "IRR",
                    reference = same ? "transfer" : index.ToString()
                }, a, same ? key : null);
                receipts.Add((Id(receipt),receipt.Location));
                return receipt.Status;
            }
            catch (Fault f) when (f.Message == "INSUFFICIENT_FUNDS") { return 409; }
        }
        var results = await Task.WhenAll(Enumerable.Range(1, count).Select(i => Task.Factory.StartNew(() => Send(i), TaskCreationOptions.LongRunning).Unwrap()));
        Assert.Equal(same ? 50 : 1, results.Count(x => x == 201));
        Assert.Single(receipts.Distinct());
        Assert.Equal("20", await Balance(a, sourceWalletId));
        Assert.Equal("80", await Balance(b, destinationWalletId));
        await Balanced();
    }
}
