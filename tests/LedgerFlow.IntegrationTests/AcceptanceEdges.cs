using Dapper;
using LedgerFlow.Application;
using Microsoft.EntityFrameworkCore;
using Xunit;

public partial class Flow
{
    [Fact]
    public async Task T04ExpiredAccessTokenWithLiveSession()
    {
        if (client == null)
        {
            Environment.SetEnvironmentVariable("LedgerHttp", "1");
            try { await InitializeAsync(); }
            finally { Environment.SetEnvironmentVariable("LedgerHttp", null); }
        }
        var a = await Register();
        time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(401, (await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a:a))).Status);
        var refreshed = await Call("Refresh", a:a);
        Assert.Equal(a.Id, Id(await Call("GetMe", a:new Account(a.Id, Session(refreshed), refreshed.Refresh!))));
    }

    [Fact]
    public async Task T08DelegatedAdminCannotRemoveLastSystemAdmin()
    {
        await DisposeAsync();
        host=null;client=null;direct=true;
        isolatedConnection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(Connection) { InitialCatalog="LedgerFlowSyntheticAdmin"+Guid.NewGuid().ToString("N") }.ConnectionString;
        var owner = await Register("Admin");
        var delegateAdmin = await Register("Admin");
        await using var db = Open();
        var c = db.Database.GetDbConnection();
        var role = Guid.NewGuid();
        await c.ExecuteAsync("""
            insert AspNetRoles(Id,Name,NormalizedName,IsSystem,Family,CreatedAt)
            values(@role,convert(nvarchar(36),@role),convert(nvarchar(36),@role),0,'Admin',sysutcdatetime());
            insert RolePermissions select @role,Id from Permissions where Code in ('GetUser','SetUserStatus','SetUserRoles');
            update AspNetUserRoles set RoleId=@role where UserId=@who;
            """,new{role,who=delegateAdmin.Id});
        var id = owner.Id;
        var tag = (await Call("GetUser",new{id},delegateAdmin)).Tag;
        await AssertLastAdmin(delegateAdmin,id,tag);
    }

    async Task AssertLastAdmin(Account admin,Guid id,string? tag)
    {
        Assert.Equal(409,(await Assert.ThrowsAsync<Fault>(()=>Call("SetUserStatus",new{id,status="Disabled",reason="last administrator"},admin,match:tag))).Status);
        Assert.Equal(409,(await Assert.ThrowsAsync<Fault>(()=>Call("SetUserRoles",new{id,roleIds=Array.Empty<string>(),reason="remove all roles"},admin,match:tag))).Status);
        Assert.Equal("Active",Body(await Call("GetUser",new{id},admin))["status"]!.ToString());
    }

    [Fact]
    public async Task T20UnknownWithdrawalChargedToRequestDay()
    {
        direct=true;
        var a=await Register();var b=await Register();var risk=await Register("Risk");
        var sourceWalletId=await Wallet(a);var destinationWalletId=await Wallet(b);
        await Deposit(a,sourceWalletId);
        var tag=(await Call("GetLimits",new{id=sourceWalletId},a)).Tag;
        await Call("SetLimits",new{id=sourceWalletId,dailyMinor="50",perTransferMinor="50",reason="midnight test"},risk,match:tag);
        var id=await Withdraw(a,sourceWalletId,"50");
        await Pump();
        var providerRef=Body(await Call("GetWithdrawal",new{id},a))["providerRef"]!.ToString();
        await Call("SimulateWithdrawal",new{id,providerRef,outcome="Timeout"},await Register("Simulator"));
        await Pump();
        Assert.Equal("Unknown",Body(await Call("GetWithdrawal",new{id},a))["status"]!.ToString());
        Task<Response> Send()=>Call("CreateTransfer",new{sourceWalletId,destinationWalletId,amountMinor="50",currency="IRR",reference="rollover"},a);
        Assert.Equal("LIMIT_EXCEEDED",(await Assert.ThrowsAsync<Fault>(Send)).Message);
        time.SetUtcNow(time.GetUtcNow().UtcDateTime.Date.AddDays(1));
        await Send();
        Assert.Equal("50",await Balance(a,sourceWalletId,"heldMinor"));
        Assert.Equal("0",await Balance(a,sourceWalletId,"availableMinor"));
        await Balanced();
    }

    [Fact]
    public async Task T29NoChildRefundOrUnfundedCorrection()
    {
        var a=await Register();var b=await Register();
        var x=await Wallet(a);var y=await Wallet(b);await Deposit(a,x);
        async Task<Guid> Send(Account who,Guid sourceWalletId,Guid destinationWalletId,string amountMinor)=>
            Id(await Call("CreateTransfer",new{sourceWalletId,destinationWalletId,amountMinor,currency="IRR",reference="edge"},who));
        var parent=await Send(a,x,y,"100");
        Task<Response> Refund(Guid id,Account who,string reference)=>Call("RefundTransfer",new{id,reference,amountMinor="20",currency="IRR",reason="return payment"},who);
        var child=Id(await Refund(parent,b,"partial"));
        Assert.Equal("INVALID_STATE",(await Assert.ThrowsAsync<Fault>(()=>Refund(child,a,"nested"))).Message);
        await Send(b,y,x,"80");
        Assert.Equal("INSUFFICIENT_FUNDS",(await Assert.ThrowsAsync<Fault>(()=>Refund(parent,b,"unfunded"))).Message);
        await Balanced();
    }
}
