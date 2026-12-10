using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace DramaturgeExamples.Benchmark;

// Aborted: the handler continues a request 500 ms after the page aborted it. Closed: the browser is closed while a handler is
// still holding a request; navigated_ms and next_command_ms are when closing started and returned.
// No Unwaited test and no observer in Throws: Page has no per-request observer, and the traffic monitor has no callback.
// Throws: a handler throws for one request without continuing it; what became of the load and where the exception surfaced go to .throws.jsonl.
[TestClass]
[BenchmarkOnly]
public class ReliabilityTest : NewBrowserPageTest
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
    [DataRow("http://127.0.0.1:8740/control/abort", "/control/abort/fetch")]
    [DataRow("http://127.0.0.1:8740/control/pending", "/control/pending/slow")]
    public async Task Aborted(string site, string slow) => await HoldAsync(site, slow, TimeSpan.FromMilliseconds(500), close: false);

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/pending", "/control/pending/slow")]
    public async Task Closed(string site, string slow) => await HoldAsync(site, slow, TimeSpan.FromSeconds(3), close: true);

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "intercept")]
    public async Task Throws(string site, string mode)
    {
        int calls = 0, afterThrow = 0, continuedAfterThrow = 0, thrown = 0;
        await Page.RouteAsync(_ => true, async route =>
        {
            Interlocked.Increment(ref calls);
            bool after = Volatile.Read(ref thrown) == 1;
            if (after) Interlocked.Increment(ref afterThrow);
            if (route.Request.Url.EndsWith(Throwing))
            {
                Volatile.Write(ref thrown, 1);
                throw new InvalidOperationException("the handler failed for " + Throwing);
            }
            await route.ContinueAsync();
            if (after) Interlocked.Increment(ref continuedAfterThrow);
        });

        Dictionary<string, string?> reached = new();
        reached["navigation"] = await Attempt(() => Page.NavigateAsync(site, timeout: TimeSpan.FromSeconds(10)));
        reached["next_command"] = await Attempt(() => Page.EvaluateAsync<string>("() => document.title").WaitAsync(TimeSpan.FromSeconds(10)));
        string? page = null;
        reached["read_page"] = await Attempt(async () => page = await Page.EvaluateAsync<string>(ReadPage).WaitAsync(TimeSpan.FromSeconds(5)));
        reached["unroute"] = await Attempt(() => Page.UnrouteAllAsync());
        reached["close"] = await Attempt(StopBrowserAsync);

        RecordThrows(mode, calls, afterThrow, continuedAfterThrow, page, reached);
    }
    private const string Throwing = "/control/burst/10/3.js";

    // One JSON line per load beside the rows, for a handler that throws for one request: the load may never finish, so there is no row.
    private void RecordThrows(string mode, int calls, int afterThrow, int continuedAfterThrow, string? page, IReadOnlyDictionary<string, string?> reached)
    {
        if (Environment.GetEnvironmentVariable("BENCHMARK") is not { } rows) return;
        List<string?>? scripts = page is null ? null : JsonNode.Parse(page)!["requests"]!.AsArray().Select(entry => (string?)entry!["url"]).Where(url => url!.EndsWith(".js")).ToList();
        JsonObject record = new JsonObject
        {
            ["run"] = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            ["round"] = Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            ["library"] = "Dramaturge",
            ["launch"] = BenchmarkRow.Launch,
            ["user_context"] = BenchmarkRow.UserContext,
            ["mode"] = mode,
            ["load_event"] = page is not null,
            ["handler_calls"] = calls,
            ["calls_after_throw"] = afterThrow,
            ["continued_after_throw"] = continuedAfterThrow,
            ["scripts_loaded"] = scripts?.Count,
            ["thrown_request_loaded"] = scripts?.Any(url => url!.EndsWith(Throwing)),
            ["exceptions"] = new JsonObject([.. reached.Select(entry => KeyValuePair.Create(entry.Key, (JsonNode?)entry.Value))]),
        };
        lock (typeof(BenchmarkRow)) File.AppendAllText(Path.ChangeExtension(rows, ".throws.jsonl"), record.ToJsonString() + "\n");
    }

    private static async Task<string?> Attempt(Func<Task> step)
    {
        try
        {
            await step();
            return null;
        }
        catch (Exception exception)
        {
            return $"{exception.GetType().Name}: {exception.Message}".ReplaceLineEndings(" / ");
        }
    }

    private async Task HoldAsync(string site, string slow, TimeSpan hold, bool close)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        TaskCompletionSource held = new();
        TaskCompletionSource<double> returned = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            bool isSlow = route.Request.Url.EndsWith(slow);
            long start = Stopwatch.GetTimestamp();
            try
            {
                if (isSlow)
                {
                    held.TrySetResult();
                    await Task.Delay(hold);
                }
                await route.ContinueAsync();
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            finally
            {
                if (isSlow) returned.TrySetResult(BenchmarkRow.Now());
            }
        });

        await Page.NavigateAsync(site);
        string page = await Page.EvaluateAsync<string>(ReadPage);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));
        double? closing = null, closed = null;
        if (close)
        {
            closing = BenchmarkRow.Now();
            await StopBrowserAsync();
            closed = BenchmarkRow.Now();
        }
        double? finished = null;
        try
        {
            finished = await returned.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch (TimeoutException)
        {
            errors.Enqueue(new TimeoutException($"the handler holding {slow} had not returned 15 s later"));
        }

        BenchmarkRow.Append(TestContext, site, page, log, holds, finished, navigated: closing, nextCommand: closed, errors: errors);
    }
}
