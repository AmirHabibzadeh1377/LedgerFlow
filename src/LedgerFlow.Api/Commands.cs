using LedgerFlow.Persistence;
using LedgerFlow.Application;
using Microsoft.EntityFrameworkCore;
namespace LedgerFlow.Api;

public static class Commands
{
    static string Hidden()
    {
        if (Console.IsInputRedirected)
            return Console.ReadLine() ?? "";
        string value = "";
        while (true)
        {
            var k = Console.ReadKey(true);
            if (k.Key == ConsoleKey.Enter)
                return value;
            if (k.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0)
                    value = value[..^1];
            }
            else if (!char.IsControl(k.KeyChar))
                value += k.KeyChar;
        }
    }
    public static async Task Run(WebApplication app, string[] args)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<Store>();
        var security = services.GetRequiredService<ISecurity>();
        if (args[0] == "replay")
        {
            var eventId = Guid.Parse(args[1]);
            await using var tx = await db.Database.BeginTransactionAsync();
            var n = await db.Database.ExecuteSqlInterpolatedAsync($"update OutboxMessages set PublishedAt=null,LeaseUntil=null,DeadAt=null,Attempts=0,NextAttemptAt=sysutcdatetime() where EventId={eventId}");
            if (n != 1)
                throw new InvalidOperationException("Unknown event");
            await db.Database.ExecuteSqlInterpolatedAsync($"insert AuditLogs(CreatedAt,Action,TargetType,TargetId,Outcome,TraceId)values(sysutcdatetime(),'Replay','Outbox',{eventId},'Success',convert(nvarchar(36),newid()))");
            await tx.CommitAsync();
            return;
        }
        if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Test"))
            throw new InvalidOperationException("Demo environments only");
        if (args[0] == "reset-mfa")
        {
            var normalized=args[1].ToUpperInvariant();
            Console.WriteLine("Re-enter the account password");
            var password=Hidden();
            var user=await db.Users.SingleAsync(u=>u.NormalizedEmail==normalized&&u.Active&&u.TwoFactorEnabled);
            var hasher=new Microsoft.AspNetCore.Identity.PasswordHasher<Member>();
            if(hasher.VerifyHashedPassword(user,user.PasswordHash!,password)==Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
                throw new InvalidOperationException("Credentials rejected");
            var replacement=security.NewKey();
            Console.WriteLine($"otpauth://totp/LedgerFlow:{Uri.EscapeDataString(user.Email!)}?secret={replacement}&issuer=LedgerFlow");
            Console.WriteLine("Confirm replacement OTP");
            var protectedKey=security.Protect(replacement);
            if(!security.Verify(protectedKey,Hidden(),DateTime.UtcNow))throw new InvalidOperationException("Invalid OTP");
            await using var tx=await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("declare @r int;exec @r=sp_getapplock @Resource='LedgerFlow:serial',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;if @r<0 throw 51000,'Lock',1");
            user.ProtectedKey=protectedKey;
            user.SecurityVersion++;
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"update Sessions set RevokedAt=sysutcdatetime() where UserId={user.Id} and RevokedAt is null;insert AuditLogs(CreatedAt,Action,TargetType,TargetId,Outcome,TraceId)values(sysutcdatetime(),'ResetMfa','Users',{user.Id},'Success',convert(nvarchar(36),newid()))");
            await tx.CommitAsync();
            return;
        }
        var people = args[0] == "demo" ? new[] { "Customer", "Customer", "Finance", "Finance", "Admin", "Risk", "Auditor", "Analyst", "Simulator" } : [args[1]];
        int i = 0;
        foreach (var role in people)
        {
            string email = args[0] == "demo" ? role.ToLowerInvariant() + (++i) + "@example.invalid" : args[2];
            if (await db.Users.AnyAsync(x => x.NormalizedEmail == email.ToUpper()))
            {
                Console.WriteLine("Already enrolled " + email);
                continue;
            }
            Console.WriteLine("Enter password (12+ characters) for " + email);
            var password = Hidden();
            string? secret = null, code = null;
            if (role != "Customer")
            {
                secret = security.NewKey();
                Console.WriteLine($"Scan or import locally: otpauth://totp/LedgerFlow:{email}?secret={secret}&issuer=LedgerFlow");
                Console.WriteLine("Confirm OTP:");
                code = Hidden();
            }
            await Provision.Enroll(db, security, email, role, password, secret, code);
        }
    }
}
