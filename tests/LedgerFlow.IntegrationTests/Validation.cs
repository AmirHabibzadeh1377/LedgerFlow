using LedgerFlow.Application;
using Xunit;
using Dapper;
using Microsoft.EntityFrameworkCore;
public partial class Flow
{
    [Theory, InlineData("0"),InlineData("-1"),InlineData("1.2"),InlineData("1E5"),InlineData(12),InlineData("1000000000001")]
    public async Task T01Json(object amountMinor)
    {
        var user=await Register();
        var walletId=await Wallet(user);
        var failure=await Assert.ThrowsAsync<Fault>(()=>Call("CreateDeposit",new{walletId,amountMinor,currency="IRR",reference="bad"},user));
        Assert.Equal(422,failure.Status);
        Assert.Equal("0",await Balance(user,walletId));
    }
    [Fact]
    public async Task T10InvalidDestination()
    {
        var user=await Register();var other=await Register();
        var sourceWalletId=await Wallet(user);
        var target=await Wallet(other);
        var usd=Id(await Call("CreateWallet",new{currency="USD"},other));
        await Deposit(user,sourceWalletId);
        Task Transfer(Guid destinationWalletId)=>Call("CreateTransfer",new{sourceWalletId,destinationWalletId,amountMinor="1",reference="invalid",currency="IRR"},user);
        await Assert.ThrowsAsync<Fault>(()=>Transfer(sourceWalletId));
        Assert.Equal("CURRENCY_MISMATCH",(await Assert.ThrowsAsync<Fault>(()=>Transfer(usd))).Message);
        await Call("FreezeWallet",new{id=target,reason="demo freeze"},await Register("Risk"));
        await Assert.ThrowsAsync<Fault>(()=>Transfer(target));
        Assert.Equal("100",await Balance(user,sourceWalletId));
        await Balanced();
    }
    [Fact]
    public async Task T46NoSecretInAudit()
    {
        var a=await Register();
        var password=Guid.NewGuid().ToString();
        var error=await Assert.ThrowsAsync<Fault>(()=>Call("Login",new{email="unknown@example.invalid",password}));
        Assert.DoesNotContain(password,error.Message);
        await using var db=Open();
        var logs=await db.Database.GetDbConnection().QueryAsync<string>("select concat(Action,Outcome,Reason,SafeChangesJson) from AuditLogs where ActorId=@Id or ActorId is null",new{a.Id});
        Assert.DoesNotContain(logs,x=>x.Contains(password)||x.Contains(a.Refresh));
    }
    [Fact]
    public async Task T40LeaseExpiresWithoutConfirm()
    {
        var a=await Register();
        var walletId=await Wallet(a);
        await Pump();
        var tx=Id(await Call("CreateDeposit",new{walletId,currency="IRR",amountMinor="45",reference="offline"},a));
        await using var db=Open();
        var bus=new LedgerFlow.Persistence.Dispatcher(db,time,new Tokens());
        var first=bus.Lease()!;
        Assert.Null(bus.Lease());
        time.Advance(TimeSpan.FromSeconds(31));
        var again=bus.Lease()!;
        Assert.Equal(first.EventId,again.EventId);
        Assert.NotEqual(first.LeaseToken,again.LeaseToken);
        bus.Published(first);
        await bus.Consume(again.Payload);
        bus.Published(again);
        var after=Body(await Call("GetDeposit",new{id=tx},a));
        Assert.Equal("Processing",after["status"]!.ToString());
        Assert.Equal("0",await Balance(a,walletId));
    }
}
