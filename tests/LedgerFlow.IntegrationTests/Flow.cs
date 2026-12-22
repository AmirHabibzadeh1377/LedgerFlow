using LedgerFlow.Application;
using LedgerFlow.Persistence;
using LedgerFlow.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
public partial class Flow
{
    string? isolatedConnection;
    string Connection => isolatedConnection ?? Environment.GetEnvironmentVariable("TestSql") ?? Store.Local.Replace("Synthetic", "SyntheticTests");
    Store Open() => new(new DbContextOptionsBuilder<Store>().UseSqlServer(Connection).Options);
    readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);
    sealed class Tokens : ISecurity
    {
        public string Sign(Guid user, Guid session, int version, DateTime now) => session.ToString();
        public string Cursor(string value) => Convert.ToHexString(Request.Hash(value));
        static readonly Microsoft.AspNetCore.DataProtection.IDataProtector Protector = new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider().CreateProtector("Unit");
        public string Protect(string key) => Convert.ToBase64String(Protector.Protect(System.Text.Encoding.UTF8.GetBytes(key)));
        public string NewKey() => LedgerFlow.Infrastructure.TotpService.Generate();
        public bool Verify(string protectedKey, string code, DateTime now) => LedgerFlow.Infrastructure.TotpService.Check(System.Text.Encoding.UTF8.GetString(Protector.Unprotect(Convert.FromBase64String(protectedKey))), code, now);
    }
    record Account(Guid Id, Guid Sid, string Refresh, int Version = 0);
    async Task<Response> Call(string name, object? fields = null, Account? a = null, string? key = null, string? match = null)
    {
        await using var db = Open();
        var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(fields ?? new
        {
        }))!;
        var response = client != null && !direct ? await SendHttp(Operation.All[name], data, a, key, match) : await new Dispatcher(db, time, new Tokens()).Send(new(Operation.All[name], data, Guid.NewGuid().ToString(), a?.Id ?? default, a?.Sid ?? default, a?.Version ?? 0, match, a?.Refresh, key ?? Guid.NewGuid().ToString(), true));
        Assert.Equal(Operation.All[name].Status, response.Status);
        if (response.Status == 204)
            Assert.Null(response.Json);
        else if (name != "ExportTransactions")
        {
            var body = Body(response);
            Assert.NotNull(body);
            if (Operation.All[name].Dto.EndsWith("[]"))
                Assert.IsType<JsonArray>(body["items"]);
            if (response.Status is 201 or 202)
                Assert.StartsWith("/api/v1/", response.Location);
        }
        return response;
    }
    static JsonNode Body(Response r) => JsonNode.Parse(r.Json!)!;
    static Guid Id(Response r) => Guid.Parse(Body(r)["id"]!.ToString());
    async Task<Account> Register(string role = "Customer")
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
        var credentials = new
        {
            email = $"{Guid.NewGuid():N}@example.invalid",
            password = "Synthetic-Only!42"
        };
        if (role == "SuperAdmin" || (role != "Customer" && client != null && !direct))
        {
            ISecurity service = client != null && !direct ? host!.Services.GetRequiredService<ISecurity>() : new Tokens();
            var secret = service.NewKey();
            var totp = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(secret));
            await Provision.Enroll(db, service, credentials.email, role, credentials.password, secret, totp.ComputeTotp());
            var employee = await db.Users.SingleAsync(u => u.Email == credentials.email);
            var login = Body(await Call("Login", credentials));
            var verified = await Call("VerifyLogin", new
            {
                challengeId = login["challengeId"]!.ToString(),
                code = totp.ComputeTotp(time.GetUtcNow().UtcDateTime)
            });
            return new(employee.Id, Session(verified), verified.Refresh!);
        }
        var user = Id(await Call("Register", credentials));
        var token = await Call("Login", credentials);
        if (role != "Customer")
            await db.Database.GetDbConnection().ExecuteAsync("update AspNetUserRoles set RoleId=(select Id from AspNetRoles where Name=@role) where UserId=@user", new
            {
                role,
                user
            });
        return new(user, Session(token), token.Refresh!);
    }
    [Fact]
    public async Task T06ReuseRevokesFamily()
    {
        var a = await Register();
        var token = await Call("Refresh", a: a);
        Assert.NotEqual(a.Refresh, token.Refresh);
        Assert.Equal(401, (await Assert.ThrowsAsync<Fault>(() => Call("Refresh", a: a))).Status);
        await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a: a));
    }
    [Fact]
    public async Task T04CustomerCannotListUsers()
    {
        var a = await Register();
        Assert.Equal(403, (await Assert.ThrowsAsync<Fault>(() => Call("ListUsers", a: a))).Status);
        Assert.Equal(a.Id, Id(await Call("GetMe", a: a)));
        await Call("RevokeSession", new
        {
            id = a.Sid
        }, a);
        Assert.Equal(401, (await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a: a))).Status);
    }
    [Fact]
    public async Task T08AdminCannotDisableSelf()
    {
        var a = await Register("Admin");
        Assert.Equal(403, (await Assert.ThrowsAsync<Fault>(() => Call("SetUserStatus", new { id = a.Id, status = "Disabled", reason = "test change" }, a))).Status);
    }
}
