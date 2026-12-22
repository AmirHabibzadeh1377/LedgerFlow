using System.Text.Json;
namespace LedgerFlow.Contracts;

public record Operation(string Controller, string Verb, string Path, string Name, string Scope, string[] Fields, int Status, string Dto)
{
    public static readonly Dictionary<string, Operation> All = JsonSerializer.Deserialize<Operation[]>(typeof(Operation).Assembly.GetManifestResourceStream("LedgerFlow.Contracts.catalog.json")!, JsonSerializerOptions.Web)!.ToDictionary(o => o.Name);
    public string Family => Scope switch { "self" or "owner" or "participant" or "recipient" => "Customer", "adminAudit" or "auditor" => "Auditor", _ => char.ToUpperInvariant(Scope[0]) + Scope[1..] };
}
