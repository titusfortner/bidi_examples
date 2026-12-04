using System.Collections.Concurrent;
using System.Diagnostics;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class LogTest : BrowserTest
{
    private const string ReadTiming = """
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
            });
        }
        """;

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Baseline(string site)
    {
        await Page.GotoAsync(site);
        var timing = await Page.EvaluateAsync<string>(ReadTiming);

        BenchmarkRow.Append(TestContext, site, timing, 0, 0, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Observe(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int Status)>();
        Page.Response += (_, response) => log.Enqueue((response.Request.Method, response.Url, response.Status));

        await Page.GotoAsync(site);
        var timing = await Page.EvaluateAsync<string>(ReadTiming);

        BenchmarkRow.Append(TestContext, site, timing, log.Count, 0, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Intercept(string site)
    {
        int seen = 0, held = 0;
        long holdTicks = 0;
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync("**/*", async route =>
        {
            Interlocked.Increment(ref seen);
            Interlocked.Increment(ref held);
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
        var timing = await Page.EvaluateAsync<string>(ReadTiming);

        Assert.IsEmpty(errors);
        BenchmarkRow.Append(TestContext, site, timing, seen, held, TimeSpan.FromTicks(holdTicks));
    }
}
