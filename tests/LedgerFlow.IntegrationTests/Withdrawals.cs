using LedgerFlow.Application;
using Xunit;
public partial class Flow
{
    async Task<Guid> Withdraw(Account a, Guid walletId, string amountMinor)
    {
        var beneficiaryId = Body(await Call("GetMe", a: a))["beneficiaries"]!.AsArray().First(x => x!["currency"]!.ToString() == "IRR")!["beneficiaryId"]!.ToString();
        return Id(await Call("CreateWithdrawal", new
        {
            beneficiaryId,
            walletId,
            amountMinor,
            currency = "IRR",
            reference = "withdraw"
        }, a));
    }
    [Theory, InlineData("Success", "20"), InlineData("Failed", "100"), InlineData("Cancel", "100")]
    public async Task T22T23T24Reserve(string outcome, string expected)
    {
        var a = await Register();
        var w = await Wallet(a);
        await Deposit(a, w);
        var id = await Withdraw(a, w, "80");
        Assert.Equal("20", await Balance(a, w, "availableMinor"));
        if (outcome == "Cancel")
            await Call("CancelWithdrawal", new
            {
                id,
                reason = "cancel demo"
            }, a);
        else
        {
            await Pump();
            var sim = await Register("Simulator");
            var providerRef = Body(await Call("GetWithdrawal", new
            {
                id
            }, a))["providerRef"]!.ToString();
            await Call("SimulateWithdrawal", new
            {
                id,
                providerRef,
                outcome = "Timeout"
            }, sim);
            await Pump();
            Assert.Equal("80", await Balance(a, w, "heldMinor"));
            await Call("SimulateWithdrawal", new
            {
                id,
                providerRef,
                outcome
            }, sim);
            await Pump();
            await Call("SimulateWithdrawal", new
            {
                id,
                providerRef,
                outcome
            }, sim);
        }
        await Pump();
        Assert.Equal(expected, await Balance(a, w));
        Assert.Equal("0", await Balance(a, w, "heldMinor"));
        await Balanced();
    }
    [Fact]
    public async Task T27ConcurrentRefunds()
    {
        var a = await Register();
        var b = await Register();
        var sourceWalletId = await Wallet(a);
        var destinationWalletId = await Wallet(b);
        await Deposit(a, sourceWalletId);
        var id = Id(await Call("CreateTransfer", new
        {
            sourceWalletId,
            destinationWalletId,
            amountMinor = "100",
            currency = "IRR",
            reference = "original"
        }, a));
        using var barrier = new Barrier(2);
        async Task<bool> Refund()
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(10)));
            try
            {
                await Call("RefundTransfer", new
                {
                    id,
                    reference = Guid.NewGuid().ToString(),
                    currency = "IRR",
                    amountMinor = "60",
                    reason = "partial"
                }, b);
                return true;
            }
            catch (Fault f) when (f.Status == 409) { return false; }
        }
        Assert.Single(await Task.WhenAll(Task.Run(Refund), Task.Run(Refund)), x => x);
        Assert.Equal("60", await Balance(a, sourceWalletId));
        await Balanced();
    }
}
