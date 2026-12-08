using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates, reads the page and runs its command through the BiDi browsing context.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class WorkTest : DriverTest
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
    [DataRow("https://en.wikipedia.org/wiki/Moon", "blocking")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "awaited")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "command")]
    [DataRow("https://www.foxnews.com/", "blocking")]
    [DataRow("https://www.foxnews.com/", "awaited")]
    [DataRow("https://www.foxnews.com/", "command")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "blocking")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "awaited")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "command")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/200", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "awaited-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/200", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "computing-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10?data=200", "awaited-20ms")]
    public async Task Observe(string site, string work)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var done = 0;
        await using var file = TemporaryFile();
        await using var handler = await bidi.Network.ResponseCompleted.SubscribeAsync(async e =>
        {
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null, started));
            try
            {
                await DoAsync(work, file, e.Request.Url, () => context.Script.EvaluateAsync<string>("document.title", awaitPromise: false));
                finished.Enqueue((e.Request.Url, started, Now()));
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
        await WaitForHandlersAsync(() => log.Count, () => Volatile.Read(ref done));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page!);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page!, log, [], last, work, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "blocking")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "awaited")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "command")]
    [DataRow("https://www.foxnews.com/", "blocking")]
    [DataRow("https://www.foxnews.com/", "awaited")]
    [DataRow("https://www.foxnews.com/", "command")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "blocking")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "awaited")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "command")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/200", "awaited-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "awaited-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/200", "computing-20ms")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/50", "computing-1s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "computing-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10?data=200", "awaited-20ms")]
    public async Task Intercept(string site, string work)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var done = 0;
        await using var file = TemporaryFile();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (!e.IsBlocked) return;
                // script.evaluate does not return while the document request is held; frames are skipped too, as Playwright skips every document.
                await DoAsync(work, file, e.Request.Url, e.Request.Destination is "document" or "iframe" or "frame" ? null : () => context.Script.EvaluateAsync<string>("document.title", awaitPromise: false));
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                finished.Enqueue((e.Request.Url, started, Now()));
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
        await WaitForHandlersAsync(() => log.Count, () => Volatile.Read(ref done));
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

        var beforeLoad = BenchmarkRow.StartedBeforeLoad(page!);
        var last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, last, work, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "none")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "awaited-20ms")]
    [DataRow("https://en.wikipedia.org/wiki/Moon", "awaited-100ms")]
    [DataRow("https://www.foxnews.com/", "none")]
    [DataRow("https://www.foxnews.com/", "awaited-20ms")]
    [DataRow("https://www.foxnews.com/", "awaited-100ms")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "none")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "awaited-20ms")]
    [DataRow("https://github.com/SeleniumHQ/selenium", "awaited-100ms")]
    public async Task RequestAndResponse(string site, string work)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var finished = new ConcurrentQueue<(string Url, double? Started, double Finished)>();
        var errors = new ConcurrentQueue<Exception>();
        var requested = new ConcurrentDictionary<string, double>();
        var called = 0;
        var done = 0;
        await using var file = TemporaryFile();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent, InterceptPhase.ResponseStarted]);
        await using var requests = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            Interlocked.Increment(ref called);
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            requested[e.Request.Request.Id] = started;
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, started));
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (!e.IsBlocked) return;
                await DoAsync(work, file, e.Request.Url, null);
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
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
        await using var responses = await bidi.Network.ResponseStarted.SubscribeAsync(async e =>
        {
            Interlocked.Increment(ref called);
            double started = e.Timestamp.ToUnixTimeMilliseconds();
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (!e.IsBlocked) return;
                await DoAsync(work, file, e.Request.Url, null);
                // Chrome rejects continuing a response without a reason phrase, and HTTP/2 responses carry none;
                // it also rejects the status -1 it reports for some responses (fonts, iframes), so those keep their own.
                if (e.Response.Status < 0) await bidi.Network.ContinueResponseAsync(e.Request.Request);
                else await bidi.Network.ContinueResponseAsync(e.Request.Request, new() { StatusCode = e.Response.Status, ReasonPhrase = string.IsNullOrEmpty(e.Response.StatusText) ? "OK" : e.Response.StatusText });
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                finished.Enqueue((e.Request.Url, requested.TryGetValue(e.Request.Request.Id, out var sent) ? sent : null, Now()));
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
        BenchmarkRow.Append(TestContext, site, page!, log, holds, last, work, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private static async Task DoAsync(string work, StreamWriter file, string url, Func<Task>? command)
    {
        switch (work)
        {
            case "blocking":
                lock (file)
                {
                    file.WriteLine(url);
                    file.Flush();
                }
                Thread.Sleep(20);
                break;
            case "awaited":
                await Task.Delay(20);
                break;
            case "command" when command is not null:
                await command();
                break;
            default:
                var timed = Regex.Match(work, @"^(awaited|computing)-(\d+)(ms|s)$");
                if (!timed.Success) break;
                var duration = TimeSpan.FromMilliseconds(int.Parse(timed.Groups[2].Value) * (timed.Groups[3].Value == "s" ? 1000 : 1));
                if (timed.Groups[1].Value == "awaited")
                {
                    await Task.Delay(duration);
                    break;
                }
                for (var until = Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency); Stopwatch.GetTimestamp() < until;)
                {
                }
                break;
        }
    }

    private static StreamWriter TemporaryFile() =>
        new(new FileStream(Path.GetTempFileName(), FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.DeleteOnClose));

    private static double Now() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;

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
