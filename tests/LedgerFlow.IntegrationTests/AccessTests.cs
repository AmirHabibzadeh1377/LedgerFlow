using LedgerFlow.Application;
using Xunit;
using OtpNet;
public partial class Flow
{
    [Fact]
    public async Task T07Mfa()
    {
        var credentials = new
        {
            email = Guid.NewGuid() + "@example.invalid",
            password = "SyntheticAccount!45"
        };
        var id = Id(await Call("Register", credentials));
        var token = await Call("Login", credentials);
        var a = new Account(id, Session(token), token.Refresh!);
        var uri = Body(await Call("SetupMfa", new
        {
            credentials.password
        }, a))["otpauthUri"]!.ToString();
        var totp = new Totp(Base32Encoding.ToBytes(uri.Split("secret=")[1].Split('&')[0]));
        var code = totp.ComputeTotp(time.GetUtcNow().UtcDateTime);
        await Call("EnableMfa", new
        {
            code
        }, a);
        await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a: a));
        var login = Body(await Call("Login", credentials));
        Assert.Null(login["accessToken"]);
        var challengeId = login["challengeId"]!.ToString();
        var valid = await Call("VerifyLogin", new
        {
            challengeId,
            code
        });
        Assert.NotNull(valid.Refresh);
        await Assert.ThrowsAsync<Fault>(() => Call("VerifyLogin", new { challengeId, code }));
        var second = Body(await Call("Login", credentials))["challengeId"]!.ToString();
        time.Advance(TimeSpan.FromMinutes(4));
        await Assert.ThrowsAsync<Fault>(() => Call("VerifyLogin", new { challengeId = second, code }));
    }
    [Fact]
    public async Task T05T09RoleAndVersion()
    {
        var admin = await Register("Admin");
        var a = await Register();
        await Call("ListUsers", a: admin);
        await Call("ListRoles", a: admin);
        var permission = Body(await Call("ListPermissions", new
        {
            limit = "100"
        }, admin))["items"]!.AsArray().First(p => p!["code"]!.ToString() == "GetMe")!;
        var pid = permission["id"]!.ToString();
        await Call("GetPermission", new
        {
            id = pid
        }, admin);
        await Call("MyPermissions", a: a);
        var role = Id(await Call("CreateRole", new
        {
            name = Guid.NewGuid().ToString()
        }, admin));
        var tag = (await Call("GetRole", new
        {
            id = role
        }, admin)).Tag;
        var update = new
        {
            id = role,
            permissionIds = new[] { pid },
            reason = "synthetic test"
        };
        var result = await Call("SetRolePermissions", update, admin, match: tag);
        Assert.Equal(412, (await Assert.ThrowsAsync<Fault>(() => Call("SetRolePermissions", update, admin, match: tag))).Status);
        var user = await Call("GetUser", new
        {
            id = a.Id
        }, admin);
        var assignment = await Call("SetUserRoles", new
        {
            id = a.Id,
            roleIds = new[] { role },
            reason = "synthetic test"
        }, admin, match: user.Tag);
        await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a: a));
        await Assert.ThrowsAsync<Fault>(() => Call("DeleteRole", new { id = role }, admin, match: result.Tag));
        var cleared = await Call("SetUserRoles", new
        {
            id = a.Id,
            roleIds = Array.Empty<string>(),
            reason = "synthetic test"
        }, admin, match: assignment.Tag);
        await Call("SetUserStatus", new
        {
            id = a.Id,
            status = "Disabled",
            reason = "synthetic test"
        }, admin, match: cleared.Tag);
        await Call("DeleteRole", new
        {
            id = role
        }, admin, match: result.Tag);
        await Call("ListSessions", a: admin);
        await Call("Logout", a: admin);
        await Assert.ThrowsAsync<Fault>(() => Call("GetMe", a: admin));
    }
    [Fact]
    public async Task RiskAndHolds()
    {
        var a = await Register();
        var risk = await Register("Risk");
        var id = await Wallet(a);
        await Call("ListCurrencies", a: a);
        await Call("ListWallets", a: a);
        await Call("GetWallet", new
        {
            id
        }, a);
        var change = new
        {
            id,
            reason = "demo change"
        };
        await Call("FreezeWallet", change, risk);
        await Assert.ThrowsAsync<Fault>(() => Call("CloseWallet", change, a));
        await Call("UnfreezeWallet", change, risk);
        var limits = await Call("GetLimits", new
        {
            id
        }, a);
        await Call("SetLimits", new
        {
            id,
            perTransferMinor = "100",
            dailyMinor = "300",
            reason = "test limits"
        }, risk, match: limits.Tag);
        await Deposit(a, id);
        var reserve = new
        {
            id,
            currency = "IRR",
            amountMinor = "50",
            reason = "synthetic hold",
            expiresAt = time.GetUtcNow().UtcDateTime.AddMinutes(2).ToString("O")
        };
        var holdId = Id(await Call("PlaceHold", reserve, risk));
        await Call("ListHolds", new
        {
            id
        }, a);
        Assert.Equal("50", await Balance(a, id, "heldMinor"));
        await Call("ReleaseHold", new
        {
            id,
            holdId,
            reason = "demo release"
        }, risk);
        await Call("PlaceHold", reserve, risk);
        time.Advance(TimeSpan.FromMinutes(3));
        await using var db = Open();
        await new LedgerFlow.Persistence.Dispatcher(db, time, new Tokens()).Maintain();
        Assert.Equal("0", await Balance(a, id, "heldMinor"));
        var b = await Register();
        await Call("CloseWallet", new
        {
            id = await Wallet(b),
            reason = "close demo"
        }, b);
        await Balanced();
    }
}
