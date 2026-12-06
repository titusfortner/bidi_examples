using System.Collections.Concurrent;
using System.Diagnostics;
using Dramaturge;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// Predicate matches in the route's condition, which logs every request: Dramaturge continues those it rejects without calling the handler.
[TestClass]
[BenchmarkOnly]
public class MatchTest : NewBrowserPageTest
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

    private static Task AddBenchmarkHeader(Route route)
    {
        Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
        headers["X-Benchmark"] = "1";
        return route.ContinueAsync(new RouteOverrides { Headers = headers });
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=1")]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=10")]
    public async Task Narrow(string site)
    {
        string host = MatchedHost;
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
        string marked = await Page.EvaluateAsync<string>("() => JSON.stringify(window.benchmarkHeaders ?? [])");

        Assert.AreEqual(Marked(site), marked);
        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=1")]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=10")]
    public async Task Universal(string site)
    {
        string host = MatchedHost;
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            long start = Stopwatch.GetTimestamp();
            try
            {
                if (new Uri(route.Request.Url).Host == host)
                    await AddBenchmarkHeader(route);
                else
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
        string marked = await Page.EvaluateAsync<string>("() => JSON.stringify(window.benchmarkHeaders ?? [])");

        Assert.AreEqual(Marked(site), marked);
        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=1")]
    [DataRow("http://127.0.0.1:8740/control/burst/200?match=10")]
    public async Task Predicate(string site)
    {
        string host = MatchedHost;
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
        string marked = await Page.EvaluateAsync<string>("() => JSON.stringify(window.benchmarkHeaders ?? [])");

        Assert.AreEqual(Marked(site), marked);
        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
