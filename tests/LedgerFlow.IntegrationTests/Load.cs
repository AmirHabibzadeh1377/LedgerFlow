using LedgerFlow.Application;
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Dapper;
public partial class Flow
{
    [Fact, Trait("Category", "Load")]
    public async Task T50SharedDestinations()
    {
        direct = true;
        var target = await Register();
        var destinationWalletId = await Wallet(target);
        var senders = new List<(Account user, Guid wallet)>();
        for (int i = 0; i < 20; i++)
        {
            var a = await Register();
            var w = await Wallet(a);
            await Deposit(a, w, "1000000");
            senders.Add((a, w));
        }
        if (host != null)
        {
            // Provision outside the measured interval. Exercise production JWT validation and rate limits on transfers.
            var signer = host.Services.GetRequiredService<ISecurity>();
            foreach(var user in senders.Select(x=>x.user).Append(target))
                tokens[user.Sid]=signer.Sign(user.Id,user.Sid,user.Version,time.GetUtcNow().UtcDateTime);
            direct=false;
        }
        var durations = new ConcurrentBag<double>();
        int serverErrors=0, errors = 0, conflicts = 0, posted = 0, replays = 0;
        var watch = Stopwatch.StartNew();
        await Task.WhenAll(senders.Select(async sender =>
        {
            int i = 0;
            while (watch.Elapsed.TotalSeconds < 300)
            {
                var key = Guid.NewGuid().ToString();
                var request = new
                {
                    sourceWalletId = sender.wallet,
                    destinationWalletId,
                    currency = "IRR",
                    amountMinor = "1",
                    reference = "load" + i
                };
                foreach (var k in i % 10 == 0 ? new[] { key, key, Guid.NewGuid().ToString() } : new[] { key })
                {
                    var t = Stopwatch.StartNew();
                    try
                    {
                        var r = await Call("CreateTransfer", request, sender.user, k);
                        if (r.Replay)
                            Interlocked.Increment(ref replays);
                        else
                            Interlocked.Increment(ref posted);
                    }
                    catch (Fault f) when (f.Message == "REFERENCE_EXISTS") { Interlocked.Increment(ref conflicts); }
                    catch (Fault f) when(f.Status>=500){Interlocked.Increment(ref serverErrors);Interlocked.Increment(ref errors);}
                    catch { Interlocked.Increment(ref errors); }
                    durations.Add(t.Elapsed.TotalMilliseconds);
                }
                i++;
                await Task.Delay(direct?950:2900);
            }
        }));
        var elapsed = watch.Elapsed.TotalSeconds;
        var sorted = durations.Order().ToArray();
        double Percent(double p) => sorted[(int)(p * (sorted.Length - 1))];
        var final = await Balance(target, destinationWalletId);
        await Balanced();
        var report = new
        {
            scope = direct?"SQL dispatcher, excluding HTTP and broker":"Kestrel HTTP + SQL, excluding AMQP",
            serverErrors,
            users = 20,
            elapsed,
            requests = sorted.Length,
            perSecond = sorted.Length / elapsed,
            p50Ms = Percent(.50),
            p95Ms = Percent(.95),
            p99Ms = Percent(.99),
            errors,
            conflicts,
            replays,
            posted,
            final,
            processors = Environment.ProcessorCount,
            os = Environment.OSVersion.ToString(),
            runtime = Environment.Version.ToString(),
            at = DateTime.UtcNow
        };
        await File.WriteAllTextAsync(Environment.GetEnvironmentVariable("LoadReport") ?? "load.json", JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Assert.Equal(0, errors);
        Assert.Equal(posted.ToString(), final);
        Assert.Equal(replays, conflicts);
        Assert.True(replays > 0);
    }
}
