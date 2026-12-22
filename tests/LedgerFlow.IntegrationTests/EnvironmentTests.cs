using LedgerFlow.Api;
using LedgerFlow.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public class EnvironmentTests
{
    [Theory, InlineData("Production", true), InlineData("Development", false), InlineData("Test", false)]
    public async Task T47HiddenSimulation(string environment, bool enabled)
    {
        var b = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment, ApplicationName = typeof(Gateway).Assembly.GetName().Name });
        b.Logging.ClearProviders();
        b.WebHost.UseUrls("http://127.0.0.1:0");
        b.Configuration["SigningKey"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        b.Configuration["Simulator"] = enabled.ToString();
        b.Services.AddDbContext<Store>(o => o.UseSqlServer(Store.Local));
        b.Services.AddSingleton(TimeProvider.System);
        Startup.Configure(b);
        await using var app = b.Build();
        Startup.Routes(app);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var doc = await client.GetStringAsync("/openapi/v1.json");
        Assert.DoesNotContain("/simulate", doc);
        foreach (var type in new[] { "deposits", "withdrawals" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/v1/{type}/{Guid.NewGuid()}/simulate", new
            {
            })).StatusCode);
        var response = await client.GetAsync("/api/v1/wallets");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }
}
