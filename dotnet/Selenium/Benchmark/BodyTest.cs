using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// None observes responses without collecting their bodies; All collects every body and reads it in the handler.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class BodyTest : DriverTest
{
    private const string ReadPage = """
        async () => {
            let timing = performance.getEntriesByType('navigation')[0];
            while (!timing || timing.loadEventEnd === 0) {
                await new Promise(resolve => setTimeout(resolve, 50));
                timing = performance.getEntriesByType('navigation')[0];
            }
            const brands = navigator.userAgentData ? (await navigator.userAgentData.getHighEntropyValues(['fullVersionList'])).fullVersionList : [];
            const brand = brands.find(entry => !/Not|Chromium/.test(entry.brand)) ?? brands.find(entry => entry.brand === 'Chromium');
            return JSON.stringify({
                domContentLoadedEventEnd: timing.domContentLoadedEventEnd,
                loadEventEnd: timing.loadEventEnd,
                timeOrigin: performance.timeOrigin,
                browserVersion: brand ? brand.version : navigator.userAgent.match(/Firefox\/(\S+)/)?.[1],
                viewport: innerWidth + 'x' + innerHeight,
                requests: [timing, ...performance.getEntriesByType('resource')].map(entry => ({ url: entry.name, startTime: entry.startTime, initiator: entry.initiatorType, status: entry.responseStatus })),
            });
        }
        """;

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/100000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000000")]
    public async Task None(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        await using var logger = await bidi.Network.ResponseCompleted.SubscribeAsync(e => log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null, e.Timestamp.ToUnixTimeMilliseconds())));

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/100000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000000")]
    public async Task All(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var done = 0;
        var read = 0;
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Response], 20_000_000);
        await using var handler = await bidi.Network.ResponseCompleted.SubscribeAsync(async e =>
        {
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null, started));
            try
            {
                var body = await bidi.Network.GetDataAsync(DataType.Response, e.Request.Request, new() { Collector = collector.Collector });
                Check(e.Request.Url, body switch { StringBytesValue text => Encoding.UTF8.GetBytes(text.Value), Base64BytesValue bytes => bytes.Value.ToArray(), _ => [] }, ref read);
                finished.Enqueue((e.Request.Url, started, BenchmarkRow.Now()));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                Interlocked.Increment(ref done);
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => log.Count, () => Volatile.Read(ref done));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);
        if (read < Scripts(site)) errors.Enqueue(new InvalidDataException($"{read} of {Scripts(site)} bodies read"));

        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page!);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page!, log, [], last, null, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    // Each script's body is known from its URL, so a body read can be checked byte for byte.
    private static void Check(string url, byte[] body, ref int read)
    {
        var script = Regex.Match(url, @"/control/bodies/\d+/(\d+)/(\d+)\.js$");
        if (!script.Success) return;
        var prefix = $"//{int.Parse(script.Groups[2].Value):D6}";
        var expected = Encoding.ASCII.GetBytes(prefix + new string('x', int.Parse(script.Groups[1].Value) - prefix.Length - 1) + "\n");
        if (!body.AsSpan().SequenceEqual(expected)) throw new InvalidDataException($"{url}: {body.Length} bytes, not the {expected.Length} sent");
        Interlocked.Increment(ref read);
    }

    private static int Scripts(string site) => int.Parse(Regex.Match(site, @"/control/bodies/(\d+)/").Groups[1].Value);

    // Waits until every handler called so far has returned and none has been called for a second.
    private static async Task WaitForHandlersAsync(Func<int> called, Func<int> done)
    {
        var total = Stopwatch.StartNew();
        var quiet = Stopwatch.StartNew();
        var last = -1;
        while (quiet.Elapsed < TimeSpan.FromSeconds(1))
        {
            if (total.Elapsed > TimeSpan.FromSeconds(240)) Assert.Fail($"handlers still running after 240 s: {done()} of {called()} returned");
            var count = called();
            if (count != last || done() < count)
            {
                last = count;
                quiet.Restart();
            }
            await Task.Delay(50);
        }
    }
}
