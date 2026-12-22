using LedgerFlow.Application;
using LedgerFlow.Persistence;
using Xunit;
using Dapper;
using Microsoft.EntityFrameworkCore;
public partial class Flow
{
    static async Task<int[]> Race(Func<Task> one, Func<Task> two)
    {
        using var barrier = new Barrier(2);
        async Task<int> Attempt(Func<Task> run)
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(15)));
            try
            {
                await run();
                return 200;
            }
            catch (Fault f) { return f.Status; }
        }
        return await Task.WhenAll(Task.Run(() => Attempt(one)), Task.Run(() => Attempt(two)));
    }
    [Fact]
    public async Task T18OppositeDirections()
    {
        direct = true;
        var a = await Register();
        var b = await Register();
        var x = await Wallet(a);
        var y = await Wallet(b);
        await Deposit(a, x);
        await Deposit(b, y);
        Task Transfer(Account who, Guid sourceWalletId, Guid destinationWalletId) => Call("CreateTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            currency = "IRR",
            amountMinor = "30",
            reference = "opposite"
        }, who);
        Assert.Equal(new[] { 200, 200 }, await Race(() => Transfer(a, x, y), () => Transfer(b, y, x)));
        Assert.Equal("100", await Balance(a, x));
        Assert.Equal("100", await Balance(b, y));
        await Balanced();
    }
    [Fact]
    public async Task T19T20DailyLimit()
    {
        direct = true;
        var a = await Register();
        var b = await Register();
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        var risk = await Register("Risk");
        var limits = await Call("GetLimits", new
        {
            id = sourceWalletId
        }, a);
        await Call("SetLimits", new
        {
            id = sourceWalletId,
            dailyMinor = "50",
            perTransferMinor = "50",
            reason = "daily demo"
        }, risk, match: limits.Tag);
        Task Send() => Call("CreateTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            currency = "IRR",
            amountMinor = "30",
            reference = Guid.NewGuid().ToString()
        }, a);
        Assert.Equal(new[] { 200, 409 }, (await Race(Send, Send)).Order());
        time.SetUtcNow(time.GetUtcNow().UtcDateTime.Date.AddDays(1));
        await Send();
        Assert.Equal("40", await Balance(a, sourceWalletId));
        await Balanced();
    }
    [Fact]
    public async Task T21ExpiryRace()
    {
        direct = true;
        var a = await Register();
        var risk = await Register("Risk");
        var id = await Wallet(a);
        await Deposit(a, id);
        var holdId = Id(await Call("PlaceHold", new
        {
            id,
            currency = "IRR",
            amountMinor = "50",
            reason = "expiry demo",
            expiresAt = time.GetUtcNow().UtcDateTime.AddSeconds(1).ToString("O")
        }, risk));
        time.Advance(TimeSpan.FromSeconds(2));
        await using var db = Open();
        var bus = new Dispatcher(db, time, new Tokens());
        var results = await Race(() => Call("ReleaseHold", new { id, holdId, reason = "demo release" }, risk), bus.Maintain);
        Assert.Equal(200, results[1]);
        Assert.Contains(results[0], new[] { 200, 409 });
        Assert.Equal("0", await Balance(a, id, "heldMinor"));
        await Balanced();
    }
    [Fact]
    public async Task T22DispatchVersusCancel()
    {
        direct = true;
        var a = await Register();
        var w = await Wallet(a);
        await Deposit(a, w);
        var id = await Withdraw(a, w, "50");
        await Race(Pump, () => Call("CancelWithdrawal", new { id, reason = "cancel demo" }, a));
        var status = Body(await Call("GetWithdrawal", new
        {
            id
        }, a))["status"]!.ToString();
        Assert.Contains(status, new[] { "Processing", "Cancelled" });
        Assert.Equal(status == "Processing" ? "50" : "0", await Balance(a, w, "heldMinor"));
        await Balanced();
    }
    [Fact]
    public async Task T25T26Conflicts()
    {
        var a = await Register();
        var w = await Wallet(a);
        var sim = await Register("Simulator");
        var id = Id(await Call("CreateDeposit", new
        {
            walletId = w,
            currency = "IRR",
            amountMinor = "20",
            reference = "callback"
        }, a));
        await Pump();
        var reference = Body(await Call("GetDeposit", new
        {
            id
        }, a))["providerRef"]!.ToString();
        async Task Event(string providerRef, string outcome)
        {
            await Call("SimulateDeposit", new
            {
                id,
                providerRef,
                outcome
            }, sim);
            await Pump();
        }
        await Event("wrong", "Success");
        Assert.Equal("0", await Balance(a, w));
        await Event(reference, "Success");
        await Event(reference, "Success");
        await Event(reference, "Failed");
        Assert.Equal("20", await Balance(a, w));
        await using var db = Open();
        Assert.Equal(2, await db.Database.GetDbConnection().ExecuteScalarAsync<int>("select count(*) from Discrepancies where TransactionId=@id", new
        {
            id
        }));
        await Balanced();
    }
    [Fact]
    public async Task T28T29CorrectionWindow()
    {
        direct = true;
        var a = await Register();
        var b = await Register();
        var f = await Register("Finance");
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        async Task<Guid> Send(string reference) => Id(await Call("CreateTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            currency = "IRR",
            amountMinor = "50",
            reference
        }, a));
        var id = await Send("original");
        Task Refund() => Call("RefundTransfer", new
        {
            id,
            currency = "IRR",
            amountMinor = "10",
            reference = "refund",
            reason = "demo refund"
        }, b);
        var race = await Race(Refund, () => Call("ReverseTransfer", new { id, reference = "reverse", reason = "reverse demo" }, f));
        Assert.Equal(new[] { 200, 409 }, race.Order());
        id = await Send("expired");
        time.Advance(TimeSpan.FromDays(31));
        await using var db = Open();
        await db.Database.GetDbConnection().ExecuteAsync("update Sessions set ExpiresAt=@expires where Id=@Sid", new
        {
            expires = time.GetUtcNow().UtcDateTime.AddHours(1),
            b.Sid
        });
        await Assert.ThrowsAsync<Fault>(Refund);
        await Balanced();
    }
    [Fact]
    public async Task T30PendingBlocksClose()
    {
        var a = await Register();
        var walletId = await Wallet(a);
        await Call("CreateDeposit", new
        {
            walletId,
            currency = "IRR",
            amountMinor = "100",
            reference = "pending"
        }, a);
        await Assert.ThrowsAsync<Fault>(() => Call("CloseWallet", new { id = walletId, reason = "closing demo" }, a));
    }
    [Fact]
    public async Task T38T39NotificationsOnce()
    {
        var a = await Register();
        var w = await Wallet(a);
        var id = await Deposit(a, w);
        await using var db = Open();
        var c = db.Database.GetDbConnection();
        var payload = await c.QuerySingleAsync<string>("select Payload from OutboxMessages where AggregateId=@id and Type='TransactionPosted'", new
        {
            id
        });
        var bus = new Dispatcher(db, time, new Tokens());
        await bus.Consume(payload);
        Assert.Equal(1, await c.ExecuteScalarAsync<int>("select count(*) from Notification.Notifications where RecipientId=@Id", new
        {
            a.Id
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => bus.Consume(payload.Replace("TransactionPosted", "InvalidType")));
    }
}
