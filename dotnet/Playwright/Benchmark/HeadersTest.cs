using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Playwright;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class HeadersTest : BrowserTest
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

    private static Task AddBenchmarkHeader(IRoute route) =>
        route.ContinueAsync(new() { Headers = new Dictionary<string, string>(route.Request.Headers) { ["x-benchmark"] = "1" } });

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Narrow(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync($"https://{new Uri(site).Host}/**", async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var start = Stopwatch.GetTimestamp();
            try
            {
                await AddBenchmarkHeader(route);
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

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
    {
        var host = new Uri(site).Host;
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
                if (new Uri(route.Request.Url).Host == host)
                    await AddBenchmarkHeader(route);
                else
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

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Predicate(string site)
    {
        var host = new Uri(site).Host;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        // Logged in the predicate: requests it rejects are continued by Playwright and never reach the handler.
        await Page.RouteAsync(url =>
        {
            log.Enqueue(("", url, null, true, (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds));
            return new Uri(url).Host == host;
        }, async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await AddBenchmarkHeader(route);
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
