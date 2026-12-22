using LedgerFlow.Application;
using LedgerFlow.Contracts;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    const string TxSql = """
 select t.*,a.ProviderRef,e.Id EntryId,s.UserId Sender,d.UserId Recipient,
 iif(exists(select 1 from Transactions v where v.ParentId=t.Id and v.Type='Reversal' and v.Status='Posted'),1,0) Reversed,
 coalesce((select sum(c.AmountMinor) from Transactions c where c.ParentId=t.Id and c.Status='Posted'),0) Returned
 from Transactions t left join PaymentAttempts a on t.Id=a.TransactionId left join JournalEntries e on t.Id=e.TransactionId
 left join Wallets s on s.Id=t.SourceWalletId left join Wallets d on d.Id=t.DestinationWalletId
 """;
    dynamic Payment(Guid tx) => One(TxSql + " where t.Id=@tx", new { tx });
    object TxView(dynamic t, bool provider = false) => new { t.Id, t.CreatedAt, t.Type, t.Status, displayStatus=t.Type!="Transfer"||t.Returned==0?t.Status:t.Reversed==1?"Reversed":t.Returned==t.AmountMinor?"Refunded":"PartiallyRefunded", t.Currency, amountMinor = t.AmountMinor.ToString(), t.Reference, t.SourceWalletId, t.DestinationWalletId, t.ParentId, t.EntryId, t.UpdatedAt, t.PostedAt, providerRef = provider ? t.ProviderRef : null, remainingMinor = t.Type == "Transfer" ? (t.AmountMinor - t.Returned).ToString() : null };
    void Emit(string type, Guid aggregate, Guid? eventId = null)
    {
        var m = new Message(eventId ?? Guid.NewGuid(), type, 1, aggregate, now, req.Trace, new
        {
        });
        Exec("insert OutboxMessages(CreatedAt,EventId,AggregateId,Type,Payload,CorrelationId,NextAttemptAt)values(@now,@EventId,@aggregate,@type,@payload,@CorrelationId,@now)", new
        {
            now,
            m.EventId,
            aggregate,
            type,
            payload = Json(m),
            m.CorrelationId
        });
    }
    void State(Guid tx, string status, string type)
    {
        var old = Scalar<string?>("select Status from Transactions where Id=@tx", new
        {
            tx
        });
        Exec("""
 update Transactions set Status=@status,UpdatedAt=@now,PostedAt=iif(@status='Posted',@now,null),FinalAt=iif(@status in ('Posted','Failed','Cancelled'),@now,null) where Id=@tx;
 insert TransactionEvents(CreatedAt,TransactionId,OldStatus,NewStatus,EventType,ActorId,CorrelationId,Sequence)
 select @now,@tx,iif(count(*)=0,null,@old),@status,@type,@who,@trace,count(*)+1 from TransactionEvents where TransactionId=@tx
 """, new
        {
            tx,
            now,
            status,
            type,
            old,
            who = actor == Guid.Empty ? (Guid?)null : actor,
            trace = req.Trace
        });
        if (type is "PaymentRequested" or "TransactionPosted" or "PaymentFailed")
            Emit(type, tx);
    }
    void Post(Guid tx)
    {
        Exec("exec Accounting.PostEntry @tx=@tx,@now=@now,@trace=@trace", new
        {
            tx,
            now,
            trace = req.Trace
        });
        State(tx, "Posted", "TransactionPosted");
    }
    void Capacity(Guid wallet, long amount, bool debit, bool correction = false)
    {
        var w = Load(wallet, debit && !correction, true, S("currency") == "" ? null : S("currency"));
        if (debit)
        {
            Check(w.PostedMinor - w.HeldMinor >= amount, 409, "INSUFFICIENT_FUNDS");
            if (correction)
                return;
            var used = Scalar<decimal>("select coalesce(sum(convert(decimal(38,0),AmountMinor)),0) from Transactions where SourceWalletId=@wallet and Type in ('Transfer','Withdrawal','Refund') and Status not in ('Failed','Cancelled') and CreatedAt>=@day and CreatedAt<dateadd(day,1,@day)", new
            {
                wallet,
                day = now.Date
            });
            Check(amount <= w.PerTransferMinor && used + amount <= w.DailyMinor, 409, "LIMIT_EXCEEDED");
        }
        else
        {
            var pending = Scalar<decimal>("select coalesce(sum(convert(decimal(38,0),AmountMinor)),0) from Transactions where DestinationWalletId=@wallet and Type='Deposit' and Status in ('Pending','Processing','Unknown')", new
            {
                wallet
            });
            Check(w.PostedMinor + pending + amount <= 1000000000000000L, 409, "LIMIT_EXCEEDED");
        }
    }
    Response Create(string kind, Guid? src, Guid? dst, long amount, string currency, Guid? parent = null)
    {
        var reference = S("reference");
        var tx = Guid.NewGuid();
        resource = tx;
        if (src != null && dst != null)
            Check(src != dst);
        if (kind == "Deposit")
            Load(dst!.Value, true, true, currency);
        if (src != null)
            Load(src.Value, kind != "Reversal", true, currency);
        if (op != "QuoteTransfer")
            Check(Scalar<int>("select count(*) from Transactions where ActorId=@actor and Type=@kind and Reference=@reference", new
            {
                actor,
                kind,
                reference
            }) == 0, 409, "REFERENCE_EXISTS");
        bool eligible = true;
        try
        {
            if (src != null)
                Capacity(src.Value, amount, true, kind == "Reversal");
            if (dst != null)
                Capacity(dst.Value, amount, false);
        }
        catch (Fault f) when (op == "QuoteTransfer" && f.Status == 409) { eligible = false; }
        if (op == "QuoteTransfer")
            return Result(new
            {
                amountMinor = amount.ToString(),
                feeMinor = "0",
                totalMinor = amount.ToString(),
                currency,
                eligible
            });
        Exec("insert Transactions(Id,CreatedAt,UpdatedAt,Type,Status,ActorId,SourceWalletId,DestinationWalletId,AmountMinor,Currency,Reference,ParentId,Reason)values(@tx,@now,@now,@kind,'Pending',@actor,@src,@dst,@amount,@currency,@reference,@parent,@reason)", new
        {
            tx,
            now,
            kind,
            actor,
            src,
            dst,
            amount,
            currency,
            reference,
            parent,
            reason = S("reason")
        });
        if (kind is "Deposit" or "Withdrawal")
        {
            Guid? beneficiary = null;
            if (kind == "Withdrawal")
            {
                beneficiary = G("beneficiaryId");
                Found(Scalar<int>("select count(*) from DemoBeneficiaries where Id=@beneficiary and UserId=@actor and Currency=@currency and Enabled=1", new
                {
                    actor,
                    beneficiary,
                    currency
                }) == 1);
                Reserve(src!.Value, amount, tx, null, "Withdrawal");
            }
            Exec("insert PaymentAttempts(CreatedAt,TransactionId,BeneficiaryId)values(@now,@tx,@beneficiary)", new
            {
                now,
                tx,
                beneficiary
            });
            State(tx, "Pending", "PaymentRequested");
        }
        else
            Post(tx);
        return Result(TxView(Payment(tx)), "/api/v1/" + (kind is "Refund" or "Reversal" ? "transactions" : kind.ToLowerInvariant() + "s") + "/" + tx);
    }
    Response Payments()
    {
        var currency = S("currency");
        switch (op)
        {
            case "CreateWithdrawal":
                return Create("Withdrawal", G("walletId"), null, Money(), currency);
            case "CreateDeposit":
                return Create("Deposit", null, G("walletId"), Money(), currency);
            case "CreateTransfer":
            case "QuoteTransfer":
                return Create("Transfer", G("sourceWalletId"), G("destinationWalletId"), Money(), currency);
        }
        var kind = req.Op.Controller == "Transactions" ? null : req.Op.Controller.TrimEnd('s');
        if (op.StartsWith("List") && op != "ListRefunds")
        {
            if (family == "Simulator")
                return Result(Page(Rows("select t.Id,t.Type,t.Currency,convert(varchar(20),t.AmountMinor) amountMinor,t.Status,a.ProviderRef from Transactions t join PaymentAttempts a on t.Id=a.TransactionId where t.Type=@kind and t.Status in ('Processing','Unknown') order by t.CreatedAt desc,t.Id desc", new
                {
                    kind
                })));
            var args = new
            {
                allRecords = Unified,
                actor,
                kind = kind ?? S("type"),
                currency,
                status = S("status"),
                reference = S("reference"),
                wallet = S("walletId") == "" ? (Guid?)null : G("walletId"),
                fromUtc = S("from") == "" ? (DateTime?)null : req.Time("from"),
                toUtc = S("to") == "" ? (DateTime?)null : req.Time("to")
            };
            return Result(Page(Rows(TxSql + """
 
 where (@allRecords=1 or s.UserId=@actor or d.UserId=@actor) and (@kind='' or t.Type=@kind) and (@currency='' or t.Currency=@currency)
 and (@status='' or t.Status=@status) and (@reference='' or t.Reference=@reference)
 and (@wallet is null or t.SourceWalletId=@wallet or t.DestinationWalletId=@wallet)
 and (@fromUtc is null or t.CreatedAt>=@fromUtc and t.CreatedAt<@toUtc) order by t.CreatedAt desc,t.Id desc
 """, args).Select(x => TxView(x, Unified && (x.Status == "Processing" || x.Status == "Unknown")))));
        }
        var t = Payment(id);
        Found(kind == null || t.Type == kind);
        if (op.StartsWith("Simulate"))
        {
            var outcome = S("outcome");
            var provider = S("providerRef");
            Valid(outcome is "Success" or "Failed" or "Timeout");
            var existing = Rows("select EventId,ProcessingStatus Status from ProviderEvents where TransactionId=@id and ProviderRef=@provider and Outcome=@outcome", new
            {
                id,
                provider,
                outcome
            }).SingleOrDefault();
            var path = "/api/v1/" + req.Op.Controller.ToLowerInvariant() + "/" + id;
            if (existing != null)
                return Result(existing, path);
            Check(t.Status is "Processing" or "Unknown" or "Posted" or "Failed");
            var eventId = Guid.NewGuid();
            Exec("insert ProviderEvents(CreatedAt,TransactionId,ProviderRef,Outcome,OccurredAt,ProcessingStatus,EventId)values(@now,@id,@provider,@outcome,@now,'Received',@eventId)", new
            {
                now,
                id,
                provider,
                outcome,
                eventId
            });
            Emit("ProviderResultReceived", id, eventId);
            return Result(new
            {
                eventId,
                status = "Received"
            }, path);
        }
        if (op == "CancelWithdrawal")
        {
            Found(t.Sender == actor);
            Check(t.Status == "Pending");
            Release(Scalar<Guid>("select Id from BalanceHolds where WithdrawalTransactionId=@id", new
            {
                id
            }), "Released");
            State(id, "Cancelled", "Cancelled");
            return Result(TxView(Payment(id)));
        }
        if (op is "RefundTransfer" or "ReverseTransfer")
        {
            bool reversal = op == "ReverseTransfer";
            if (reversal)
                Allowed(t.Recipient != actor && t.Sender != actor);
            else
                Found(t.Recipient == actor);
            Check(t.Type == "Transfer" && t.Status == "Posted" && now <= ((DateTime)t.PostedAt).AddDays(30));
            Check(reversal || currency == t.Currency, 422, "CURRENCY_MISMATCH");
            long amount = reversal ? (long)t.AmountMinor : Money();
            Check(amount <= t.AmountMinor - t.Returned);
            return Create(reversal ? "Reversal" : "Refund", (Guid)t.DestinationWalletId, (Guid)t.SourceWalletId, amount, (string)t.Currency, id);
        }
        Found(Unified || t.Sender == actor || t.Recipient == actor);
        if (op == "GetTimeline")
            return Result(Page(Rows("select Id,CreatedAt,EventType Type,CreatedAt [at],NewStatus Status from TransactionEvents where TransactionId=@id order by Sequence desc", new
            {
                id
            })));
        if (op == "ListRefunds")
            return Result(Page(Rows(TxSql + " where t.ParentId=@id and t.Type='Refund' order by t.CreatedAt desc,t.Id desc", new
            {
                id
            }).Select(x => TxView(x))));
        return Result(TxView(t, kind is "Deposit" or "Withdrawal"));
    }
}
