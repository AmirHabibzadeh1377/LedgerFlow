using LedgerFlow.Application;
using static LedgerFlow.Application.Fault;
namespace LedgerFlow.Persistence;
public partial class Dispatcher
{
    // Independent transfers and reservations share the gate. Multi-aggregate
    // maintenance, access changes and statement snapshots take it exclusively.
    void LockRequest()
    {
        if(req.Unique)Lock($"request:{actor}:{op}:{Request.Parse(req.Key)}");
        if(op is not ("CreateTransfer" or "CreateDeposit" or "CreateWithdrawal" or "PlaceHold" or "ReleaseHold" or "SetLimits" or "RefundTransfer" or "ReverseTransfer" or "CancelWithdrawal"))
        {
            Lock("LedgerFlow:serial");
            return;
        }
        Check(Scalar<int>("declare @r int;exec @r=sys.sp_getapplock @Resource='LedgerFlow:serial',@LockMode='Shared',@LockOwner='Transaction',@LockTimeout=10000;select @r")>=0,503,"RETRY_LATER");
        if(S("reference")!="")Lock($"reference:{actor}:{op}:{S("reference")}");
        var wallets=new HashSet<Guid>();
        foreach(var field in new[]{"walletId","sourceWalletId","destinationWalletId"})
            if(req.Data.ContainsKey(field))wallets.Add(G(field));
        if(op is "RefundTransfer" or "ReverseTransfer" or "CancelWithdrawal")
        {
            Lock($"transaction:{id}");
            foreach(var r in Rows("select SourceWalletId,DestinationWalletId from Transactions where Id=@id",new{id}))
            {
                if(r.SourceWalletId!=null)wallets.Add((Guid)r.SourceWalletId);
                if(r.DestinationWalletId!=null)wallets.Add((Guid)r.DestinationWalletId);
            }
        }
        else if(id!=Guid.Empty)wallets.Add(id);
        var users=new HashSet<Guid>{actor};
        var accounts=new HashSet<Guid>();
        if(wallets.Count!=0)
            foreach(var r in Rows("select w.UserId,a.Id from Wallets w join Accounts a on a.WalletId=w.Id where w.Id in @wallets",new{wallets=wallets.ToArray()}))
            {
                users.Add((Guid)r.UserId);
                accounts.Add((Guid)r.Id);
            }
        foreach(var user in users.Order())Lock($"user:{user}");
        foreach(var wallet in wallets.Order())Lock($"wallet:{wallet}");
        foreach(var account in accounts.Order())Lock($"account:{account}");
    }
    void ReplayOwnership(Guid? resourceId)
    {
        switch(op)
        {
            case "CreateWallet": Load(resourceId!.Value,true);break;
            case "CloseWallet": Load(id,true);break;
            case "CreateTransfer": Load(G("sourceWalletId"),true);break;
            case "CreateWithdrawal":case "CreateDeposit":Load(G("walletId"),true);break;
            case "RefundTransfer": Found(Payment(id).Recipient==actor);break;
            case "CancelWithdrawal": Found(Payment(id).Sender==actor);break;
            case "ReverseTransfer":
                var transfer=Payment(id);
                Allowed(transfer.Sender!=actor&&transfer.Recipient!=actor);
                break;
        }
    }
}
