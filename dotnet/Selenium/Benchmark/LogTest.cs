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
public class LogTest : DriverTest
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
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete });
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, [], TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Observe(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked)>();
        await using var logger = await bidi.Network.ResponseCompleted.SubscribeAsync(e => log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null)));

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete });
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Intercept(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked)>();
        long holdTicks = 0;
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                Interlocked.Add(ref holdTicks, Stopwatch.GetElapsedTime(start).Ticks);
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete });
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        Assert.IsEmpty(errors);
        BenchmarkRow.Append(TestContext, site, page!, log, TimeSpan.FromTicks(holdTicks));
    }
}
