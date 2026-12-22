using LedgerFlow.Application;
using LedgerFlow.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.DataProtection;
using System.Text;
using System.Threading.RateLimiting;
namespace LedgerFlow.Api;

public static class Startup
{
    public static void Configure(WebApplicationBuilder b)
    {
        var services = b.Services;
        var simulation = (b.Environment.IsDevelopment() || b.Environment.IsEnvironment("Test")) && b.Configuration.GetValue<bool>("Simulator");
        services.AddControllers(o => { if (!simulation) o.Conventions.Add(new HideSimulation()); });

        var protection = services.AddDataProtection().SetApplicationName("LedgerFlow");
        if (b.Configuration["KeyRing"] is string ring)
            protection.PersistKeysToFileSystem(new DirectoryInfo(ring));
        services.AddScoped<IDispatcher, Dispatcher>();
        services.AddSingleton(new LedgerFlow.Infrastructure.CurrencyCache(b.Configuration["Redis"]));
        services.AddScoped(s => new EndpointService(s.GetRequiredService<IDispatcher>(), s.GetRequiredService<LedgerFlow.Infrastructure.CurrencyCache>(), simulation, b.Configuration["Origin"] ?? "https://localhost:8443"));
        services.AddSingleton<ISecurity, Security>();
        var secret = b.Configuration["SigningKey"];
        if (secret?.Length < 32 || secret == null)
            throw new InvalidOperationException("Set SigningKey to at least 32 random characters");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        services.AddSingleton(key);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new()
            {
                ValidIssuer = "LedgerFlow",
                ValidAudience = "LedgerFlow.Admin",
                IssuerSigningKey = key,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
            };
        });
        services.AddMemoryCache();
        services.AddRateLimiter(o =>
        {
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
            {
                if (c.Request.Method == "GET")
                    return RateLimitPartition.GetNoLimiter("reads");
                var id = c.User.FindFirst("sub")?.Value ?? "ip:" + c.Connection.RemoteIpAddress;
                return RateLimitPartition.GetFixedWindowLimiter(id, _ => new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) });
            });
            o.OnRejected = (ctx, ct) => { ctx.HttpContext.Response.Headers.RetryAfter = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? Math.Ceiling(delay.TotalSeconds).ToString() : "60"; throw new Fault(429, "RATE_LIMITED"); };
        });
    }
    public static void Routes(WebApplication app)
    {
        app.Use(async (c, next) =>
        {
            var login = c.Request.Path.Value!.EndsWith("/login", StringComparison.OrdinalIgnoreCase);
            var ip = c.Connection.RemoteIpAddress?.ToString() ?? "local";
            var cache = c.RequestServices.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
            try
            {
                if (login && cache.TryGetValue(ip, out object? n) && n is int count && count >= 5)
                {
                    c.Response.Headers.RetryAfter = "900";
                    throw new Fault(429, "RATE_LIMITED");
                }
                await next();
            }
            catch (Exception e) when (!c.Response.HasStarted)
            {
                var f = e switch
                {
                    Fault error => error,
                    System.Text.Json.JsonException or BadHttpRequestException => new Fault(400, "INVALID_REQUEST"),
                    _ => new Fault(500, "INTERNAL_ERROR")
                };
                if (f.Status == 500)
                    Console.Error.WriteLine($"{c.TraceIdentifier} {e.GetType().Name}");
                if (login && f.Status == 401)
                {
                    lock (cache)
                    {
                        cache.TryGetValue(ip, out object? previous);
                        using var entry = cache.CreateEntry(ip);
                        entry.Value = (previous as int? ?? 0) + 1;
                        entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
                    }
                }
                if (f.CurrentTag != null)
                    c.Response.Headers.ETag = f.CurrentTag;
                c.Response.StatusCode = f.Status;
                await c.Response.WriteAsJsonAsync(new
                {
                    type = "urn:ledgerflow:" + f.Message,
                    title = f.Message,
                    status = f.Status,
                    code = f.Message,
                    traceId = c.TraceIdentifier,
                    errors = new
                    {
                    }
                }, options: null, contentType: "application/problem+json");
            }
        });
        app.UseAuthentication();
        app.UseRateLimiter();
        app.MapControllers();
        app.MapGet("/openapi/v1.json", (EndpointService service) =>
        {
            var file = service.Simulation ? "sandbox" : "public";
            return Results.Stream(typeof(LedgerFlow.Contracts.Operation).Assembly.GetManifestResourceStream($"LedgerFlow.Contracts.{file}.json")!, "application/json");
        });
    }
}
