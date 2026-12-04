using System.Collections.Concurrent;
using System.Diagnostics;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class LogTest : BrowserTest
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
        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, [], TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Observe(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked)>();
        Page.Response += (_, response) => log.Enqueue((response.Request.Method, response.Url, response.Status, null));

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Intercept(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked)>();
        long holdTicks = 0;
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync("**/*", async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true));
            var start = Stopwatch.GetTimestamp();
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

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);

        Assert.IsEmpty(errors);
        BenchmarkRow.Append(TestContext, site, page, log, TimeSpan.FromTicks(holdTicks));
    }
}
