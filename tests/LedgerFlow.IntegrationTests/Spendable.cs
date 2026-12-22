using LedgerFlow.Application;
using Xunit;

public partial class Flow
{
    [Fact]
    public async Task T11T30SpendOnlyAvailable()
    {
        var a = await Register();
        var b = await Register();
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        await Call("PlaceHold", new
        {
            id = sourceWalletId, currency = "IRR", amountMinor = "20",
            reason = "Boundary test",
            expiresAt = time.GetUtcNow().UtcDateTime.AddHours(1).ToString("O")
        }, await Register("Risk"));
        await Assert.ThrowsAsync<Fault>(() => Call("CloseWallet", new { id = sourceWalletId, reason = "Active manual hold" }, a));
        var key = Guid.NewGuid().ToString();
        Task<Response> Send(string amountMinor) => Call("CreateTransfer", new
        {
            sourceWalletId, destinationWalletId, amountMinor,
            currency = "IRR", reference = "spend-available"
        }, a, key);
        var failure = await Assert.ThrowsAsync<Fault>(() => Send("81"));
        Assert.Equal("INSUFFICIENT_FUNDS", failure.Message);
        await Send("80");
        Assert.Equal("0", await Balance(a, sourceWalletId, "availableMinor"));
        Assert.Equal("20", await Balance(a, sourceWalletId, "heldMinor"));
        Assert.Equal("80", await Balance(b, destinationWalletId));
        await Balanced();
    }
}
