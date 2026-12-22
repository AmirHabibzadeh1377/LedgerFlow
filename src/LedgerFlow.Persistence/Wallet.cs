using LedgerFlow.Domain;
using LedgerFlow.Application;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    long Money(string field = "amountMinor")
    {
        try
        {
            return Amount.Parse(S(field));
        }
        catch (FormatException) { throw new Fault(422, "INVALID_AMOUNT"); }
    }
    Response Financial()
    {
        if (!req.Unique)
            return Route();
        var key = Request.Parse(req.Key);
        var hash = Convert.FromHexString(Digest());
        var cached = Rows("select * from IdempotencyKeys where ActorId=@actor and Operation=@op and RequestKey=@key", new
        {
            actor,
            op,
            key
        }).SingleOrDefault();
        if (cached != null)
        {
            Check(hash.SequenceEqual((byte[])cached.Fingerprint), 409, "IDEMPOTENCY_CONFLICT");
            ReplayOwnership((Guid?)cached.ResourceId);
            return new Response(cached.ResponseStatus, cached.ResponseJson, cached.Location, cached.Tag, null, true);
        }
        var response = Route();
        Exec("insert IdempotencyKeys(CreatedAt,ActorId,Operation,RequestKey,Fingerprint,ResponseStatus,ResponseJson,Location,ResourceId,Tag)values(@now,@actor,@op,@key,@hash,@Status,@Json,@Location,@resource,@Tag)", new
        {
            now,
            actor,
            op,
            key,
            hash,
            response.Status,
            response.Json,
            response.Location,
            resource,
            response.Tag
        });
        return response;
    }
    Response Route() => req.Op.Controller switch
    {
        "Deposits" or "Withdrawals" or "Transactions" or "Transfers" => Payments(),
        "Wallets" or "Balances" => Wallet(),
        "Settlements" => Settlement(),
        "Reconciliation" => Reconcile(),
        _ => Read()
    };
    const string WalletSql = "select w.*,b.PostedMinor,b.HeldMinor,l.DailyMinor,l.PerTransferMinor,l.RowVersion LimitsVersion,l.Id LimitsId,l.CreatedAt LimitsCreated from Wallets w join WalletBalances b on b.WalletId=w.Id join WalletLimits l on l.WalletId=w.Id where w.Id=@wallet";
    dynamic Load(Guid wallet, bool owned = false, bool active = false, string? currency = null)
    {
        var w = One(WalletSql, new
        {
            wallet
        });
        Found(!owned || w.UserId == actor);
        Check(!active || w.Status == "Active");
        Check(currency == null || w.Currency == currency, 422, "CURRENCY_MISMATCH");
        return w;
    }
    object WalletView(dynamic w)
    {
        tag = Tag((byte[])w.RowVersion);
        return new
        {
            w.Id,
            w.CreatedAt,
            w.Currency,
            w.Status,
            version = Convert.ToBase64String((byte[])w.RowVersion)
        };
    }
    object HoldView(dynamic h, string currency) => new { h.Id, h.CreatedAt, h.WalletId, h.Kind, amountMinor = h.AmountMinor.ToString(), currency, h.Status, h.ExpiresAt };
    void Reserve(Guid wallet, long amount, Guid? withdrawal, DateTime? expiry, string reason)
    {
        Check(Exec("update WalletBalances set HeldMinor=HeldMinor+@amount,UpdatedAt=@now where WalletId=@wallet and PostedMinor-HeldMinor>=@amount", new
        {
            wallet,
            amount,
            now
        }) == 1, 409, "INSUFFICIENT_FUNDS");
        var hold = Guid.NewGuid();
        Exec("insert BalanceHolds(Id,CreatedAt,WalletId,WithdrawalTransactionId,AmountMinor,Kind,Status,Reason,ExpiresAt)values(@hold,@now,@wallet,@withdrawal,@amount,@kind,'Active',@reason,@expiry)", new
        {
            hold,
            now,
            wallet,
            withdrawal,
            amount,
            kind = withdrawal == null ? "Manual" : "Withdrawal",
            reason,
            expiry
        });
        if (withdrawal == null)
            resource = hold;
    }
    void Release(Guid hold, string status)
    {
        Emit("HoldReleased", hold);
        var h = One("select * from BalanceHolds where Id=@hold", new
        {
            hold
        });
        Check(Exec("update BalanceHolds set Status=@status,EndedAt=@now,UpdatedAt=@now where Id=@hold and Status='Active'", new
        {
            hold,
            status,
            now
        }) == 1);
        Check(Exec("update WalletBalances set HeldMinor=HeldMinor-@AmountMinor,UpdatedAt=@now where WalletId=@WalletId", new
        {
            h.AmountMinor,
            h.WalletId,
            now
        }) == 1);
    }
    Response Wallet()
    {
        var currency = S("currency");
        switch (op)
        {
            case "ListCurrencies":
                if (req.CachedCurrencies != null)
                    return new(200, req.CachedCurrencies);
                return Result(Page(Rows("select Id,CreatedAt,Code,Scale from Currencies where Enabled=1 order by Code")));
            case "ListWallets":
                return Result(Page(Rows("select * from Wallets where UserId=@actor order by CreatedAt desc,Id desc", new
                {
                    actor
                }).Select(x => WalletView(x))));
            case "CreateWallet":
                {
                    resource = Guid.NewGuid();
                    var per = currency == "IRR" ? 100000000L : 100000L;
                    Exec("""
 insert Wallets(Id,CreatedAt,UserId,Currency,Status) values(@resource,@now,@actor,@currency,'Active');
 insert WalletBalances(WalletId,CreatedAt)values(@resource,@now);
 insert WalletLimits(WalletId,CreatedAt,PerTransferMinor,DailyMinor)values(@resource,@now,@per,@per*5);
 insert Accounts(Code,Kind,Currency,WalletId,CreatedAt) values(concat('Wallet-',@resource),'Liability',@currency,@resource,@now);
 """, new
                    {
                        resource,
                        actor,
                        currency,
                        now,
                        per
                    });
                    return Result(WalletView(Load(resource.Value)));
                }
        }
        var w = Load(id, req.Op.Scope == "owner");
        switch (op)
        {
            case "GetBalance":
                return Result(new
                {
                    walletId = id,
                    w.Currency,
                    postedMinor = w.PostedMinor.ToString(),
                    heldMinor = w.HeldMinor.ToString(),
                    availableMinor = (w.PostedMinor - w.HeldMinor).ToString(),
                    asOf = now
                });
            case "SetLimits":
                {
                    Version((byte[])w.LimitsVersion);
                    var per = Money("perTransferMinor");
                    var daily = Money("dailyMinor");
                    Valid(per <= daily);
                    Exec("update WalletLimits set DailyMinor=@daily,PerTransferMinor=@per,UpdatedAt=@now where WalletId=@id", new
                    {
                        id,
                        per,
                        daily,
                        now
                    });
                    w = Load(id);
                    goto case "GetLimits";
                }
            case "GetLimits":
                tag = Tag((byte[])w.LimitsVersion);
                return Result(new
                {
                    id = w.LimitsId,
                    createdAt = w.LimitsCreated,
                    dailyMinor = w.DailyMinor.ToString(),
                    perTransferMinor = w.PerTransferMinor.ToString(),
                    version = Convert.ToBase64String((byte[])w.LimitsVersion)
                });
            case "FreezeWallet":
            case "UnfreezeWallet":
            case "CloseWallet":
                {
                    Check(w.Status == (op == "UnfreezeWallet" ? "Frozen" : "Active"));
                    if (op == "CloseWallet")
                        Check(w.PostedMinor == 0 && w.HeldMinor == 0 && Scalar<int>("select count(*) from Transactions t where (SourceWalletId=@id or DestinationWalletId=@id) and (Status in ('Pending','Processing','Unknown') or (Type='Transfer' and PostedAt>=dateadd(day,-30,@now) and AmountMinor>coalesce((select sum(AmountMinor) from Transactions where ParentId=t.Id and Status='Posted'),0)))", new
                        {
                            id,
                            now
                        }) == 0);
                    string status = op == "CloseWallet" ? "Closed" : op == "FreezeWallet" ? "Frozen" : "Active";
                    Exec("update Wallets set Status=@status,UpdatedAt=@now,ClosedAt=iif(@status='Closed',@now,null) where Id=@id", new
                    {
                        id,
                        status,
                        now
                    });
                    w = Load(id);
                    goto case "GetWallet";
                }
            case "GetWallet":
                var view = WalletView(w);
                if (req.Op.Scope == "risk")
                    return Result(new
                    {
                        w.Id,
                        w.CreatedAt,
                        w.Status,
                        w.Currency,
                        limitsVersion = Tag((byte[])w.LimitsVersion)
                    });
                return Result(view);
            case "ListHolds":
                return Result(Page(Rows("select * from BalanceHolds where WalletId=@id order by CreatedAt desc,Id desc", new
                {
                    id
                }).Select(h => HoldView(h, w.Currency))));
            case "PlaceHold":
                {
                    Load(id, false, true, currency);
                    var expiry = req.Time("expiresAt");
                    Valid(expiry > now && expiry <= now.AddDays(30));
                    Reserve(id, Money(), null, expiry, S("reason"));
                    break;
                }
            case "ReleaseHold":
                {
                    resource = G("holdId");
                    Found(Scalar<int>("select count(*) from BalanceHolds where WalletId=@id and Id=@resource and Kind='Manual'", new
                    {
                        id,
                        resource
                    }) == 1);
                    Release(resource.Value, "Released");
                    break;
                }
            default:
                throw new Fault(404, "NOT_FOUND");
        }
        return Result(HoldView(One("select * from BalanceHolds where Id=@resource", new
        {
            resource
        }), w.Currency), "/api/v1/wallets/" + id + "/holds");
    }
}
