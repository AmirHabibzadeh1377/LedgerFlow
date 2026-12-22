using LedgerFlow.Application;
using System.Text.Json;
using System.Text.RegularExpressions;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    const string Batches = "select b.Id,b.CreatedAt,b.Status,b.Currency,b.Cutoff,convert(varchar(40),b.NetMinor) NetMinor,b.CreatedBy,b.ApprovedBy,(select count(*) from Items where BatchId=b.Id) ItemCount from Batches b";
    Response Settlement()
    {
        var currency = S("currency");
        if (op == "ListSettlements")
            return Result(Page(Rows(Batches + " order by b.CreatedAt desc,b.Id desc")));
        if (op == "CreateSettlement")
        {
            var cutoff = req.Time("cutoff");
            Valid(cutoff < now);
            var items = Rows("""
 select top(1000) Id,iif(Type='Deposit',AmountMinor,-AmountMinor) Amount from Transactions t
 where Currency=@currency and PostedAt<=@cutoff and Type in ('Deposit','Withdrawal') and Status='Posted'
 and not exists(select 1 from Items where TransactionId=t.Id) order by PostedAt,Id
 """, new
            {
                currency,
                cutoff
            });
            Check(items.Count > 0);
            id = Guid.NewGuid();
            resource = id;
            Exec("insert Batches(Id,CreatedAt,Currency,Cutoff,Status,CreatedBy,NetMinor) values(@id,@now,@currency,@cutoff,'Draft',@actor,0)", new
            {
                id,
                now,
                currency,
                cutoff,
                actor
            });
            long gross = 0, net = 0;
            foreach (var x in items)
            {
                long amount = x.Amount;
                if (gross + Math.Abs(amount) > 1000000000000)
                    break;
                gross += Math.Abs(amount);
                net += amount;
                Exec("insert Items(CreatedAt,BatchId,TransactionId,SignedMinor) values(@now,@id,@tx,@amount)", new
                {
                    now,
                    id,
                    tx = x.Id,
                    amount
                });
            }
            Exec("update Batches set NetMinor=@net where Id=@id", new
            {
                id,
                net
            });
        }
        else
        {
            var b = One(Batches + " where b.Id=@id", new
            {
                id
            });
            switch (op)
            {
                case "ListSettlementItems":
                    return Result(Page(Rows("select Id,CreatedAt,TransactionId,convert(varchar(32),SignedMinor) SignedMinor from Items where BatchId=@id order by Id", new
                    {
                        id
                    })));
                case "ApproveSettlement":
                    Allowed(b.CreatedBy != actor);
                    Check(b.Status == "Draft");
                    Exec("update Batches set Status='Approved',ApprovedBy=@actor,ApprovedAt=@now,UpdatedAt=@now where Id=@id", new
                    {
                        actor,
                        now,
                        id
                    });
                    break;
                case "ExecuteSettlement":
                case "RetrySettlement":
                    Check(b.Status == (op == "RetrySettlement" ? "Failed" : "Approved"));
                    Exec("update Batches set Status='Processing',UpdatedAt=@now where Id=@id", new
                    {
                        id,
                        now
                    });
                    Emit("SettlementRequested", id);
                    break;
            }
        }
        return Result(One(Batches + " where b.Id=@id", new
        {
            id
        }), "/api/v1/settlements/" + id);
    }
    void CompleteBatch()
    {
        var b = One("select * from Batches where Id=@id", new
        {
            id
        });
        if (b.Status != "Processing")
            return;
        if (b.NetMinor != 0)
            Exec("exec Accounting.PostEntry @batch=@id,@now=@now,@trace=@trace", new
            {
                id,
                now,
                trace = req.Trace
            });
        Exec("update Batches set Status='Completed',CompletedAt=@now,UpdatedAt=@now where Id=@id", new
        {
            id,
            now
        });
        Emit("SettlementCompleted", id);
    }
    const string Runs = "select r.Id,r.CreatedAt,r.StatementId,r.Status,r.Currency,r.FromUtc [from],r.ToUtc [to],r.MatchedCount,(select count(*) from Discrepancies where RunId=r.Id) Differences from Runs r";
    const string Diffs = "select d.Id,d.CreatedAt,d.Kind,d.Status,d.GroupKey,d.ExpectedJson,d.ActualJson,d.Evidence,d.RunId,d.TransactionId from Discrepancies d";
    object RunView(dynamic r) => new { r.Id, r.CreatedAt, r.StatementId, r.Status, r.Currency, r.From, r.To, counts = new { matched = r.MatchedCount, differences = r.Differences } };
    object DiffView(dynamic d) => new { d.Id, d.CreatedAt, d.Kind, d.Status, providerRef = ((string)d.GroupKey).Split(':').Last(), expected = d.ExpectedJson == null ? null : JsonSerializer.Deserialize<object>((string)d.ExpectedJson), actual = d.ActualJson == null ? null : JsonSerializer.Deserialize<object>((string)d.ActualJson), d.Evidence, d.RunId, d.TransactionId };
    Response Reconcile()
    {
        switch (op)
        {
            case "ImportStatement":
                {
                    id = Guid.NewGuid();
                    resource = id;
                    var start = req.Time("from");
                    var end = req.Time("to");
                    var statement = S("statementId");
                    Valid(statement.Length <= 128);
                    Exec("insert Runs(Id,CreatedAt,StatementId,Currency,FromUtc,ToUtc,Status,CreatedBy) values(@id,@now,@statement,@currency,@start,@end,'Imported',@actor)", new
                    {
                        id,
                        now,
                        statement,
                        currency = S("currency"),
                        start,
                        end,
                        actor
                    });
                    int i = 0;
                    foreach (var item in req.Data["rows"].EnumerateArray())
                    {
                        Valid(item.ValueKind == JsonValueKind.Object && item.EnumerateObject().Count() == 5 && item.EnumerateObject().All(p => p.Value.ValueKind == JsonValueKind.String));
                        var row = req with
                        {
                            Data = item.EnumerateObject().ToDictionary(p => p.Name, p => p.Value)
                        };
                        string provider = row.S("providerRef"), type = row.S("type"), status = row.S("status");
                        var at = row.Time("occurredAt");
                        Valid(Regex.IsMatch(provider, @"\A[a-zA-Z0-9_-]{1,64}\z") && type is "Deposit" or "Withdrawal" && status is "Success" or "Failed" && at >= start && at < end);
                        long amount;
                        try
                        {
                            amount = LedgerFlow.Domain.Amount.Parse(row.S("amountMinor"));
                        }
                        catch (FormatException) { throw new Fault(422, "INVALID_AMOUNT"); }
                        Exec("insert StatementRows(CreatedAt,RunId,RowNo,ProviderRef,Type,AmountMinor,Status,OccurredAt)values(@now,@id,@n,@provider,@type,@amount,@status,@at)", new
                        {
                            now,
                            id,
                            n = ++i,
                            provider,
                            type,
                            amount,
                            status,
                            at
                        });
                    }
                    break;
                }
            case "ListRuns":
                return Result(Page(Rows(Runs + " order by r.CreatedAt desc,r.Id desc").Select(r => RunView(r))));
            case "MatchStatement":
                One(Runs + " where r.Id=@id", new
                {
                    id
                });
                Check(Exec("update Runs set Status='Matching',StartedAt=@now where Id=@id and Status in ('Imported','Failed')", new
                {
                    id,
                    now
                }) == 1);
                Emit("MatchRequested", id);
                break;
            case "ListDiscrepancies":
                One(Runs + " where r.Id=@id", new
                {
                    id
                });
                return Result(Page(Rows(Diffs + " where d.RunId=@id order by d.Id", new
                {
                    id
                }).Select(d => DiffView(d))));
            case "ResolveDifference":
                One(Diffs + " where d.Id=@id", new
                {
                    id
                });
                Check(Exec("update Discrepancies set Status='Resolved',Reason=@reason,Evidence=@evidence,ResolvedBy=@actor,ResolvedAt=@now where Id=@id and Status='Open'", new
                {
                    id,
                    actor,
                    now,
                    reason = S("reason"),
                    evidence = S("evidence")
                }) == 1);
                return Result(DiffView(One(Diffs + " where d.Id=@id", new
                {
                    id
                })));
        }
        return Result(RunView(One(Runs + " where r.Id=@id", new
        {
            id
        })), "/api/v1/reconciliation/runs/" + id);
    }
    void MatchRows()
    {
        var r = One("select * from Runs where Id=@id", new
        {
            id
        });
        if (r.Status != "Matching")
            return;
        var expected = Rows("""
 select t.Id,t.Type,coalesce(a.ProviderRef,concat('#',t.Id)) ProviderRef,convert(varchar(32),t.AmountMinor) AmountMinor,iif(t.Status='Posted','Success',t.Status) Status
 from Transactions t join PaymentAttempts a on t.Id=a.TransactionId where t.Currency=@Currency and
 coalesce(t.PostedAt,t.FinalAt,t.CreatedAt)>=@FromUtc and coalesce(t.PostedAt,t.FinalAt,t.CreatedAt)<@ToUtc
 """, new
        {
            r.Currency,
            r.FromUtc,
            r.ToUtc
        }).ToDictionary(x => (string)(x.Type + ":" + x.ProviderRef));
        var actual = Rows("select Type,ProviderRef,convert(varchar(32),AmountMinor) AmountMinor,Status from StatementRows where RunId=@id", new
        {
            id
        }).ToLookup(x => (string)(x.Type + ":" + x.ProviderRef));
        int matched = 0;
        foreach (var key in expected.Keys.Union(actual.Select(g => g.Key)))
        {
            expected.TryGetValue(key, out var a);
            var group = actual[key].ToArray();
            var b = group.FirstOrDefault();
            string kind = group.Length > 1 ? "DuplicateExternal" : a == null ? "OnlyExternal" : b == null ? "OnlyInternal" : a.AmountMinor != b.AmountMinor ? "AmountMismatch" : a.Status != b.Status ? "StatusMismatch" : "Matched";
            if (kind == "Matched")
            {
                matched++;
                continue;
            }
            var diff = Guid.NewGuid();
            Exec("insert Discrepancies(Id,CreatedAt,RunId,TransactionId,GroupKey,Kind,ExpectedJson,ActualJson,Status)values(@diff,@now,@id,@tx,@key,@kind,@expected,@actual,'Open')", new
            {
                diff,
                now,
                id,
                tx = a?.Id,
                key,
                kind,
                expected = Json(a),
                actual = Json(group)
            });
            Emit("DiscrepancyOpened", diff);
        }
        Exec("update Runs set Status='Completed',MatchedCount=@matched,CompletedAt=@now where Id=@id", new
        {
            id,
            now,
            matched
        });
    }
}
