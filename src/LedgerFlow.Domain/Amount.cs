using System.Globalization;
namespace LedgerFlow.Domain;

public static class Amount
{
    public static long Parse(string value)
    {
        if (value.Length is < 1 or > 13 || value[0] == '0' || value.Any(c => c < '0' || c > '9') || !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount > 1_000_000_000_000)
            throw new FormatException();
        return amount;
    }
}
