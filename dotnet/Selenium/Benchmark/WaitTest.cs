using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates and reads the page through the BiDi browsing context.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class WaitTest : DriverTest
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
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        await using var responses = await bidi.Network.ResponseCompleted.StreamAsync();

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var response = await responses.ReadAllAsync()
            .FirstAsync(e => e.Request.Url == url)
            .AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        var finished = Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        Assert.AreEqual(200, response.Response.Status);
        BenchmarkRow.Append(TestContext, site, page!, [(response.Request.Method, response.Request.Url, (int)response.Response.Status, null, response.Timestamp.ToUnixTimeMilliseconds())], [], finished);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/", "https://demo.playwright.dev/api-mocking/api/v1/fruits")]
    public async Task Intercept(string site, string url)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var received = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await bidi.Network.AddInterceptAsync([InterceptPhase.ResponseStarted], new() { UrlPatterns = [url] });
        await using var handler = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            var inHand = Now();
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, e.IsBlocked, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                // Chrome rejects continuing a response without a reason phrase, and HTTP/2 responses carry none.
                await bidi.Network.ContinueResponseAsync(e.Request.Request, new() { StatusCode = e.Response.Status, ReasonPhrase = "OK" });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                received.TrySetResult(inHand);
            }
            catch (Exception exception)
            {
                received.TrySetException(exception);
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var finished = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, holds, finished);
    }

    private static double Now() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
}
