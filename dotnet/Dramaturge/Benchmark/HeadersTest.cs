using System.Collections.Concurrent;
using System.Diagnostics;
using Dramaturge;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// The route's condition logs every request the browser held: requests it rejects never reach the handler.
// No Predicate test: a route's condition always runs in the client, so a predicate route is the Universal test.
[TestClass]
[BenchmarkOnly]
public class HeadersTest : NewBrowserPageTest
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

    private static Task AddBenchmarkHeader(Route route)
    {
        Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
        headers["X-Benchmark"] = "1";
        return route.ContinueAsync(new RouteOverrides { Headers = headers });
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Narrow(string site)
    {
        string host = new Uri(site).Host;
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(request =>
        {
            log.Enqueue((request.Method, request.Url, null, true, request.Timings.TimeOrigin));
            return new Uri(request.Url).Host == host;
        }, async route =>
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                await AddBenchmarkHeader(route);
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }, filter: new UrlPatternPattern { HostName = host });

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
    {
        string host = new Uri(site).Host;
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(request =>
        {
            log.Enqueue((request.Method, request.Url, null, true, request.Timings.TimeOrigin));
            return new Uri(request.Url).Host == host;
        }, async route =>
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                await AddBenchmarkHeader(route);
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
