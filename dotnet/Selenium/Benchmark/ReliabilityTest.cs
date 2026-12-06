using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Aborted: the handler continues a request 500 ms after the page aborted it. Closed: the browser is closed while a handler is
// still holding a request; navigated_ms and next_command_ms are when closing started and returned.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class ReliabilityTest : DriverTest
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
    [DataRow("http://127.0.0.1:8740/control/abort", "/control/abort/fetch")]
    [DataRow("http://127.0.0.1:8740/control/pending", "/control/pending/slow")]
    public async Task Aborted(string site, string slow) => await HoldAsync(site, slow, TimeSpan.FromMilliseconds(500), close: false);

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/pending", "/control/pending/slow")]
    public async Task Closed(string site, string slow) => await HoldAsync(site, slow, TimeSpan.FromSeconds(3), close: true);

    private async Task HoldAsync(string site, string slow, TimeSpan hold, bool close)
    {
        var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        var held = new TaskCompletionSource();
        var returned = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var isSlow = e.Request.Url.EndsWith(slow);
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (isSlow)
                {
                    held.TrySetResult();
                    await Task.Delay(hold);
                }
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                if (isSlow) returned.TrySetResult(BenchmarkRow.Now());
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));
        double? closing = null, closed = null;
        if (close)
        {
            closing = BenchmarkRow.Now();
            QuitDriver();
            Driver = null!;
            closed = BenchmarkRow.Now();
        }
        double? finished = null;
        try
        {
            finished = await returned.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch (TimeoutException)
        {
            errors.Enqueue(new TimeoutException($"the handler holding {slow} had not returned 15 s later"));
        }
        try
        {
            await handler.DisposeAsync();
            await bidi.DisposeAsync();
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }

        BenchmarkRow.Append(TestContext, site, page!, log, holds, finished, navigated: closing, nextCommand: closed, errors: errors);
    }
}
