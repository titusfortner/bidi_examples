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
                timeOrigin: performance.timeOrigin,
                browserVersion: brand ? brand.version : navigator.userAgent.match(/Firefox\/(\S+)/)?.[1],
                viewport: innerWidth + 'x' + innerHeight,
                requests: [timing, ...performance.getEntriesByType('resource')].map(entry => ({ url: entry.name, startTime: entry.startTime, initiator: entry.initiatorType, status: entry.responseStatus })),
            });
        }
        """;

    [TestMethod]
    [DataRow("https://www.selenium.dev/documentation/webdriver/elements/locators/")]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    [DataRow("http://127.0.0.1:8740/control/burst/10")]
    [DataRow("http://127.0.0.1:8740/control/burst/50")]
    [DataRow("http://127.0.0.1:8740/control/burst/200")]
    [DataRow("http://127.0.0.1:8740/control/chain/10")]
    [DataRow("http://127.0.0.1:8740/control/chain/50")]
    [DataRow("http://127.0.0.1:8740/control/chain/200")]
    [DataRow("http://127.0.0.1:8740/control/kinds")]
    [DataRow("http://127.0.0.1:8740/control/kinds?read")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/20")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/40")]
    [DataRow("http://127.0.0.1:8740/control/waves/10/20")]
    [DataRow("http://127.0.0.1:8740/control/burst/10?data=200")]
    public async Task Baseline(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, [], [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("https://www.selenium.dev/documentation/webdriver/elements/locators/")]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    [DataRow("http://127.0.0.1:8740/control/burst/10")]
    [DataRow("http://127.0.0.1:8740/control/burst/50")]
    [DataRow("http://127.0.0.1:8740/control/burst/200")]
    [DataRow("http://127.0.0.1:8740/control/chain/10")]
    [DataRow("http://127.0.0.1:8740/control/chain/50")]
    [DataRow("http://127.0.0.1:8740/control/chain/200")]
    [DataRow("http://127.0.0.1:8740/control/kinds")]
    [DataRow("http://127.0.0.1:8740/control/kinds?read")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/20")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/40")]
    [DataRow("http://127.0.0.1:8740/control/waves/10/20")]
    [DataRow("http://127.0.0.1:8740/control/burst/10?data=200")]
    public async Task Observe(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        await using var logger = await bidi.Network.ResponseCompleted.SubscribeAsync(e => log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null, e.Timestamp.ToUnixTimeMilliseconds())));

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        BenchmarkRow.Append(TestContext, site, page!, log, [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("https://www.selenium.dev/documentation/webdriver/elements/locators/")]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    [DataRow("http://127.0.0.1:8740/control/burst/10")]
    [DataRow("http://127.0.0.1:8740/control/burst/50")]
    [DataRow("http://127.0.0.1:8740/control/burst/200")]
    [DataRow("http://127.0.0.1:8740/control/chain/10")]
    [DataRow("http://127.0.0.1:8740/control/chain/50")]
    [DataRow("http://127.0.0.1:8740/control/chain/200")]
    [DataRow("http://127.0.0.1:8740/control/kinds")]
    [DataRow("http://127.0.0.1:8740/control/kinds?read")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/20")]
    [DataRow("http://127.0.0.1:8740/control/waves/5/40")]
    [DataRow("http://127.0.0.1:8740/control/waves/10/20")]
    [DataRow("http://127.0.0.1:8740/control/burst/10?data=200")]
    public async Task Intercept(string site)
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
