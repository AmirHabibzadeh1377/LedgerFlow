using OtpNet;
namespace LedgerFlow.Infrastructure;

public static class TotpService
{
    public static string Generate() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
    public static bool Check(string key, string code, DateTime now) => new Totp(Base32Encoding.ToBytes(key)).VerifyTotp(now, code, out _, VerificationWindow.RfcSpecifiedNetworkDelay);
}
