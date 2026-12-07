using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DramaturgeExamples.Benchmark;

// No Observe test: Page has no request event and NetworkTrafficMonitor has no per-request callback.
// No RequestAndResponse test: Dramaturge has no response-phase interception.
[TestClass]
[BenchmarkOnly]
public class WorkTest : NewBrowserPageTest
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
    public async Task Intercept(string site, string work)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<(string Url, double? Started, double Finished)> finished = new();
        ConcurrentQueue<Exception> errors = new();
        int done = 0;
        await using StreamWriter file = TemporaryFile();
        await Page.RouteAsync(_ => true, async route =>
        {
            double started = route.Request.Timings.TimeOrigin;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, started));
            long start = Stopwatch.GetTimestamp();
            try
            {
                // EvaluateAsync does not return while the document request is held; frames are skipped too, as Playwright skips every document.
                await DoAsync(work, file, route.Request.Url, route.Request.Destination is "document" or "iframe" or "frame" ? null : () => Page.EvaluateAsync<string>("() => document.title"));
                await route.ContinueAsync();
                holds.Enqueue((started, Stopwatch.GetElapsedTime(start)));
                finished.Enqueue((route.Request.Url, started, Now()));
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
        BenchmarkRow.Append(TestContext, site, page, log, holds, last, work, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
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
                Match timed = Regex.Match(work, @"^(awaited|computing)-(\d+)(ms|s)$");
                if (!timed.Success) break;
                TimeSpan duration = TimeSpan.FromMilliseconds(int.Parse(timed.Groups[2].Value) * (timed.Groups[3].Value == "s" ? 1000 : 1));
                if (timed.Groups[1].Value == "awaited")
                {
                    await Task.Delay(duration);
                    break;
                }
                for (long until = Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency); Stopwatch.GetTimestamp() < until;)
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
