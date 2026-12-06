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
    [DataRow("https://www.foxnews.com/")]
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
        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, [], [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("https://www.selenium.dev/documentation/webdriver/elements/locators/")]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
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
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        Page.Response += (_, response) => log.Enqueue((response.Request.Method, response.Url, response.Status, null, null));

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("https://www.selenium.dev/documentation/webdriver/elements/locators/")]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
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
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync("**/*", async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var start = Stopwatch.GetTimestamp();
            try
            {
                await route.ContinueAsync();
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
