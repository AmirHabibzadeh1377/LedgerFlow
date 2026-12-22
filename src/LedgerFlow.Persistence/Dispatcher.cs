using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using LedgerFlow.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher(Store db, TimeProvider clock, ISecurity security) : IDispatcher
{
    static Dispatcher()
    {
        SqlMapper.AddTypeMap(typeof(DateTime), System.Data.DbType.DateTime2);
        SqlMapper.AddTypeMap(typeof(DateTime?), System.Data.DbType.DateTime2);
    }
    Request req = null!;
    Guid actor, id;
    DateTime now;
    string op = "", family = "";
    string? tag;
    Guid? resource;
    string S(string field) => req.S(field);
    Guid G(string field) => req.G(field);
    SqlConnection Connection => (SqlConnection)db.Database.GetDbConnection();
    System.Data.Common.DbTransaction? Tx => db.Database.CurrentTransaction?.GetDbTransaction();
    int Exec(string sql, object? args = null) => Connection.Execute(sql, args, Tx);
    T Scalar<T>(string sql, object? args = null) => Connection.ExecuteScalar<T>(sql, args, Tx)!;
    List<dynamic> Rows(string sql, object? args = null) => Connection.Query(sql, args, Tx).AsList();
    dynamic One(string sql, object? args = null) => Rows(sql, args).FirstOrDefault() ?? throw new Fault(404, "NOT_FOUND");
    static string Json(object? value) => JsonSerializer.Serialize(value, Options);
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DictionaryKeyPolicy = JsonNamingPolicy.CamelCase, Converters = { new Utc() } };
    sealed class Utc : System.Text.Json.Serialization.JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => r.GetDateTime();
        public override void Write(Utf8JsonWriter w, DateTime t, JsonSerializerOptions o) => w.WriteStringValue(DateTime.SpecifyKind(t, DateTimeKind.Utc));
    }
    static string Tag(byte[] bytes) => "\"" + Convert.ToBase64String(bytes) + "\"";
    void Version(byte[] bytes)
    {
        tag = Tag(bytes);
        if (req.Match == null)
            throw new Fault(428, "PRECONDITION_REQUIRED") { CurrentTag = tag };
        Check(tag == req.Match, 412, "PRECONDITION_FAILED");
    }
    static object? Canonical(JsonElement item) => item.ValueKind switch
    {
        JsonValueKind.Object=>item.EnumerateObject().OrderBy(x=>x.Name,StringComparer.Ordinal).ToDictionary(p=>p.Name,p=>Canonical(p.Value)),
        JsonValueKind.Array=>item.EnumerateArray().Select(Canonical).ToArray(),
        JsonValueKind.String=>item.GetString(),
        _=>item
    };
    string Digest(bool page = false) => Convert.ToHexString(Request.Hash(Json(new { actor, op, fields = req.Data.Where(x => !page || x.Key != "cursor").OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>Canonical(x.Value)) })));
    object Page(IEnumerable<object> items)
    {
        var list = items.ToArray();
        int start = 0, limit = S("limit") == "" ? 25 : int.Parse(S("limit"));
        var cursor = S("cursor");
        if (cursor != "")
        {
            var parts = cursor.Split('.');
            Valid(parts.Length == 2 && parts[1] == security.Cursor(Digest(true) + ":" + parts[0]));
            start = Array.FindIndex(list, x => JsonNode.Parse(Json(x))!["id"]?.ToString() == parts[0]) + 1;
            Valid(start > 0);
        }
        var rows = list.Skip(start).Take(limit).ToArray();
        string? nextCursor = null;
        if (start + limit < list.Length)
        {
            var last = JsonNode.Parse(Json(rows.Last()))!["id"]!.ToString();
            nextCursor = last + "." + security.Cursor(Digest(true) + ":" + last);
        }
        return new
        {
            items = rows,
            nextCursor
        };
    }
    Response Result(object? value = null, string? location = null, string? refresh = null)
    {
        if (req.Op.Status is 201 or 202)
            location ??= "/api/v1/" + req.Op.Path.Replace("{id}", id.ToString()) + (req.Op.Status == 201 ? "/" + resource : "");
        return new(req.Op.Status, req.Op.Status == 204 ? null : Json(value), location, tag, refresh);
    }
    void Audit(string outcome) => Exec("insert AuditLogs(CreatedAt,ActorId,Action,TargetType,TargetId,Outcome,TraceId,Reason) values(@now,@who,@op,@kind,@target,@outcome,@trace,@reason)", new { now, who = actor == Guid.Empty ? (Guid?)null : actor, op, kind = req.Op.Controller, target = resource ?? (id == Guid.Empty ? (Guid?)null : id), outcome, trace = req.Trace, reason = S("reason") });
    void Lock(string key) => Check(Scalar<int>("declare @r int;exec @r=sys.sp_getapplock @Resource=@key,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;select @r", new { key }) >= 0, 503, "RETRY_LATER");
    public async Task<Response> Send(Request request)
    {
        req = request;
        op = req.Op.Name;
        req.Validate();
        var validation = new InputValidator().Validate(req);
        Valid(validation.IsValid);
        for (int attempt = 1; ; attempt++)
        {
            actor = req.Actor;
            id = req.Data.ContainsKey("id") ? G("id") : Guid.Empty;
            tag = null;
            resource = null;
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
            try
            {
                LockRequest();
                now = clock.GetUtcNow().UtcDateTime;
                if (req.Op.Scope is not ("public" or "cookie"))
                    Authorize();
                var response = Execute();
                if (!response.Replay)
                    Audit("Success");
                await tx.CommitAsync();
                return response;
            }
            catch (Rejected) { throw new Fault(401, "UNAUTHENTICATED"); }
            catch (Fault f)
            {
                await tx.RollbackAsync();
                await tx.DisposeAsync();
                Audit(f.Message);
                throw;
            }
            catch (SqlException e) when (e.Number is 1205 or 2601 or 2627 or -2)
            {
                if (tx.GetDbTransaction().Connection != null)
                    await tx.RollbackAsync();
                if (e.Number is 2601 or 2627)
                    throw new Fault(409, "INVALID_STATE");
                if (attempt == 3)
                    throw new Fault(503, "RETRY_LATER");
                await Task.Delay(Random.Shared.Next(20, 100));
            }
        }
    }
    Response Execute()
    {
        return req.Op.Controller switch
        {
            "Auth" or "Users" or "Roles" or "Permissions" => Access(),
            _ => Financial()
        };
    }
}
