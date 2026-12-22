using Xunit;

public partial class Flow
{
    [Fact]
    public async Task VelocityWindowCountsOnlyTheFifthOutgoingOperation()
    {
        time.Advance(TimeSpan.FromDays(1));
        var analyst = await Register("Analyst");
        var payer = await Register();
        var sender = await Wallet(payer);
        var receiver = await Wallet(await Register());
        await Deposit(payer,sender,"2000000");
        var start = time.GetUtcNow();
        for (int i=0;i<6;i++)
        {
            if (i==5) time.Advance(TimeSpan.FromMinutes(6));
            await Call("CreateTransfer",new {
                sourceWalletId=sender,destinationWalletId=receiver,amountMinor="10000",
                currency="IRR",reference=Guid.NewGuid().ToString("N")
            },payer);
            var range = new {
                from=start.UtcDateTime.ToString("O"),
                to=time.GetUtcNow().UtcDateTime.AddSeconds(1).ToString("O"),
                currency="IRR"
            };
            var summary = Body(await Call("Summary",range,analyst));
            Assert.Equal(i<4?"0":"1", summary["velocityAlerts"]!.ToString());
        }
    }
}
