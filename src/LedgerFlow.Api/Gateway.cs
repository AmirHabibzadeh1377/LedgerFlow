using LedgerFlow.Contracts;
using LedgerFlow.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using LedgerFlow.Infrastructure;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Security.Claims;
namespace LedgerFlow.Api;

public class HideSimulation : IApplicationModelConvention
{
    public void Apply(ApplicationModel model)
    {
        foreach (var c in model.Controllers)
            foreach (var a in c.Actions.Where(a => a.ActionName.StartsWith("Simulate")).ToArray())
                c.Actions.Remove(a);
    }
}
public class Security(IDataProtectionProvider provider, SymmetricSecurityKey key) : ISecurity
{
    readonly IDataProtector protector = provider.CreateProtector("LedgerFlow.Totp");
    public string NewKey() => TotpService.Generate();
    public string Protect(string secret) => protector.Protect(secret);
    public bool Verify(string secret, string code, DateTime now) => TotpService.Check(protector.Unprotect(secret), code, now);
    public string Cursor(string value) => Convert.ToHexString(HMACSHA256.HashData(key.Key, Encoding.UTF8.GetBytes(value)));
    public string Sign(Guid user, Guid session, int version, DateTime now) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = "LedgerFlow",
        Audience = "LedgerFlow.Admin",
        IssuedAt = now,
        NotBefore = now,
        Expires = now.AddMinutes(10),
        Claims = new Dictionary<string, object> { { "sub", user.ToString() }, { "sid", session.ToString() }, { "ver", version } },
        SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
    });
}
public record EndpointService(IDispatcher Bus, CurrencyCache Cache, bool Simulation, string Origin);
public abstract class Gateway(EndpointService service) : ControllerBase
{
    protected async Task<IActionResult> Dispatch(string name)
    {
        var op = Operation.All[name];
        var fields = new Dictionary<string, JsonElement>();
        foreach (var (k, v) in RouteData.Values)
            if (k != "action" && k != "controller")
                fields.Add(k, JsonSerializer.SerializeToElement(v));
        foreach (var (k, v) in Request.Query)
        {
            Fault.Valid(op.Verb == "GET" && v.Count == 1 && fields.TryAdd(k, JsonSerializer.SerializeToElement(v[0])));
        }
        if (Request.ContentLength > 0 || Request.Headers.ContainsKey("Transfer-Encoding") || op.Verb != "GET" && op.Fields.Length > 0)
        {
            Fault.Valid(op.Verb != "GET" && Request.HasJsonContentType());
            using var doc = await JsonDocument.ParseAsync(Request.Body, new()
            {
                AllowDuplicateProperties = false
            });
            Fault.Valid(doc.RootElement.ValueKind == JsonValueKind.Object);
            foreach (var p in doc.RootElement.EnumerateObject())
                Fault.Valid(fields.TryAdd(p.Name, p.Value.Clone()));
        }
        Guid.TryParse(User.FindFirstValue("sub"), out var actor);
        Guid.TryParse(User.FindFirstValue("sid"), out var sid);
        bool hasVersion = int.TryParse(User.FindFirstValue("ver"), out var version);
        if (op.Scope == "cookie")
            Fault.Auth(Request.Headers.Origin.ToString() == service.Origin && Request.Cookies["csrf"] is { Length: 64 } csrf && csrf == Request.Headers["X-CSRF"].ToString());
        else if (op.Scope != "public")
            Fault.Auth(hasVersion && actor != Guid.Empty && sid != Guid.Empty);
        bool currencies = name == "ListCurrencies" && fields.Count == 0;
        var list = currencies ? await service.Cache.Get() : null;
        var result = await service.Bus.Send(new(op, fields, HttpContext.TraceIdentifier, actor, sid, version, Request.Headers.IfMatch.FirstOrDefault(), Request.Cookies["refresh"], Request.Headers["Idempotency-Key"].FirstOrDefault(), service.Simulation, list));
        if (currencies && list == null && result.Json != null)
            await service.Cache.Set(result.Json);
        Response.Headers.CacheControl = "no-store";
        if (result.Refresh != null)
        {
            var options = new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromDays(7), Path = "/" };
            Response.Cookies.Append("refresh", result.Refresh, options);
            options.HttpOnly = false;
            Response.Cookies.Append("csrf", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), options);
        }
        if (name == "Logout")
        {
            Response.Cookies.Delete("refresh");
            Response.Cookies.Delete("csrf");
        }
        if (result.Location != null)
            Response.Headers.Location = result.Location;
        if (result.Tag != null)
            Response.Headers.ETag = result.Tag;
        if (result.Replay)
            Response.Headers["Idempotent-Replay"] = "true";
        return result.Status == 204 ? NoContent() : new ContentResult { Content = result.Json, ContentType = op.Dto == "CSV" ? "text/csv; charset=utf-8" : "application/json", StatusCode = result.Status };
    }
}
