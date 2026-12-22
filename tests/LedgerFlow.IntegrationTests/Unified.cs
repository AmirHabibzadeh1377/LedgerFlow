using LedgerFlow.Application;
using LedgerFlow.Persistence;
using LedgerFlow.Contracts;
using Xunit;

public partial class Flow
{
    [Fact]
    public async Task UnifiedDashboardKeepsFinancialSeparation()
    {
        var supervisor = await Register("SuperAdmin");
        var admin = await Register("Admin");
        var customer = await Register();
        var wallet = await Wallet(customer);
        var own = await Wallet(supervisor);
        var deposit = await Deposit(customer, wallet);
        var rights = Body(await Call("MyPermissions", new {limit="100"}, supervisor))["items"]!
            .AsArray().Select(p=>p!["code"]!.ToString()).ToHashSet();
        foreach (var code in new[]{"ListUsers","ListRoles","Summary","ListAudit","TrialBalance","FreezeWallet",
            "WalletReport","CreateTransfer","SimulateDeposit","CreateSettlement","ListRuns","ListTransactions"})
            Assert.Contains(code, rights);
        await Call("GetDeposit",new {id=deposit},supervisor);
        Assert.Equal(403,(await Assert.ThrowsAsync<Fault>(()=>Call("ListTransactions",a:admin))).Status);
        Assert.Equal(404,(await Assert.ThrowsAsync<Fault>(()=>Call("CreateTransfer",new {
            sourceWalletId=wallet,destinationWalletId=own,currency="IRR",amountMinor="1",reference="not-owner"
        },supervisor))).Status);
        var role=Body(await Call("ListRoles",new {limit="100"},admin))["items"]!.AsArray()
            .First(r=>r!["name"]!.ToString()=="SuperAdmin")!["id"]!.ToString();
        var target=await Register("Finance");
        var tag=(await Call("GetUser",new{id=target.Id},admin)).Tag;
        Assert.Equal(403,(await Assert.ThrowsAsync<Fault>(()=>Call("SetUserRoles",new {
            id=target.Id,roleIds=new[]{role},reason="blocked privilege grant"
        },admin,match:tag))).Status);
        time.Advance(TimeSpan.FromSeconds(1));
        var batch=Id(await Call("CreateSettlement",new {currency="IRR",cutoff=time.GetUtcNow().UtcDateTime.AddTicks(-1).ToString("O")},supervisor));
        Assert.Equal(403,(await Assert.ThrowsAsync<Fault>(()=>Call("ApproveSettlement",new {id=batch,reason="self review"},supervisor))).Status);
        await Call("ApproveSettlement",new {id=batch,reason="independent review"},target);
        await using var db=Open();
        Assert.Equal(403,(await Assert.ThrowsAsync<Fault>(()=>new Dispatcher(db,time,new Tokens()).Send(
            new Request(Operation.All["GetMe"],new(),"non-sandbox",supervisor.Id,supervisor.Sid,0,null,null,null,false)))).Status);
    }
}
