using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

public partial class Flow
{
    [Fact]
    public async Task T31CurrencyMismatchCannotPost()
    {
        var a=await Register();
        var b=await Register();
        var src=await Wallet(a);
        var dst=Id(await Call("CreateWallet",new{currency="USD"},b));
        await Deposit(a,src);
        await using var db=Open();
        var c=db.Database.GetDbConnection();
        await c.OpenAsync();
        var tx=Guid.NewGuid();
        await using(var unit=await c.BeginTransactionAsync())
        {
            await c.ExecuteAsync("""
                declare @rc int;
                exec @rc=sys.sp_getapplock @Resource='LedgerFlow:serial', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000;
                if @rc<0 throw 51999,'Lock not acquired',1;
                insert Transactions(Id,Type,Status,ActorId,SourceWalletId,DestinationWalletId,AmountMinor,Currency,Reference)
                values(@tx,'Transfer','Pending',@actor,@src,@dst,20,'IRR','invalid-pair')
                """,new{tx,actor=a.Id,src,dst},unit);
            var error=await Assert.ThrowsAsync<SqlException>(()=>c.ExecuteAsync("declare @now datetime2=sysutcdatetime();exec Accounting.PostEntry @tx=@tx,@now=@now,@trace='test'",new{tx},unit));
            Assert.Equal(51000,error.Number);
            if(unit.Connection!=null)await unit.RollbackAsync();
        }
        Assert.Equal(0,await c.ExecuteScalarAsync<int>("select count(*) from JournalEntries where TransactionId=@tx",new{tx}));
        Assert.Equal("100",await Balance(a,src));
        Assert.Equal("0",await Balance(b,dst));
        await Balanced();
    }
}
