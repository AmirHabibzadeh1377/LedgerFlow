using LedgerFlow.Contracts;
using LedgerFlow.Application;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    public record Delivery(Guid EventId, string Payload, Guid LeaseToken);
    public Delivery? Lease()
    {
        now = clock.GetUtcNow().UtcDateTime;
        using var lease = db.Database.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
        var row = Rows("""
 ;with nextMessage as(select top(1) * from OutboxMessages with(updlock,readpast,readcommittedlock)
 where PublishedAt is null and DeadAt is null and NextAttemptAt<=@now and (LeaseUntil is null or LeaseUntil<=@now) order by CreatedAt,Id)
 update nextMessage set LeaseToken=newid(),LeaseUntil=dateadd(second,30,@now) output inserted.EventId,inserted.Payload,inserted.LeaseToken
 """, new
        {
            now
        }).FirstOrDefault();
        lease.Commit();
        return row == null ? null : new Delivery(row.EventId, row.Payload, row.LeaseToken);
    }
    public void Published(Delivery d) => Exec("update OutboxMessages set PublishedAt=@now where EventId=@EventId and LeaseToken=@LeaseToken", new { d.EventId, d.LeaseToken, now = clock.GetUtcNow().UtcDateTime });
    public bool Retry(Guid eventId)
    {
        using var tx = db.Database.BeginTransaction();
        Lock("LedgerFlow:serial");
        var n = Scalar<int>("update OutboxMessages set PublishedAt=null,LeaseUntil=null,Attempts=Attempts+1,NextAttemptAt=dateadd(second,case Attempts when 0 then 5 when 1 then 30 when 2 then 120 when 3 then 600 else 1800 end,@now),DeadAt=iif(Attempts>=5,@now,null) output inserted.Attempts where EventId=@eventId", new
        {
            eventId,
            now = clock.GetUtcNow().UtcDateTime
        });
        if (n > 5)
        {
            Exec("""
 update b set Status='Failed',FailureCode='RETRY_LIMIT',UpdatedAt=@now from Batches b join OutboxMessages m on m.AggregateId=b.Id
 where m.EventId=@eventId and m.Type='SettlementRequested' and b.Status='Processing' and not exists(select 1 from JournalEntries e where e.SettlementId=b.Id);
 update r set Status='Failed',UpdatedAt=@now from Runs r join OutboxMessages m on m.AggregateId=r.Id
 where m.EventId=@eventId and m.Type='MatchRequested' and r.Status='Matching'
 """, new
            {
                eventId,
                now = clock.GetUtcNow().UtcDateTime
            });
        }
        tx.Commit();
        return n is > 0 and <= 5;
    }
    void SystemRequest(string trace)
    {
        req = new(Operation.All["GetMe"], new(), trace, Guid.Empty, Guid.Empty, 0, null, null, null, false);
        actor = Guid.Empty;
        now = clock.GetUtcNow().UtcDateTime;
    }
    public async Task Consume(string payload)
    {
        var m = JsonSerializer.Deserialize<Message>(payload, Options) ?? throw new InvalidDataException();
        using var unit = await db.Database.BeginTransactionAsync();
        Lock("LedgerFlow:serial");
        SystemRequest(m.CorrelationId);
        id = m.AggregateId;
        op = m.Type;
        if (m.Version != 1 || Scalar<string>("select Payload from OutboxMessages where EventId=@EventId", new
        {
            m.EventId
        }) != payload)
            throw new InvalidDataException();
        if (Scalar<int>("select count(*) from InboxMessages where Consumer='Worker' and EventId=@EventId", new
        {
            m.EventId
        }) > 0)
            return;
        Exec("insert InboxMessages(CreatedAt,Consumer,EventId,ProcessedAt)values(@now,'Worker',@EventId,@now)", new
        {
            now,
            m.EventId
        });
        switch (op)
        {
            case "SettlementRequested":
                if (Scalar<Guid>("select top 1 EventId from OutboxMessages where AggregateId=@id and Type='SettlementRequested' and DeadAt is null and EventId=@EventId", new
                {
                    id,
                    m.EventId
                }) == m.EventId)
                    CompleteBatch();
                break;
            case "MatchRequested":
                MatchRows();
                break;
            case "PaymentRequested":
                if (Payment(id).Status == "Pending")
                {
                    Exec("update PaymentAttempts set ProviderRef=@provider,DispatchedAt=@now,NextCheckAt=dateadd(minute,5,@now) where TransactionId=@id", new
                    {
                        provider = "sim_" + id.ToString("N"),
                        id,
                        now
                    });
                    State(id, "Processing", "Dispatched");
                }
                break;
            case "ProviderResultReceived":
                ApplyEvent(m.EventId);
                break;
            case "TransactionPosted":
            case "PaymentFailed":
                Exec("""
 insert Notification.Notifications(CreatedAt,EventId,RecipientId,Kind,Status,RenderedText)
 select distinct @now,@EventId,w.UserId,@op,'Delivered',concat(t.Type,' ',t.AmountMinor,' ',t.Currency,' ',t.Status)
 from Transactions t join Wallets w on w.Id in (t.SourceWalletId,t.DestinationWalletId) where t.Id=@id;
 insert Notification.NotificationAttempts(CreatedAt,NotificationId,AttemptNo,Outcome)select @now,Id,1,'Delivered' from Notification.Notifications where EventId=@EventId
 """, new
                {
                    now,
                    m.EventId,
                    op,
                    id
                });
                break;
            case "HoldReleased":
            case "DiscrepancyOpened":
            case "SettlementCompleted":
                break;
            default:
                throw new InvalidDataException();
        }
        Audit("Success");
        await unit.CommitAsync();
    }
    void ApplyEvent(Guid eventId)
    {
        var t = Payment(id);
        var e = One("select * from ProviderEvents where EventId=@eventId", new
        {
            eventId
        });
        string status = "Applied";
        if (t.ProviderRef != e.ProviderRef || t.Status == "Posted" && e.Outcome != "Success" || t.Status == "Failed" && e.Outcome != "Failed")
        {
            status = "Disputed";
            var diff = Guid.NewGuid();
            Exec("insert Discrepancies(Id,CreatedAt,ProviderEventId,TransactionId,GroupKey,Kind,ExpectedJson,ActualJson,Status)values(@diff,@now,@event,@id,@key,'ProviderConflict',@expected,@actual,'Open')", new
            {
                diff,
                now,
                @event = e.Id,
                id,
                key = e.ProviderRef,
                expected = Json(new
                {
                    t.ProviderRef,
                    t.Status
                }),
                actual = Json(new
                {
                    e.ProviderRef,
                    e.Outcome
                })
            });
            Emit("DiscrepancyOpened", diff);
        }
        else if (t.Status is "Processing" or "Unknown")
        {
            if (e.Outcome == "Success")
                Post(id);
            else if (e.Outcome == "Timeout")
                State(id, "Unknown", "Timeout");
            else
            {
                if (t.Type == "Withdrawal")
                    Release(Scalar<Guid>("select Id from BalanceHolds where WithdrawalTransactionId=@id", new
                    {
                        id
                    }), "Released");
                State(id, "Failed", "PaymentFailed");
            }
        }
        Exec("update ProviderEvents set ProcessingStatus=@status,UpdatedAt=@now where EventId=@eventId", new
        {
            status,
            now,
            eventId
        });
    }
    public async Task Maintain()
    {
        using var unit = await db.Database.BeginTransactionAsync();
        Lock("LedgerFlow:serial");
        SystemRequest(Guid.NewGuid().ToString());
        foreach (var h in Rows("select Id from BalanceHolds where Kind='Manual' and Status='Active' and ExpiresAt<=@now", new
        {
            now
        }))
            Release((Guid)h.Id, "Expired");
        foreach (var t in Rows("select t.Id,t.Status from Transactions t join PaymentAttempts a on t.Id=a.TransactionId where t.Status in ('Processing','Unknown') and a.NextCheckAt<=@now", new
        {
            now
        }))
        {
            if (t.Status == "Processing")
                State((Guid)t.Id, "Unknown", "Timeout");
            Exec("update PaymentAttempts set LastCheckedAt=@now,NextCheckAt=dateadd(minute,5,@now) where TransactionId=@Id", new
            {
                now,
                t.Id
            });
        }
        await unit.CommitAsync();
    }
}
