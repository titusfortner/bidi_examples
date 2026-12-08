using System.Collections.Concurrent;
using System.Diagnostics;
using WebDriverBiDi;
using WebDriverBiDi.Network;
using WebDriverBiDi.Session;

namespace DramaturgeExamples.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, Process adds 20 ms of
// awaited work to Intercept, and Single does what Process does for only one request the page makes while loading, filtered by URL. Compare with LogTest.Baseline.
// Observe and the request bodies use the group's WebDriverBiDi driver: Page has no request event and Route has no body.
[TestClass]
[BenchmarkOnly]
public class LiveTest : NewBrowserPageTest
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
        BiDiDriver driver = Browser.Group.Driver;
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(string Url, double? Started, double Finished)> finished = new();
        ConcurrentQueue<Exception> errors = new();
        int called = 0;
        int done = 0;
        await using StreamWriter file = TemporaryFile();
        string collector = await AddCollectorAsync();
        EventObserver<BeforeRequestSentEventArgs> observer = driver.Network.OnBeforeRequestSent.AddObserver(async e =>
        {
            if (e.BrowsingContextId != Page.Id) return;
            Interlocked.Increment(ref called);
            double started = e.Request.Timings.TimeOrigin;
            log.Enqueue((e.Request.Method, e.Request.Url, null, null, started));
            try
            {
                await WriteAsync(file, e.Request, collector);
                finished.Enqueue((e.Request.Url, started, BenchmarkRow.Now()));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                Interlocked.Increment(ref done);
            }
        }, ObservableEventHandlerOptions.RunHandlerAsynchronously);
        await driver.Session.SubscribeAsync(new SubscribeCommandParameters("network.beforeRequestSent", [Page.Id], null));

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => Volatile.Read(ref called), () => Volatile.Read(ref done));
        string page = await Page.EvaluateAsync<string>(ReadPage);
        observer.Unobserve();

        Func<string, double?, bool?> beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        double? last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, log, [], last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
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
    public Task Process(string site) => InterceptAsync(site, TimeSpan.FromMilliseconds(20));

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Single(string site) => InterceptAsync(site, TimeSpan.FromMilliseconds(20), Targets[site]);

    private async Task InterceptAsync(string site, TimeSpan processing, string? only = null)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<(string Url, double? Started, double Finished)> finished = new();
        ConcurrentQueue<Exception> errors = new();
        ConcurrentDictionary<int, (string Url, string Step)> unfinished = new();
        int called = 0;
        int done = 0;
        await using StreamWriter file = TemporaryFile();
        string collector = await AddCollectorAsync();
        await Page.RouteAsync(request => only is null || request.Url == only, async route =>
        {
            double started = route.Request.Timings.TimeOrigin;
            int key = Interlocked.Increment(ref called);
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            long start = Stopwatch.GetTimestamp();
            try
            {
                unfinished[key] = (route.Request.Url, "logging");
                try
                {
                    await WriteAsync(file, route.Request, collector);
                }
                catch (Exception exception)
                {
                    errors.Enqueue(exception);
                }
                unfinished[key] = (route.Request.Url, "processing");
                if (processing > TimeSpan.Zero) await Task.Delay(processing);
                unfinished[key] = (route.Request.Url, "continuing");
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
                unfinished.TryRemove(key, out _);
                Interlocked.Increment(ref done);
            }
        }, filter: only is null ? null : new UrlPatternString(only));

        try
        {
            await Page.NavigateAsync(site);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"navigation failed; {Unfinished(unfinished.Values)}", exception);
        }
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => Volatile.Read(ref called), () => Volatile.Read(ref done));
        string page = await Page.EvaluateAsync<string>(ReadPage);

        if (only is not null) Assert.IsTrue(holds.Any(), $"{only} was not intercepted; in the page's list: {page.Contains(only)}");

        Func<string, double?, bool?> beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        double? last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, log, holds, last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private async Task<string> AddCollectorAsync() =>
        (await Browser.Group.Driver.Network.AddDataCollectorAsync(new AddDataCollectorCommandParameters(10_000_000, DataType.Request))).CollectorId;

    private async Task WriteAsync(StreamWriter file, RequestData request, string collector)
    {
        string? body = request.BodySize > 0
            ? (await Browser.Group.Driver.Network.GetDataAsync(new GetDataCommandParameters(request.RequestId, DataType.Request) { CollectorId = collector })).Bytes.Value
            : null;
        string headers = string.Join("\n", request.Headers.Select(header => $"{header.Name}: {header.Value.Value}"));
        lock (file) file.WriteLine($"{request.Method} {request.Url}\n{headers}\n\n{body}\n");
    }

    private static string Unfinished(ICollection<(string Url, string Step)> handlers) =>
        handlers.Count == 0 ? "no handler was unfinished" : $"{handlers.Count} handlers unfinished: " + string.Join("; ", handlers.GroupBy(handler => handler.Step).Select(step => $"{step.Count()} {step.Key}, such as {string.Join(", ", step.Take(5).Select(handler => handler.Url))}"));

    private static StreamWriter TemporaryFile() =>
        new(new FileStream(Path.GetTempFileName(), FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.DeleteOnClose));

    // Waits until every handler called so far has returned and none has been called for a second.
    private static async Task WaitForHandlersAsync(Func<int> called, Func<int> done)
    {
        Stopwatch total = Stopwatch.StartNew();
        Stopwatch quiet = Stopwatch.StartNew();
        int last = -1;
        while (quiet.Elapsed < TimeSpan.FromSeconds(1))
        {
            if (total.Elapsed > TimeSpan.FromSeconds(240)) Assert.Fail($"handlers still running after 240 s: {done()} of {called()} returned");
            int count = called();
            if (count != last || done() < count)
            {
                last = count;
                quiet.Restart();
            }
            await Task.Delay(50);
        }
    }
}
