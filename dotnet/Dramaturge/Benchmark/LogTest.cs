using System.Collections.Concurrent;
using System.Diagnostics;
using Dramaturge.Network;

namespace DramaturgeExamples.Benchmark;

[TestClass]
[BenchmarkOnly]
public class LogTest : NewBrowserPageTest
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
                browserVersion: brand ? brand.version : navigator.userAgent.match(/Firefox\/(\S+)/)?.[1],
                requests: [timing, ...performance.getEntriesByType('resource')].map(entry => ({ url: entry.name, initiator: entry.initiatorType, status: entry.responseStatus })),
            });
        }
        """;

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Baseline(string site)
    {
        await Page.NavigateAsync(site);
        string page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, [], TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Observe(string site)
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync(site);
        string page = await Page.EvaluateAsync<string>(ReadPage);
        IReadOnlyList<NetworkRequest> log = await monitor.GetCapturedTrafficAsync(TimeSpan.Zero);

        BenchmarkRow.Append(TestContext, site, page, [.. log.Select(request => (request.Method, request.Url, (int?)request.ResponseStatusCode, (bool?)null))], TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Intercept(string site)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked)> log = new();
        long holdTicks = 0;
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true));
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.ContinueAsync();
                Interlocked.Add(ref holdTicks, Stopwatch.GetElapsedTime(start).Ticks);
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.NavigateAsync(site);
        string page = await Page.EvaluateAsync<string>(ReadPage);

        Assert.IsEmpty(errors);
        BenchmarkRow.Append(TestContext, site, page, log, TimeSpan.FromTicks(holdTicks));
    }
}
