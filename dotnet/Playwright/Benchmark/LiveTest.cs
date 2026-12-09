using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Playwright.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, InterceptWithoutBodies logs
// only headers, Process adds 20 ms of awaited work to Intercept, and MockImages answers every request to the site's image
// hosts, filtered by hostname, with one small image. Compare with LogTest.Baseline.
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

    private static readonly Dictionary<string, string[]> ImageHosts = new()
    {
        ["https://en.wikipedia.org/wiki/Moon"] = ["upload.wikimedia.org", "thumb.wikimedia.org"],
        ["https://www.nbcnews.com/"] = ["media-cldnry.s-nbcnews.com"],
        ["https://github.com/SeleniumHQ/selenium"] = ["avatars.githubusercontent.com", "camo.githubusercontent.com"],
    };

    private static readonly byte[] Image = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "cases", "fixtures", "logo.svg"));

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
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
            Write(file, request, readBodies: true);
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
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Intercept(string site) => InterceptAsync(site, TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task InterceptWithoutBodies(string site) => InterceptAsync(site, TimeSpan.Zero, readBodies: false);

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Process(string site) => InterceptAsync(site, TimeSpan.FromMilliseconds(20));

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.nbcnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task MockImages(string site) => InterceptAsync(site, TimeSpan.Zero, readBodies: false, mockHosts: ImageHosts[site]);

    private async Task InterceptAsync(string site, TimeSpan processing, bool readBodies = true, string[]? mockHosts = null)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var unfinished = new ConcurrentDictionary<int, (string Url, string Step)>();
        var called = 0;
        var done = 0;
        await using var file = TemporaryFile();
        async Task Handle(IRoute route)
        {
            var started = BenchmarkRow.Now();
            var key = Interlocked.Increment(ref called);
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                unfinished[key] = (route.Request.Url, "logging");
                try
                {
                    Write(file, route.Request, readBodies);
                }
                catch (Exception exception)
                {
                    errors.Enqueue(exception);
                }
                unfinished[key] = (route.Request.Url, "processing");
                if (processing > TimeSpan.Zero) await Task.Delay(processing);
                unfinished[key] = (route.Request.Url, "continuing");
                if (mockHosts is null)
                    await route.ContinueAsync();
                else
                    await route.FulfillAsync(new() { BodyBytes = Image, ContentType = "image/svg+xml" });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                finished.Enqueue((route.Request.Url, started, BenchmarkRow.Now()));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                unfinished.TryRemove(key, out _);
                Interlocked.Increment(ref done);
            }
        }
        if (mockHosts is null)
            await Page.RouteAsync(new Regex(".*"), Handle);
        else
            foreach (var host in mockHosts) await Page.RouteAsync($"https://{host}/**", Handle);

        try
        {
            await Page.GotoAsync(site);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"navigation failed; {Unfinished(unfinished.Values)}", exception);
        }
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => Volatile.Read(ref called), () => Volatile.Read(ref done));
        var page = await Page.EvaluateAsync<string>(ReadPage);

        if (mockHosts is not null) Assert.IsTrue(holds.Any(), $"no request to {string.Join(" or ", mockHosts)} was intercepted; in the page's list: {mockHosts.Any(host => page.Contains($"//{host}/"))}");
        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, log, holds, last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private static void Write(StreamWriter file, IRequest request, bool readBodies)
    {
        var headers = string.Join("\n", request.Headers.Select(header => $"{header.Key}: {header.Value}"));
        lock (file) file.WriteLine($"{request.Method} {request.Url}\n{headers}\n\n{(readBodies ? request.PostData : null)}\n");
    }

    private static string Unfinished(ICollection<(string Url, string Step)> handlers) =>
        handlers.Count == 0 ? "no handler was unfinished" : $"{handlers.Count} handlers unfinished: " + string.Join("; ", handlers.GroupBy(handler => handler.Step).Select(step => $"{step.Count()} {step.Key}, such as {string.Join(", ", step.Take(5).Select(handler => handler.Url))}"));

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
