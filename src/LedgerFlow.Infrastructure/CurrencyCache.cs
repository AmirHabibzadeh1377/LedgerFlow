using StackExchange.Redis;
namespace LedgerFlow.Infrastructure;

public sealed class CurrencyCache : IDisposable
{
    readonly Lazy<Task<ConnectionMultiplexer>>? connection;
    public CurrencyCache(string? endpoint)
    {
        if (string.IsNullOrEmpty(endpoint))
            return;
        var options = ConfigurationOptions.Parse(endpoint);
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 500;
        options.ConnectRetry = 1;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        options.AsyncTimeout = 500;
        connection = new(() => Task.Run(() => ConnectionMultiplexer.ConnectAsync(options)));
    }
    public async Task<bool> Healthy()
    {
        if (connection == null) return false;
        try
        {
            var client = await connection.Value.WaitAsync(TimeSpan.FromSeconds(1));
            await client.GetDatabase().PingAsync().WaitAsync(TimeSpan.FromSeconds(1));
            return true;
        }
        catch (RedisException) { return false; }
        catch (TimeoutException) { return false; }
    }
    public async Task<string?> Get()
    {
        try
        {
            if (connection == null)
                return null;
            var client=await connection.Value.WaitAsync(TimeSpan.FromMilliseconds(200));
            if(!client.IsConnected)return null;
            var db = client.GetDatabase();
            return (string?)await db.StringGetAsync("ledgerflow:v1:currencies").WaitAsync(TimeSpan.FromMilliseconds(250));
        }
        catch (RedisException) { return null; }
        catch (TimeoutException) { return null; }
    }
    public async Task Set(string text)
    {
        if (connection == null)
            return;
        try
        {
            if(!connection.Value.IsCompletedSuccessfully)return;
            var client=await connection.Value;
            if(!client.IsConnected)return;
            await client.GetDatabase().StringSetAsync("ledgerflow:v1:currencies", text, TimeSpan.FromMinutes(5)).WaitAsync(TimeSpan.FromMilliseconds(250));
        }
        catch (RedisException) { }
        catch (TimeoutException) { }
    }
    public void Dispose()
    {
        if (connection?.IsValueCreated == true && connection.Value.IsCompletedSuccessfully)
            connection.Value.Result.Dispose();
    }
}
