using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Playwright.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, Process adds 50 ms of
// awaited work to Intercept, and Single does what Process does for only one request the page makes while loading, filtered by URL. Compare with LogTest.Baseline.
[TestClass]
[BenchmarkOnly]
public class LiveTest : BrowserTest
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

    private static readonly Dictionary<string, string> Targets = new()
    {
        ["https://en.wikipedia.org/wiki/Moon"] = "https://en.wikipedia.org/static/images/icons/enwiki-25.svg",
        ["https://www.foxnews.com/"] = "https://prod-hp.foxnews.com/published/engagement/data.json",
        ["https://github.com/SeleniumHQ/selenium"] = "https://github.com/SeleniumHQ/selenium/actions/workflows/ci.yml/badge.svg?event=push",
    };

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public async Task Observe(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        await using var file = TemporaryFile();
        Page.Request += (_, request) =>
        {
            var started = BenchmarkRow.Now();
            log.Enqueue((request.Method, request.Url, null, null, started));
            Write(file, request);
            finished.Enqueue((request.Url, started, BenchmarkRow.Now()));
        };

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, log, [], last, handled: finished, navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Intercept(string site) => InterceptAsync(site, TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Process(string site) => InterceptAsync(site, TimeSpan.FromMilliseconds(50));

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Single(string site) => InterceptAsync(site, TimeSpan.FromMilliseconds(50), Targets[site]);

    private async Task InterceptAsync(string site, TimeSpan processing, string? only = null)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var done = 0;
        await using var file = TemporaryFile();
        await Page.RouteAsync(only is null ? new Regex(".*") : new Regex($"^{Regex.Escape(only)}$"), async route =>
        {
            var started = BenchmarkRow.Now();
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                Write(file, route.Request);
                if (processing > TimeSpan.Zero) await Task.Delay(processing);
                await route.ContinueAsync();
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                finished.Enqueue((route.Request.Url, started, BenchmarkRow.Now()));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                Interlocked.Increment(ref done);
            }
        });

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => log.Count, () => Volatile.Read(ref done));
        var page = await Page.EvaluateAsync<string>(ReadPage);

        if (only is not null) Assert.IsTrue(holds.Any(), $"{only} was not intercepted");
        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, log, holds, last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private static void Write(StreamWriter file, IRequest request)
    {
        var headers = string.Join("\n", request.Headers.Select(header => $"{header.Key}: {header.Value}"));
        lock (file) file.WriteLine($"{request.Method} {request.Url}\n{headers}\n\n{request.PostData}\n");
    }

    private static StreamWriter TemporaryFile() =>
        new(new FileStream(Path.GetTempFileName(), FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.DeleteOnClose));

    // Waits until every handler called so far has returned and none has been called for a second.
    private static async Task WaitForHandlersAsync(Func<int> called, Func<int> done)
    {
        var total = Stopwatch.StartNew();
        var quiet = Stopwatch.StartNew();
        var last = -1;
        while (quiet.Elapsed < TimeSpan.FromSeconds(1))
        {
            if (total.Elapsed > TimeSpan.FromSeconds(240)) Assert.Fail($"handlers still running after 240 s: {done()} of {called()} returned");
            var count = called();
            if (count != last || done() < count)
            {
                last = count;
                quiet.Restart();
            }
            await Task.Delay(50);
        }
    }
}
