using Dapper;
using LedgerFlow.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using System.Text;
using Xunit;

public partial class Flow
{
    [Fact, Trait("Category","Transport")]
    public async Task T38T39PublisherAndConsumerRecovery()
    {
        direct=true;
        var uri=new Uri(Environment.GetEnvironmentVariable("TestBroker") ?? throw new InvalidOperationException("Set TestBroker to a loopback RabbitMQ instance"));
        Assert.True(uri.IsLoopback);
        var factory=new ConnectionFactory{Uri=uri,AutomaticRecoveryEnabled=false};
        var a=await Register();
        var b=await Register();
        var sourceWalletId=await Wallet(a);
        var destinationWalletId=await Wallet(b);
        await Deposit(a,sourceWalletId);
        await Call("CreateTransfer",new{sourceWalletId,destinationWalletId,currency="IRR",amountMinor="50",reference="rabbit-recovery"},a);
        var queue="test.ledger."+Guid.NewGuid().ToString("N");
        await using var db=Open();
        var bus=new Dispatcher(db,time,new Tokens());
        var first=bus.Lease()!;
        Assert.Contains("TransactionPosted",first.Payload);
        async Task Publish(Dispatcher.Delivery delivery)
        {
            await using var connection=await factory.CreateConnectionAsync();
            await using var channel=await connection.CreateChannelAsync(new CreateChannelOptions(true,true));
            await channel.QueueDeclareAsync(queue,true,false,false,new Dictionary<string,object?>{{"x-expires",600000}});
            await channel.BasicPublishAsync("",queue,true,new BasicProperties{Persistent=true,MessageId=delivery.EventId.ToString()},Encoding.UTF8.GetBytes(delivery.Payload));
        }
        // Lose the publisher after confirm but before the SQL mark.
        await Publish(first);
        time.Advance(TimeSpan.FromSeconds(31));
        var again=bus.Lease()!;
        Assert.Equal(first.EventId,again.EventId);
        await Publish(again);
        bus.Published(again);
        await using(var consumer=await factory.CreateConnectionAsync())
        await using(var channel=await consumer.CreateChannelAsync())
        {
            var delivery=await channel.BasicGetAsync(queue,false);
            Assert.NotNull(delivery);
            await bus.Consume(Encoding.UTF8.GetString(delivery.Body.Span));
            // Close the connection without acknowledgement after the inbox commit.
        }
        await using var resumed=await factory.CreateConnectionAsync();
        await using var receiver=await resumed.CreateChannelAsync();
        var redelivered=false;
        for(var i=0;i<2;i++)
        {
            var message=await receiver.BasicGetAsync(queue,false);
            Assert.NotNull(message);
            redelivered|=message.Redelivered;
            Assert.Equal(first.EventId.ToString(),message.BasicProperties.MessageId);
            await using var next=Open();
            await new Dispatcher(next,time,new Tokens()).Consume(Encoding.UTF8.GetString(message.Body.Span));
            await receiver.BasicAckAsync(message.DeliveryTag,false);
        }
        Assert.True(redelivered);
        Assert.Null(await receiver.BasicGetAsync(queue,false));
        await receiver.QueueDeleteAsync(queue);
        var c=db.Database.GetDbConnection();
        Assert.Equal(1,await c.ExecuteScalarAsync<int>("select count(*) from InboxMessages where EventId=@EventId",new{first.EventId}));
        Assert.Equal(2,await c.ExecuteScalarAsync<int>("select count(distinct RecipientId) from Notification.Notifications where EventId=@EventId",new{first.EventId}));
        Assert.Equal(2,await c.ExecuteScalarAsync<int>("select count(*) from Notification.Notifications where EventId=@EventId",new{first.EventId}));
        Assert.Equal("50",await Balance(b,destinationWalletId));
        await Balanced();
    }
}
