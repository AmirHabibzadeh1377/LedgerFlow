using Xunit;
using LedgerFlow.Domain;
public class Amounts
{
    [Theory, InlineData(""), InlineData("0"), InlineData("-5"), InlineData("1.2"), InlineData("01"), InlineData("1E3"), InlineData("1000000000001"), InlineData("۱"), InlineData("+1"), InlineData("1 ")]
    public void T01(string value) => Assert.Throws<FormatException>(() => Amount.Parse(value));
    [Fact] public void Cap() => Assert.Equal(1000000000000, Amount.Parse("1000000000000"));
}
