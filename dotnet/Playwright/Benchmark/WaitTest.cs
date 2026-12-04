using System.Collections.Concurrent;
using System.Diagnostics;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class WaitTest : BrowserTest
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
    [DataRow("https://demo.playwright.dev/api-mocking/", "https://demo.playwright.dev/api-mocking/api/v1/fruits")]
    public async Task Observe(string site, string url)
    {
        var response = await Page.RunAndWaitForResponseAsync(() => Page.GotoAsync(site), url);
        var finished = Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        Assert.AreEqual(200, response.Status);
        BenchmarkRow.Append(TestContext, site, page, [(response.Request.Method, response.Url, response.Status, null, null)], [], finished);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/", "https://demo.playwright.dev/api-mocking/api/v1/fruits")]
    public async Task Intercept(string site, string url)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var received = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Page.RouteAsync(url, async route =>
        {
            var started = Now();
            var start = Stopwatch.GetTimestamp();
            try
            {
                var response = await route.FetchAsync();
                var inHand = Now();
                log.Enqueue((route.Request.Method, route.Request.Url, response.Status, true, started));
                await route.FulfillAsync(new() { Response = response });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                received.TrySetResult(inHand);
            }
            catch (Exception exception)
            {
                received.TrySetException(exception);
            }
        });

        await Page.GotoAsync(site);
        var finished = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, finished);
    }

    private static double Now() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
}
