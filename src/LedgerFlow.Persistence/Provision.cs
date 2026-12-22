using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Dapper;
using System.Text.RegularExpressions;
using LedgerFlow.Application;
namespace LedgerFlow.Persistence;

public static class Provision
{
    public static async Task Runtime(Store db, string password)
    {
        if (!Regex.IsMatch(password, @"\A[A-Za-z0-9!_]{32,128}\z"))
            throw new InvalidOperationException("Invalid bootstrap secret format.");
        await db.Database.GetDbConnection().ExecuteAsync("""
 declare @sql nvarchar(max);
 if suser_id('ledgerapp') is null begin
 set @sql=N'CREATE LOGIN ledgerapp WITH PASSWORD='+quotename(@password,'''');
 exec sp_executesql @sql;
 end;
 if database_principal_id('ledgerapp') is null create user ledgerapp for login ledgerapp;
 if is_rolemember('LedgerRuntime','ledgerapp')=0 alter role LedgerRuntime add member ledgerapp;
 """, new
        {
            password
        });
    }
    public static async Task Enroll(Store db, ISecurity security, string email, string role, string password, string? secret, string? code)
    {
        if (!email.EndsWith("@example.invalid", StringComparison.Ordinal) || password.Length < 12)
            throw new InvalidOperationException("Use synthetic credentials.");
        if (role != "Customer" && (secret == null || code == null || !security.Verify(security.Protect(secret), code, DateTime.UtcNow)))
            throw new InvalidOperationException("Invalid OTP");
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("declare @r int;exec @r=sp_getapplock @Resource='LedgerFlow:serial',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;if @r<0 throw 51000,'Lock',1");
        var group = await db.Roles.SingleAsync(r => r.Name == role && r.IsSystem);
        var u = new Member { Id = Guid.NewGuid(), UserName = email, Email = email, NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(), CreatedAt = DateTime.UtcNow, SecurityStamp = Guid.NewGuid().ToString(), TwoFactorEnabled = role != "Customer", ProtectedKey = secret == null ? null : security.Protect(secret) };
        u.PasswordHash = new PasswordHasher<Member>().HashPassword(u, password);
        db.Users.Add(u);
        db.UserRoles.Add(new()
        {
            UserId = u.Id,
            RoleId = group.Id
        });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"insert DemoBeneficiaries(UserId,Currency,Label) select {u.Id},Code,concat('Demo ',Code) from Currencies;insert AuditLogs(CreatedAt,Action,TargetType,TargetId,Outcome,TraceId)values(sysutcdatetime(),'Enroll','Users',{u.Id},'Success',convert(nvarchar(36),newid()))");
        await tx.CommitAsync();
    }
}
