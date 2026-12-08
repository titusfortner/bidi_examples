using System.Collections.Concurrent;
using System.Diagnostics;
using WebDriverBiDi;
using WebDriverBiDi.Network;
using WebDriverBiDi.Session;

namespace DramaturgeExamples.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, Process adds 20 ms of
// awaited work to Intercept, and Mock stubs one endpoint the page requests while loading. Compare with LogTest.Baseline.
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

    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" width="1" height="1"/>""";

    private static readonly Dictionary<string, (string Url, string ContentType, string Body)> Mocks = new()
    {
        ["https://en.wikipedia.org/wiki/Moon"] = ("https://en.wikipedia.org/static/images/icons/enwiki-25.svg", "image/svg+xml", Svg),
        ["https://www.foxnews.com/"] = ("https://prod-hp.foxnews.com/published/engagement/data.json", "application/json", "{}"),
        ["https://github.com/SeleniumHQ/selenium"] = ("https://github.com/SeleniumHQ/selenium/actions/workflows/ci.yml/badge.svg?event=push", "image/svg+xml", Svg),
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
    public async Task Mock(string site)
    {
        (string Url, string ContentType, string Body) mock = Mocks[site];
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(request => request.Url == mock.Url, async route =>
        {
            double started = route.Request.Timings.TimeOrigin;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.FulfillAsync(200, mock.Body, new Dictionary<string, string> { ["Content-Type"] = mock.ContentType });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }, filter: new UrlPatternString(mock.Url));

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

        Assert.IsTrue(holds.Any(), $"{mock.Url} was not mocked");
        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private async Task InterceptAsync(string site, TimeSpan processing)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<(string Url, double? Started, double Finished)> finished = new();
        ConcurrentQueue<Exception> errors = new();
        int done = 0;
        await using StreamWriter file = TemporaryFile();
        string collector = await AddCollectorAsync();
        await Page.RouteAsync(_ => true, async route =>
        {
            double started = route.Request.Timings.TimeOrigin;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            long start = Stopwatch.GetTimestamp();
            try
            {
                await WriteAsync(file, route.Request, collector);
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

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => log.Count, () => Volatile.Read(ref done));
        string page = await Page.EvaluateAsync<string>(ReadPage);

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
