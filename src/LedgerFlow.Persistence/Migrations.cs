using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace LedgerFlow.Persistence;

public abstract class ScriptMigration : Migration
{
    protected static void Apply(MigrationBuilder b, string name)
    {
        using var reader = new StreamReader(typeof(Store).Assembly.GetManifestResourceStream($"LedgerFlow.Persistence.{name}.sql")!);
        foreach (var sql in System.Text.RegularExpressions.Regex.Split(reader.ReadToEnd(), @"(?m)^GO\s*$"))
            if (!string.IsNullOrWhiteSpace(sql))
                b.Sql(sql);
    }
}
[DbContext(typeof(Store)), Migration("20261221000100_Access")]
public class Access : ScriptMigration
{
    protected override void Up(MigrationBuilder b)
    {
        Apply(b, "Identity");
        Apply(b, "Access");
        Apply(b, "Permissions");
    }
}

[DbContext(typeof(Store)), Migration("20261221000200_Accounting")]
public class AccountingMigration : ScriptMigration
{
    protected override void Up(MigrationBuilder b) => Apply(b, "Accounting");
}

[DbContext(typeof(Store)), Migration("20261221000300_Events")]
public class EventsMigration : ScriptMigration
{
    protected override void Up(MigrationBuilder b) => Apply(b, "Events");
}

[DbContext(typeof(Store)), Migration("20261221000400_Guards")]
public class GuardsMigration : ScriptMigration
{
    protected override void Up(MigrationBuilder b) => Apply(b, "Guards");
}

[DbContext(typeof(Store)), Migration("20261221000500_Concurrency")]
public class ConcurrencyMigration:ScriptMigration{
 protected override void Up(MigrationBuilder b)=>Apply(b,"Concurrency");
}

[DbContext(typeof(Store)), Migration("20261222000100_SuperAdmin")]
public class SuperAdminMigration : ScriptMigration
{
    protected override void Up(MigrationBuilder b) => b.Sql("""
        declare @id uniqueidentifier=newid();
        insert AspNetRoles(Id,Family,IsSystem,CreatedAt,Name,NormalizedName)
        values(@id,'SuperAdmin',1,sysutcdatetime(),'SuperAdmin','SUPERADMIN');
        insert RolePermissions(RoleId,PermissionId)
        select @id,Id from Permissions where Code not in ('SetupMfa','EnableMfa');
        """);
}
