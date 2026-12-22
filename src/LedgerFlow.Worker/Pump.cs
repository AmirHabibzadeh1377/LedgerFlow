using LedgerFlow.Persistence;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;
using LedgerFlow.Contracts;
public class Pump(IServiceScopeFactory scopes, IConfiguration config) : BackgroundService
{
    public bool Connected
    {
        get; private set;
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory { Uri = new Uri(config["Broker"] ?? throw new InvalidOperationException()), AutomaticRecoveryEnabled = false };
                await using var connection = await factory.CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), ct);
                await channel.QueueDeclareAsync("ledger.dead", true, false, false, cancellationToken: ct);
                await channel.QueueDeclareAsync("ledger", true, false, false, new Dictionary<string, object?> { { "x-dead-letter-exchange", "" }, { "x-dead-letter-routing-key", "ledger.dead" } }, cancellationToken: ct);
                Connected = true;
                while (channel.IsOpen && !ct.IsCancellationRequested)
                {
                    using var scope = scopes.CreateScope();
                    var bus = scope.ServiceProvider.GetRequiredService<Dispatcher>();
                    var d = bus.Lease();
                    if (d != null)
                    {
                        await channel.BasicPublishAsync("", "ledger", true, new BasicProperties { Persistent = true, MessageId = d.EventId.ToString() }, Encoding.UTF8.GetBytes(d.Payload), ct);
                        bus.Published(d);
                    }
                    var msg = await channel.BasicGetAsync("ledger", false, ct);
                    if (msg == null)
                    {
                        if (d == null)
                            await Task.Delay(250, ct);
                        continue;
                    }
                    var payload = Encoding.UTF8.GetString(msg.Body.Span);
                    bool ack = true;
                    try
                    {
                        await bus.Consume(payload);
                    }
                    catch (Exception e) when (e is InvalidDataException or JsonException) { ack = false; }
                    catch { ack = bus.Retry(JsonSerializer.Deserialize<Message>(payload, JsonSerializerOptions.Web)!.EventId); }
                    if (ack)
                        await channel.BasicAckAsync(msg.DeliveryTag, false, ct);
                    else
                        await channel.BasicRejectAsync(msg.DeliveryTag, false, ct);
                }
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) { Console.Error.WriteLine($"Outbox SQL error {ex.Number} at line {ex.LineNumber}"); }
            catch (Exception e) { Console.Error.WriteLine(e.GetType().Name); }
            Connected = false;
            await Task.Delay(5000, ct);
        }
    }
}
public class Maintenance(IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<Dispatcher>().Maintain();
            }
            catch (Exception e) { Console.Error.WriteLine(e.GetType().Name); }
            await Task.Delay(TimeSpan.FromMinutes(1), ct);
        }
    }
}
