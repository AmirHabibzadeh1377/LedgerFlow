using LedgerFlow.Application;
using Xunit;
public partial class Flow
{
    async Task<Guid> Wallet(Account a) => Id(await Call("CreateWallet", new { currency = "IRR" }, a));
    [Fact]
    public async Task T02UniqueWallet()
    {
        var a = await Register();
        using var barrier = new Barrier(2);
        async Task<int> Create()
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(10));
            try
            {
                await Wallet(a);
                return 201;
            }
            catch (Fault f) { return f.Status; }
        }
        Assert.Equal(new[] { 201, 409 }, (await Task.WhenAll(Task.Run(Create), Task.Run(Create))).Order());
    }
    [Fact]
    public async Task T03OwnerAndReplay()
    {
        var a = await Register();
        var b = await Register();
        var key = Guid.NewGuid().ToString();
        var w = await Call("CreateWallet", new
        {
            currency = "IRR"
        }, a, key);
        var replay = await Call("CreateWallet", new
        {
            currency = "IRR"
        }, a, key);
        Assert.True(replay.Replay);
        Assert.Equal(w.Location, replay.Location);
        Assert.Equal(w.Json, replay.Json);
        var id = Id(w);
        Assert.Equal(404, (await Assert.ThrowsAsync<Fault>(() => Call("GetBalance", new { id }, b))).Status);
        Assert.Equal("0", Body(await Call("GetBalance", new
        {
            id
        }, a))["postedMinor"]!.ToString());
        Assert.Equal("IDEMPOTENCY_CONFLICT", (await Assert.ThrowsAsync<Fault>(() => Call("CreateWallet", new { currency = "USD" }, a, key))).Message);
    }
}
