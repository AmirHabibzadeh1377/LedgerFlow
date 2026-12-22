using Xunit;
using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
public class Sql
{
    [Fact]
    public async Task CanStartTwice()
    {
        var connection = Environment.GetEnvironmentVariable("TestSql") ?? Store.Local.Replace("Synthetic", "SyntheticTests");
        await using var db = new Store(new DbContextOptionsBuilder<Store>().UseSqlServer(connection).Options);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.True(await db.Ready());
    }
}
