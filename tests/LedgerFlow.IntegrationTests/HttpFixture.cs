using LedgerFlow.Api;
using LedgerFlow.Application;
using LedgerFlow.Contracts;
using LedgerFlow.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public partial class Flow : IAsyncLifetime
{
    WebApplication? host;
    HttpClient? client;
    readonly Dictionary<Guid, string> tokens = new();
    readonly Dictionary<string, string> csrf = new();
    bool direct;
    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("LedgerHttp") != "1")
            return;
        var b = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Test", ApplicationName = typeof(Gateway).Assembly.GetName().Name });
        b.WebHost.UseUrls("http://127.0.0.1:0");
        b.Logging.ClearProviders();
        b.Configuration["SigningKey"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        b.Configuration["Simulator"] = "true";
        b.Configuration["Origin"] = "https://localhost:8443";
        b.Services.AddDbContext<Store>(o => o.UseSqlServer(Connection));
        b.Services.AddSingleton<TimeProvider>(time);
        Startup.Configure(b);
        b.Services.PostConfigure<JwtBearerOptions>("Bearer", options => options.TokenValidationParameters.LifetimeValidator = (start, end, _, _) => start <= time.GetUtcNow().UtcDateTime && end > time.GetUtcNow().UtcDateTime);
        host = b.Build();
        Startup.Routes(host);
        await host.StartAsync();
        client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = new Uri(host.Urls.Single()) };
        await using var db = Open();
        await db.Database.MigrateAsync();
    }
    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (host != null)
            await host.DisposeAsync();
    }
    async Task<Response> SendHttp(Operation op, Dictionary<string, JsonElement> data, Account? account, string? key, string? match)
    {
        var path = "/api/v1/" + op.Path;
        foreach (var k in data.Keys.ToArray())
        {
            if (!path.Contains("{" + k + "}"))
                continue;
            path = path.Replace("{" + k + "}", Uri.EscapeDataString(data[k].ToString()));
            data.Remove(k);
        }
        if (op.Verb == "GET" && data.Count > 0)
            path += "?" + string.Join("&", data.Select(k => k.Key + "=" + Uri.EscapeDataString(k.Value.ToString())));
        using var message = new HttpRequestMessage(new HttpMethod(op.Verb), path);
        if (op.Verb != "GET" && data.Count > 0)
            message.Content = JsonContent.Create(data);
        if (account != null)
        {
            if (op.Scope == "cookie")
            {
                var cookie = csrf[account.Refresh];
                message.Headers.Add("Origin", "https://localhost:8443");
                message.Headers.Add("Cookie", "refresh=" + account.Refresh + "; csrf=" + cookie);
                message.Headers.Add("X-CSRF", cookie);
            }
            else
                message.Headers.Add("Authorization", "Bearer " + tokens[account.Sid]);
        }
        message.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        if (match != null)
            message.Headers.Add("If-Match", match);
        using var response = await client!.SendAsync(message);
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            var problem = JsonDocument.Parse(text).RootElement;
            throw new Fault((int)response.StatusCode, problem.GetProperty("code").GetString()!);
        }
        string? refresh = null;
        if (response.Headers.TryGetValues("Set-Cookie", out var values) && op.Name != "Logout")
        {
            var cookies = values.Select(s => s.Split(';')[0].Split('=')).ToDictionary(v => v[0], v => v[1]);
            refresh = cookies["refresh"];
            csrf[refresh] = cookies["csrf"];
            var result = JsonDocument.Parse(text).RootElement;
            var jwt = result.GetProperty("accessToken").GetString()!;
            var sid = Guid.Parse(new JsonWebToken(jwt).GetClaim("sid").Value);
            tokens[sid] = jwt;
        }
        if (Environment.GetEnvironmentVariable("CoverageFile") is string file)
            await File.AppendAllTextAsync(file, op.Name + "\n");
        return new Response((int)response.StatusCode, text.Length == 0 ? null : text, response.Headers.Location?.ToString(), response.Headers.ETag?.ToString(), refresh, response.Headers.Contains("Idempotent-Replay"));
    }
    Guid Session(Response result) => client == null || direct ? Guid.Parse(Body(result)["accessToken"]!.ToString()) : Guid.Parse(new JsonWebToken(Body(result)["accessToken"]!.ToString()).GetClaim("sid").Value);
}
