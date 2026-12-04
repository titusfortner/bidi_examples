using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates and reads timings through the BiDi browsing context.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class LogTest : DriverTest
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
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete });
        var timing = await context.Script.CallFunctionAsync<string>(ReadTiming, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, timing!, 0, 0, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Observe(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, long Status)>();
        await using var logger = await bidi.Network.ResponseCompleted.SubscribeAsync(e => log.Enqueue((e.Request.Method, e.Request.Url, e.Response.Status)));

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete });
        var timing = await context.Script.CallFunctionAsync<string>(ReadTiming, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, timing!, log.Count, 0, TimeSpan.Zero);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    public async Task Intercept(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        int seen = 0, held = 0;
        long holdTicks = 0;
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            Interlocked.Increment(ref seen);
            if (!e.IsBlocked) return;
            Interlocked.Increment(ref held);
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
        var timing = await context.Script.CallFunctionAsync<string>(ReadTiming, awaitPromise: true);

        Assert.IsEmpty(errors);
        BenchmarkRow.Append(TestContext, site, timing!, seen, held, TimeSpan.FromTicks(holdTicks));
    }
}
