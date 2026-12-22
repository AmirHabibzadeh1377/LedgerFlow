using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
using Dapper;
using Xunit;
using Microsoft.Data.SqlClient;
public partial class Flow
{
    [Fact]
    public async Task T31RuntimePermissions()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        var c = db.Database.GetDbConnection();
        await c.OpenAsync();
        using var unit = c.BeginTransaction();
        var name = "Synthetic" + Guid.NewGuid().ToString("N");
        try
        {
            await c.ExecuteAsync($"create user [{name}] without login;alter role LedgerRuntime add member [{name}]; execute as user='{name}'", transaction: unit);
            foreach (var sql in new[] { "update WalletBalances set PostedMinor=1 where 1=0", "delete JournalEntries where 1=0", "update JournalLines set AmountMinor=1 where 1=0" })
            {
                var error = await Assert.ThrowsAsync<SqlException>(() => c.ExecuteAsync(sql, transaction: unit));
                Assert.Contains(error.Number, new[] { 229, 230 });
            }
            Assert.Equal(1, await c.ExecuteScalarAsync<int>("select has_perms_by_name('Accounting.PostEntry','OBJECT','EXECUTE')", transaction: unit));
        }
        finally { await c.ExecuteAsync("revert", transaction: unit); unit.Rollback(); }
    }
}
