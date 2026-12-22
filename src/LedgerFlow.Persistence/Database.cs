using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
namespace LedgerFlow.Persistence;

public sealed class Member : IdentityUser<Guid>
{
    public bool Active { get; set; } = true;
    public int SecurityVersion
    {
        get; set;
    }
    public DateTime CreatedAt
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = null!;
    public string? ProtectedKey
    {
        get; set;
    }
}
public sealed class Group : IdentityRole<Guid>
{
    public string? Family
    {
        get; set;
    }
    public bool IsSystem
    {
        get; set;
    }
    public DateTime CreatedAt
    {
        get; set;
    }
    public byte[] RowVersion { get; set; } = null!;
}
public sealed class Store(DbContextOptions<Store> options) : IdentityDbContext<Member, Group, Guid>(options)
{
    public const string Local = @"Server=(localdb)\MSSQLLocalDB;Database=LedgerFlowSynthetic;Integrated Security=true;TrustServerCertificate=True";
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Member>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<Group>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<Member>().HasIndex(x => x.NormalizedEmail).IsUnique();
    }
    public async Task<bool> Ready() => await Database.CanConnectAsync() && !(await Database.GetPendingMigrationsAsync()).Any();
}
