using System.Collections.Concurrent;
using System.Diagnostics;

namespace DramaturgeExamples.Benchmark;

// Aborted: the handler continues a request 500 ms after the page aborted it. Closed: the browser is closed while a handler is
// still holding a request; navigated_ms and next_command_ms are when closing started and returned.
[TestClass]
[BenchmarkOnly]
public class ReliabilityTest : NewBrowserPageTest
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
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        TaskCompletionSource held = new();
        TaskCompletionSource<double> returned = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            bool isSlow = route.Request.Url.EndsWith(slow);
            long start = Stopwatch.GetTimestamp();
            try
            {
                if (isSlow)
                {
                    held.TrySetResult();
                    await Task.Delay(hold);
                }
                await route.ContinueAsync();
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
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

        await Page.NavigateAsync(site);
        string page = await Page.EvaluateAsync<string>(ReadPage);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));
        double? closing = null, closed = null;
        if (close)
        {
            closing = BenchmarkRow.Now();
            await StopBrowserAsync();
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

        BenchmarkRow.Append(TestContext, site, page, log, holds, finished, navigated: closing, nextCommand: closed, errors: errors);
    }
}
