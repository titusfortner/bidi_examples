using System.Collections.Concurrent;
using System.Diagnostics;
using Dramaturge.Network;

namespace DramaturgeExamples.Benchmark;

[TestClass]
[BenchmarkOnly]
public class LogTest : NewBrowserPageTest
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
        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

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
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);
        IReadOnlyList<NetworkRequest> log = await monitor.GetCapturedTrafficAsync(TimeSpan.Zero);

        BenchmarkRow.Append(TestContext, site, page, [.. log.Select(request => (request.Method, request.Url, (int?)request.ResponseStatusCode, (bool?)null, (double?)(request.StartedDateTime - DateTime.UnixEpoch).TotalMilliseconds))], [], navigated: navigated, nextCommand: nextCommand);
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
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.ContinueAsync();
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
