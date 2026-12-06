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
public class MatchTest : DriverTest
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

    private const string MatchedHost = "localhost";

    // The control page asks for the first m scripts of ?match=m from localhost, and each one sent with the header records its host.
    private static string Marked(string site) =>
        $"[{string.Join(',', Enumerable.Repeat($"\"{MatchedHost}:8740\"", int.Parse(site.Split("match=")[1])))}]";

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=1")]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=10")]
    public async Task Narrow(string site)
    {
        var host = MatchedHost;
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = [new PatternUrlPattern { Hostname = host }] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
                {
                    Headers = [.. e.Request.Headers, new Header("X-Benchmark", "1")]
                });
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
        var marked = await context.Script.EvaluateAsync<string>("JSON.stringify(window.benchmarkHeaders ?? [])", awaitPromise: false);

        Assert.AreEqual(Marked(site), marked);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=1")]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=10")]
    public async Task Universal(string site)
    {
        var host = MatchedHost;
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
                if (new Uri(e.Request.Url).Host == host)
                    await bidi.Network.ContinueRequestAsync(e.Request.Request, new()
                    {
                        Headers = [.. e.Request.Headers, new Header("X-Benchmark", "1")]
                    });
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
        var marked = await context.Script.EvaluateAsync<string>("JSON.stringify(window.benchmarkHeaders ?? [])", awaitPromise: false);

        Assert.AreEqual(Marked(site), marked);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
