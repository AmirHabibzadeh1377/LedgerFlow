using Xunit;
using LedgerFlow.Domain;
public class MoneyTests
{
    [Theory, InlineData(0, false), InlineData(-1, false), InlineData(80, true), InlineData(81, false)]
    public void T11(long amount, bool expected) => Assert.Equal(expected, new WalletSnapshot(100, 20).CanDebit(amount));
}
