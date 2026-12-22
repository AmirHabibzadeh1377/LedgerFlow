using LedgerFlow.Contracts;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace LedgerFlow.Application;

public class Fault(int status, string code) : Exception(code)
{
    public int Status => status;
    public string? CurrentTag
    {
        get; init;
    }
    public static void Check(bool test, int status = 409, string code = "INVALID_STATE")
    {
        if (!test)
            throw new Fault(status, code);
    }
    public static void Valid(bool test) => Check(test, 400, "INVALID_REQUEST");
    public static void Found(bool test) => Check(test, 404, "NOT_FOUND");
    public static void Allowed(bool test) => Check(test, 403, "FORBIDDEN");
    public static void Auth(bool test) => Check(test, 401, "UNAUTHENTICATED");
}
public record Request(Operation Op, Dictionary<string, JsonElement> Data, string Trace, Guid Actor, Guid Session, int Version, string? Match, string? Cookie, string? Key, bool Sandbox, string? CachedCurrencies = null)
{
    public string S(string field) => Data.TryGetValue(field, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    public Guid G(string field) => Parse(S(field));
    public static Guid Parse(string? s)
    {
        Fault.Valid(Guid.TryParseExact(s, "D", out var id) && id != Guid.Empty);
        return id;
    }
    public DateTime Time(string field)
    {
        var s = S(field);
        Fault.Valid(DateTime.TryParseExact(s, ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var t));
        return t;
    }
    public static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    public bool Unique => Op.Name == "SetLimits" || Op.Verb == "POST" && Op.Name != "QuoteTransfer" && Op.Controller is "Wallets" or "Balances" or "Deposits" or "Withdrawals" or "Transactions" or "Transfers" or "Settlements" or "Reconciliation";
    public void Validate()
    {
        var expected = Op.Fields.Concat(Regex.Matches(Op.Path, @"\{(\w+)\}").Select(m => m.Groups[1].Value)).ToArray();
        Fault.Valid(expected.All(Data.ContainsKey));
        if (Unique)
            Parse(Key);
        foreach (var (k, v) in Data)
        {
            Fault.Valid(expected.Contains(k) || Op.Dto.EndsWith("[]") && k is "limit" or "cursor" || Op.Name == "ListTransactions" && k is "type" or "status" or "currency" or "from" or "to" or "reference" or "walletId");
            if (k is "roleIds" or "permissionIds" or "rows")
            {
                Fault.Valid(v.ValueKind == JsonValueKind.Array && v.GetArrayLength() <= (k == "rows" ? 5000 : 100));
                if (k != "rows")
                    Fault.Valid(v.EnumerateArray().Select(x => Parse(x.ToString())).Distinct().Count() == v.GetArrayLength());
                continue;
            }
            if (k.EndsWith("Minor") && v.ValueKind != JsonValueKind.String)
                throw new Fault(422, "INVALID_AMOUNT");
            var s = S(k);
            Fault.Valid(s.Length is > 0 and <= 4096);
            if (k == "id" || k.EndsWith("Id") && k is not ("statementId" or "traceId"))
                G(k);
            if (k is "reference" or "providerRef")
                Fault.Valid(Regex.IsMatch(s, @"\A[a-zA-Z0-9_-]{1,64}\z"));
            if (k == "currency")
                Fault.Check(s is "USD" or "IRR", 422, "CURRENCY_MISMATCH");
            if (k is "statementId" or "traceId")
                Fault.Valid(s.Length <= 128);
            if (k == "name")
                Fault.Valid(s.Trim().Length is > 0 and <= 64);
            if (k == "reason")
                Fault.Valid(s.Trim().Length is >= 5 and <= 400);
            if (k == "evidence")
                Fault.Valid(s.Trim().Length is >= 10 and <= 1000);
            if (k == "limit")
                Fault.Valid(int.TryParse(s, out var n) && n is > 0 and <= 100);
            if (k is "cutoff" or "asOf" or "expiresAt" or "to" or "from")
                Time(k);
        }
        if (Data.ContainsKey("from") || Data.ContainsKey("to"))
            Fault.Valid((Time("to") - Time("from")).TotalDays is > 0 and <= 31);
    }
}
public record Response(int Status, string? Json = null, string? Location = null, string? Tag = null, string? Refresh = null, bool Replay = false);
public interface IDispatcher
{
    Task<Response> Send(Request request);
}
public interface ISecurity
{
    string Sign(Guid user, Guid session, int version, DateTime now);
    string NewKey();
    string Protect(string key);
    bool Verify(string protectedKey, string code, DateTime now);
    string Cursor(string value);
}
