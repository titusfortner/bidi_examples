using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates and reads the page through the BiDi browsing context.
// No Predicate test: a BiDi intercept takes only URL patterns, so matching in the client is the Universal test.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class BlockTest : DriverTest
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

    private static readonly string[] Hosts =
    [
        "a57.foxnews.com", "images.taboola.com", "cdn.taboola.com", "trc.taboola.com",
        "c.amazon-adsystem.com", "config.aps.amazon-adsystem.com", "aax.amazon-adsystem.com",
        "static.criteo.net", "gum.criteo.com", "cdn.confiant-integrations.net",
        "www.googletagmanager.com", "static.chartbeat.com", "ping.chartbeat.net", "mabping.chartbeat.net",
        "sb.scorecardresearch.com", "dpm.demdex.net", "bat.bing.com", "cdn-gl.imrworldwide.com",
        "cdn.segment.com", "cdn.optimizely.com",
    ];

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
    public async Task Narrow(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new()
        {
            UrlPatterns = [.. Hosts.Select(host => new PatternUrlPattern { Hostname = host })]
        });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await bidi.Network.FailRequestAsync(e.Request.Request);
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
    public async Task Universal(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (Hosts.Contains(new Uri(e.Request.Url).Host))
                    await bidi.Network.FailRequestAsync(e.Request.Request);
                else
                    await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
