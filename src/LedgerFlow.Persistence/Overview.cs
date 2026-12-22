using LedgerFlow.Application;

namespace LedgerFlow.Persistence;

public partial class Dispatcher
{
    Response Overview(object args)
    {
        var groups = Rows("""
            select convert(char(10),dateadd(minute,210,coalesce(PostedAt,CreatedAt)),23) LocalDay,
              Type, Status, count_big(*) N, sum(convert(decimal(38,0),AmountMinor)) Volume
            from Transactions
            where Currency=@currency and coalesce(PostedAt,CreatedAt)>=@start and coalesce(PostedAt,CreatedAt)<@end
            group by convert(char(10),dateadd(minute,210,coalesce(PostedAt,CreatedAt)),23),Type,Status
            order by LocalDay
            """, args);
        var balances = Rows("""
            select a.Kind,sum(case when l.Side='Debit' then convert(decimal(38,0),l.AmountMinor)
                else -convert(decimal(38,0),l.AmountMinor) end) Net
            from JournalEntries e join JournalLines l on e.Id=l.EntryId join Accounts a on a.Id=l.AccountId
            where e.Currency=@currency and e.PostedAt<@end group by a.Kind
            """,args);
        var velocityAlerts = Scalar<long>("""
            with ordered as (
              select CreatedAt,lag(CreatedAt,4) over(partition by ActorId order by CreatedAt,Id) PriorAt
              from Transactions where Currency=@currency and ActorId is not null and Type in ('Withdrawal','Transfer')
                and CreatedAt>=dateadd(minute,-5,@start) and CreatedAt<@end
            )
            select count_big(*) from ordered where CreatedAt>=@start and PriorAt>=dateadd(minute,-5,CreatedAt)
            """, args);
        var posted = groups.Where(x=>x.Status=="Posted").ToList();
        static decimal Volume(IEnumerable<dynamic> entries,string type) =>
            entries.Where(x=>x.Type==type).Sum(x=>(decimal)x.Volume);
        return Result(new {
            currency=S("currency"), timeBasis="Posted: postedAt, other: createdAt",
            byType=groups.GroupBy(x=>(string)x.Type).ToDictionary(g=>g.Key,g=>g.Sum(x=>(long)x.N)),
            byStatus=groups.GroupBy(x=>(string)x.Status).ToDictionary(g=>g.Key,g=>g.Sum(x=>(long)x.N)),
            postedVolumeMinor=posted.Sum(x=>(decimal)x.Volume).ToString(),
            netFlowMinor=(Volume(posted,"Deposit")-Volume(posted,"Withdrawal")).ToString(),
            assetsMinor=balances.Where(x=>x.Kind!="Liability").Sum(x=>(decimal)x.Net).ToString(),
            liabilitiesMinor=(-balances.Where(x=>x.Kind=="Liability").Sum(x=>(decimal)x.Net)).ToString(),
            velocityAlerts,
            daily=posted.GroupBy(x=>(string)x.LocalDay).Select(g=>new {
                day=g.Key, deposit=Volume(g,"Deposit").ToString(), withdrawal=Volume(g,"Withdrawal").ToString(),
                volume=g.Sum(x=>(decimal)x.Volume).ToString()
            })
        });
    }
}
