using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, Process adds 20 ms of
// awaited work to Intercept, and Mock stubs one endpoint the page requests while loading. Compare with LogTest.Baseline.
// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates and reads the page through the BiDi browsing context.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class LiveTest : DriverTest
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
    public Task Observe(string site) => LogRequestsAsync(site, intercept: false, processing: TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Intercept(string site) => LogRequestsAsync(site, intercept: true, processing: TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public Task Process(string site) => LogRequestsAsync(site, intercept: true, processing: TimeSpan.FromMilliseconds(20));

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon")]
    [DataRow("https://www.foxnews.com/")]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    public async Task Mock(string site)
    {
        var mock = Mocks[site];
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = [mock.Url] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            if (!e.IsBlocked) return;
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, null, true, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    ReasonPhrase = "OK",
                    Headers = [new Header("Content-Type", mock.ContentType)],
                    Body = mock.Body
                });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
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

        Assert.IsTrue(holds.Any(), $"{mock.Url} was not mocked");
        BenchmarkRow.Append(TestContext, site, page!, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private async Task LogRequestsAsync(string site, bool intercept, TimeSpan processing)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var called = 0;
        var done = 0;
        await using var file = TemporaryFile();
        var collector = await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000);
        if (intercept) await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            Interlocked.Increment(ref called);
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                var body = e.Request.BodySize > 0 ? (string)await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector.Collector }) : null;
                var headers = string.Join("\n", e.Request.Headers.Select(header => $"{header.Name}: {(header.Value is StringBytesValue text ? text.Value : "(binary)")}"));
                lock (file) file.WriteLine($"{e.Request.Method} {e.Request.Url}\n{headers}\n\n{body}\n");
                if (processing > TimeSpan.Zero) await Task.Delay(processing);
                if (e.IsBlocked)
                {
                    await bidi.Network.ContinueRequestAsync(e.Request.Request);
                    holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                }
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
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => Volatile.Read(ref called), () => Volatile.Read(ref done));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page!);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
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
