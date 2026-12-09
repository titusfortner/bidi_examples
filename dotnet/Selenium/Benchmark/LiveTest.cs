using System.Collections.Concurrent;
using System.Diagnostics;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Request-phase handlers on live sites: Observe and Intercept log each request with its body, Process adds 20 ms of awaited
// work to Intercept, ObserveWithoutBodies, ObserveWithoutCollector and CollectOnly take Observe apart, and MockImages answers every request to NBC News's image host, filtered by hostname, with one small image. Each scenario runs only on the site that shows its cost. Compare with LogTest.Baseline.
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

    private static readonly string[] ImageHosts = ["media-cldnry.s-nbcnews.com"];

    private static readonly byte[] Image = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "logo.svg"));

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task Observe(string site) => LogRequestsAsync(site, intercept: false, processing: TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task ObserveWithoutBodies(string site) => LogRequestsAsync(site, intercept: false, processing: TimeSpan.Zero, readBodies: false);

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task ObserveWithoutCollector(string site) => LogRequestsAsync(site, intercept: false, processing: TimeSpan.Zero, collect: false, readBodies: false);

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task CollectOnly(string site) => LogRequestsAsync(site, intercept: false, processing: TimeSpan.Zero, subscribe: false);

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task Intercept(string site) => LogRequestsAsync(site, intercept: true, processing: TimeSpan.Zero);

    [TestMethod]
    [DataRow("https://github.com/SeleniumHQ/selenium")]
    [DataRow("https://www.nbcnews.com/")]
    public Task Process(string site) => LogRequestsAsync(site, intercept: true, processing: TimeSpan.FromMilliseconds(20));

    [TestMethod]
    [DataRow("https://www.nbcnews.com/")]
    public Task MockImages(string site) => LogRequestsAsync(site, intercept: true, processing: TimeSpan.Zero, mockHosts: ImageHosts);

    private async Task LogRequestsAsync(string site, bool intercept, TimeSpan processing, string[]? mockHosts = null, bool subscribe = true, bool collect = true, bool readBodies = true)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var unfinished = new ConcurrentDictionary<int, (string Url, string Step)>();
        var called = 0;
        var done = 0;
        await using var file = TemporaryFile();
        var collector = collect ? await bidi.Network.AddDataCollectorAsync([DataType.Request], 10_000_000) : null;
        if (intercept) await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = mockHosts is null ? null : [.. mockHosts.Select(host => new PatternUrlPattern { Hostname = host })] });
        await using var handler = !subscribe ? null : await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            if (mockHosts is not null && !e.IsBlocked) return;
            var key = Interlocked.Increment(ref called);
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                unfinished[key] = (e.Request.Url, "logging");
                try
                {
                    var body = readBodies && e.Request.BodySize > 0
                        ? await bidi.Network.GetDataAsync(DataType.Request, e.Request.Request, new() { Collector = collector!.Collector }) switch
                        {
                            StringBytesValue text => text.Value,
                            Base64BytesValue bytes => Convert.ToBase64String(bytes.Value.Span),
                            _ => null,
                        }
                        : null;
                    var headers = string.Join("\n", e.Request.Headers.Select(header => $"{header.Name}: {(header.Value is StringBytesValue text ? text.Value : "(binary)")}"));
                    lock (file) file.WriteLine($"{e.Request.Method} {e.Request.Url}\n{headers}\n\n{body}\n");
                }
                catch (Exception exception)
                {
                    errors.Enqueue(exception);
                }
                unfinished[key] = (e.Request.Url, "processing");
                if (processing > TimeSpan.Zero) await Task.Delay(processing);
                if (e.IsBlocked)
                {
                    unfinished[key] = (e.Request.Url, "continuing");
                    if (mockHosts is null)
                        await bidi.Network.ContinueRequestAsync(e.Request.Request);
                    else
                        await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                        {
                            StatusCode = 200,
                            Headers = [new Header("Content-Type", "image/svg+xml")],
                            Body = Image
                        });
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
                unfinished.TryRemove(key, out _);
                Interlocked.Increment(ref done);
            }
        });

        try
        {
            await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"navigation failed; {Unfinished(unfinished.Values)}", exception);
        }
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        await WaitForHandlersAsync(() => Volatile.Read(ref called), () => Volatile.Read(ref done));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        if (mockHosts is not null) Assert.IsTrue(holds.Any(), $"no request to {string.Join(" or ", mockHosts)} was intercepted; in the page's list: {mockHosts.Any(host => page!.Contains($"//{host}/"))}");
        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page!);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, last, handled: finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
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
