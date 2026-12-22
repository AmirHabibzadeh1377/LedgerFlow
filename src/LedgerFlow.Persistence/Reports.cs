using LedgerFlow.Application;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    const string Lines = "select Id,CreatedAt,EntryId,AccountId,Side,convert(varchar(32),AmountMinor) AmountMinor from JournalLines";
    const string Entries = "select Id,CreatedAt,TransactionId,SettlementId,Currency,PostedAt from JournalEntries";
    const string Accounts = "select Id,CreatedAt,Code,Kind,Currency from Accounts";
    const string Logs = "select Id,CreatedAt,ActorId,Action,TargetId,Outcome,TraceId,CreatedAt [at] from AuditLogs";
    object Entry(dynamic e) => new { e.Id, e.CreatedAt, e.TransactionId, e.SettlementId, e.Currency, e.PostedAt, lines = Rows(Lines + " where EntryId=@Id order by [LineNo]", new { e.Id }) };
    string Alias(object value) => security.Cursor(value.ToString()!)[..24];
    static string Cell(string value) => "\"" + ("=+-@\t\r\n".Contains(value.FirstOrDefault()) ? "'" : "") + value.Replace("\"", "\"\"") + "\"";
    Response Read()
    {
        string currency = S("currency");
        var asOf = S("asOf") == "" ? now : req.Time("asOf");
        var args = new
        {
            currency,
            asOf,
            start = S("from") == "" ? now : req.Time("from"),
            end = S("to") == "" ? now : req.Time("to"),
            actor
        };
        switch (op)
        {
            case "ListAccounts":
                return Result(Page(Rows(Accounts + " order by Code")));
            case "GetAccount":
                return Result(One(Accounts + " where Id=@id", new
                {
                    id
                }));
            case "ListAccountLines":
                One(Accounts + " where Id=@id", new
                {
                    id
                });
                return Result(Page(Rows(Lines + " where AccountId=@id order by CreatedAt desc,Id desc", new
                {
                    id
                })));
            case "ListEntries":
                return Result(Page(Rows(Entries + " order by PostedAt desc,Id desc").Select(e => Entry(e))));
            case "GetEntry":
                return Result(Entry(One(Entries + " where Id=@id", new
                {
                    id
                })));
            case "TrialBalance":
                {
                    var sums = Rows("""
 select a.Id,a.Code,sum(iif(l.Side='Debit',convert(decimal(38,0),l.AmountMinor),0)) Dr,sum(iif(l.Side='Credit',convert(decimal(38,0),l.AmountMinor),0)) Cr
 from Accounts a left join JournalLines l on a.Id=l.AccountId and exists(select 1 from JournalEntries e where e.Id=l.EntryId and e.PostedAt<=@asOf)
 where a.Currency=@currency group by a.Id,a.Code order by a.Code
 """, args);
                    return Result(new
                    {
                        currency,
                        asOf,
                        accounts = sums.Select(x => new { x.Id, x.Code, debitMinor = x.Dr.ToString(), creditMinor = x.Cr.ToString() }),
                        totalDebitMinor = sums.Sum(x => (decimal)x.Dr).ToString(),
                        totalCreditMinor = sums.Sum(x => (decimal)x.Cr).ToString()
                    });
                }
            case "ListAudit":
                return Result(Page(Rows(Logs + " where CreatedAt>=@start and CreatedAt<@end order by CreatedAt desc,Id desc", args)));
            case "GetAudit":
                return Result(One(Logs + " where Id=@id", new
                {
                    id
                }));
            case "TraceAudit":
                return Result(Page(Rows(Logs + " where TraceId=@trace order by CreatedAt desc,Id desc", new
                {
                    trace = S("traceId")
                })));
            case "WalletReport":
                {
                    var wallets = Rows("""
 select w.Id,w.CreatedAt,w.UserId,w.Status,
 coalesce((select sum(iif(l.Side='Debit',-convert(decimal(38,0),l.AmountMinor),convert(decimal(38,0),l.AmountMinor))) from JournalLines l join JournalEntries e on e.Id=l.EntryId where l.AccountId=a.Id and e.PostedAt<=@asOf),0) Posted,
 coalesce((select sum(h.AmountMinor) from BalanceHolds h where h.WalletId=w.Id and h.CreatedAt<=@asOf and (h.EndedAt is null or h.EndedAt>@asOf)),0) Held
 from Wallets w join Accounts a on a.WalletId=w.Id where w.Currency=@currency and w.CreatedAt<=@asOf order by w.CreatedAt desc,w.Id desc
 """, args);
                    if (Unified)
                        return Result(Page(wallets.Select(w => new { id=w.Id, w.CreatedAt, walletId=w.Id, w.UserId, w.Status, currency, postedMinor=w.Posted.ToString(), heldMinor=w.Held.ToString(), availableMinor=(w.Posted-w.Held).ToString(),asOf })));
                    return Result(Page(wallets.Select(w => new { id = Alias(w.Id), w.CreatedAt, walletId = Alias(w.Id), currency, postedMinor = w.Posted.ToString(), heldMinor = w.Held.ToString(), availableMinor = (w.Posted - w.Held).ToString(), asOf })));
                }
            case "SettlementReport":
                return Result(Page(Rows(Batches + " where b.Currency=@currency and b.CreatedAt>=@start and b.CreatedAt<@end order by b.CreatedAt desc,b.Id desc", args).Select(b => new { id = Alias(b.Id), b.CreatedAt, b.Status, b.Currency, b.Cutoff, b.NetMinor, b.ItemCount, createdBy = Alias(b.CreatedBy), approvedBy = b.ApprovedBy == null ? null : Alias(b.ApprovedBy) })));
            case "DifferenceReport":
                {
                    var diffs = Rows(Diffs + " left join Runs r on r.Id=d.RunId left join Transactions t on t.Id=d.TransactionId where coalesce(r.Currency,t.Currency)=@currency and d.CreatedAt>=@start and d.CreatedAt<@end " + (family == "Finance" ? "and (r.CreatedBy=@actor or d.ResolvedBy=@actor or d.RunId is null) " : "") + "order by d.CreatedAt desc,d.Id desc", args);
                    return Result(Page(diffs.Select(d => Unified || family == "Finance" ? DiffView(d) : new { id = Alias(d.Id), d.CreatedAt, d.Kind, d.Status })));
                }
        }
        if (op == "Summary") return Overview(args);
        var rows = Rows(TxSql + " where t.Currency=@currency and coalesce(t.PostedAt,t.CreatedAt)>=@start and coalesce(t.PostedAt,t.CreatedAt)<@end order by t.CreatedAt desc,t.Id desc", args);

        if (op == "ExportTransactions")
        {
            Check(rows.Count <= 10000, 422, "NARROW_RANGE");
            return new Response(200, "id,type,status,currency,amountMinor,reference,createdAt,postedAt\r\n" + string.Join("\r\n", rows.Select(x => string.Join(",", new string[] { Alias(x.Id), x.Type, x.Status, currency, x.AmountMinor.ToString(), x.Reference, x.CreatedAt.ToString("O") + "Z", x.PostedAt == null ? "" : x.PostedAt.ToString("O") + "Z" }.Select(Cell)))));
        }
        return Result(Page(rows.Select(t => new { id = Alias(t.Id), t.CreatedAt, t.UpdatedAt, t.PostedAt, t.Type, t.Status, currency, amountMinor = t.AmountMinor.ToString(), t.Reference, sourceWalletId = t.SourceWalletId == null ? null : Alias(t.SourceWalletId), destinationWalletId = t.DestinationWalletId == null ? null : Alias(t.DestinationWalletId) })));
    }
}
