using LedgerFlow.Application;
using Xunit;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
public partial class Flow
{
    [Fact]
    public async Task T14T15ReversalAndReads()
    {
        var a = await Register();
        var b = await Register();
        var finance = await Register("Finance");
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        await Call("ListDeposits", a: a);
        await Call("ListWithdrawals", a: a);
        var input = new
        {
            sourceWalletId,
            destinationWalletId,
            currency = "IRR",
            amountMinor = "50",
            reference = "transfer"
        };
        await Call("QuoteTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            input.currency,
            input.amountMinor
        }, a);
        var key = Guid.NewGuid().ToString();
        var id = Id(await Call("CreateTransfer", input, a, key));
        await Call("ListTransactions", new
        {
            walletId = sourceWalletId,
            reference = "transfer"
        }, a);
        await Call("ListTransfers", a: b);
        await Call("GetTransfer", new
        {
            id
        }, b);
        await Call("GetTimeline", new
        {
            id
        }, a);
        Assert.Equal("IDEMPOTENCY_CONFLICT", (await Assert.ThrowsAsync<Fault>(() => Call("CreateTransfer", input with { amountMinor = "1" }, a, key))).Message);
        Assert.Equal("REFERENCE_EXISTS", (await Assert.ThrowsAsync<Fault>(() => Call("CreateTransfer", input, a))).Message);
        await Call("ReverseTransfer", new
        {
            id,
            reference = "reverse",
            reason = "demo reversal"
        }, finance);
        await Assert.ThrowsAsync<Fault>(() => Call("RefundTransfer", new { id, currency = "IRR", amountMinor = "1", reference = "refund", reason = "too late" }, b));
        Assert.Equal("100", await Balance(a, sourceWalletId));
        await Balanced();
    }
    [Fact]
    public async Task T16RollbackAfterJournalInsert()
    {
        direct = true;
        var a = await Register();
        var b = await Register();
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        await using var db = Open();
        var c = db.Database.GetDbConnection();
        var trigger = "FailDemo" + Guid.NewGuid().ToString("N");
        var key = Guid.NewGuid().ToString();
        var input = new
        {
            sourceWalletId,
            destinationWalletId,
            currency = "IRR",
            amountMinor = "50",
            reference = "rollback"
        };
        try
        {
            await c.ExecuteAsync($"""
                create trigger {trigger} on JournalLines instead of insert as
                begin
                  set nocount on;
                  if exists(select 1 from inserted i join Accounts a on i.AccountId=a.Id where a.WalletId='{sourceWalletId}')
                  begin
                    insert JournalLines(Id,CreatedAt,EntryId,[LineNo],AccountId,Currency,Side,AmountMinor)
                    select Id,CreatedAt,EntryId,[LineNo],AccountId,Currency,Side,AmountMinor from inserted where [LineNo]=1;
                    if @@rowcount<>1 throw 51401,'Missing first line',1;
                    throw 51400,'Fault injection',1;
                  end
                  insert JournalLines(Id,CreatedAt,EntryId,[LineNo],AccountId,Currency,Side,AmountMinor)
                  select Id,CreatedAt,EntryId,[LineNo],AccountId,Currency,Side,AmountMinor from inserted;
                end
                """);
            var error = await Assert.ThrowsAsync<SqlException>(() => Call("CreateTransfer", input, a, key));
            Assert.Equal(51400, error.Number);
            Assert.Equal(0,await c.ExecuteScalarAsync<int>("select count(*) from Transactions where SourceWalletId=@sourceWalletId",new{sourceWalletId}));
            Assert.Equal(0,await c.ExecuteScalarAsync<int>("select count(*) from IdempotencyKeys where RequestKey=@key",new{key}));
            Assert.Equal("100", await Balance(a, sourceWalletId));
            Assert.Equal("0", await Balance(b, destinationWalletId));
            await Balanced();
        }
        finally { await c.ExecuteAsync("drop trigger if exists " + trigger); }
        await Call("CreateTransfer", input, a, key);
        await Balanced();
    }
}
