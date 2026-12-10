using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Playwright.Benchmark;

// Aborted: the handler continues a request 500 ms after the page aborted it. Closed: the browser is closed while a handler is
// still holding a request; navigated_ms and next_command_ms are when closing started and returned. Unwaited: the test ends the
// session right after the load while slow observers are still running, and writes what became of each call to .closing.jsonl.
// Throws: a handler throws for one request without continuing it; what became of the load and where the exception surfaced go to .throws.jsonl.
[TestClass]
[BenchmarkOnly]
public class ReliabilityTest : BrowserTest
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
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "blocking-5s")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "awaited-10s")]
    public async Task Unwaited(string site, string work)
    {
        var duration = TimeSpan.FromSeconds(int.Parse(work.Split('-')[1].TrimEnd('s')));
        var blocking = work.StartsWith("blocking");
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var entered = new ConcurrentQueue<(string Url, double Entered)>();
        var calls = new ConcurrentQueue<(string Url, double Entered, double Returned)>();
        var errors = new ConcurrentQueue<Exception>();
        Page.Response += async (_, response) =>
        {
            var start = BenchmarkRow.Now();
            entered.Enqueue((response.Url, start));
            log.Enqueue((response.Request.Method, response.Url, response.Status, null, null));
            try
            {
                if (blocking) Thread.Sleep(duration);
                else await Task.Delay(duration);
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            calls.Enqueue((response.Url, start, BenchmarkRow.Now()));
        };

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);
        var closingContext = BenchmarkRow.Now();
        try
        {
            await Context.CloseAsync();
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }
        var closedContext = BenchmarkRow.Now();
        try
        {
            await Browser.CloseAsync();
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }
        var closedBrowser = BenchmarkRow.Now();
        await WaitForStragglersAsync(() => entered.Count + calls.Count, duration);

        RecordClosing(site, work, page, calls, entered, (closingContext, closedContext), (closedContext, closedBrowser), errors);
        BenchmarkRow.Append(TestContext, site, page, log, [], calls.Max(call => (double?)call.Returned), work, [.. calls.Select(call => (call.Url, (double?)call.Entered, call.Returned))],
            navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    // One JSON line per load beside the rows: what became of each observer call relative to the two closing calls.
    private void RecordClosing(string site, string work, string page, IReadOnlyCollection<(string Url, double Entered, double Returned)> calls,
        IReadOnlyCollection<(string Url, double Entered)> entered, (double Start, double End) first, (double Start, double End) second, IEnumerable<Exception> errors)
    {
        if (Environment.GetEnvironmentVariable("BENCHMARK") is not { } rows) return;
        var expected = JsonNode.Parse(page)!["requests"]!.AsArray().Count;
        var record = new JsonObject
        {
            ["run"] = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            ["round"] = Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            ["library"] = "Playwright",
            ["user_context"] = BenchmarkRow.UserContext,
            ["test"] = TestContext.TestName,
            ["site"] = site,
            ["work"] = work,
            ["responses_in_page"] = expected,
            ["entered"] = entered.Count,
            ["entered_before_close"] = entered.Count(call => call.Entered < first.Start),
            ["returned_before_close"] = calls.Count(call => call.Returned < first.Start),
            ["returned_during_context_close"] = calls.Count(call => call.Returned >= first.Start && call.Returned < first.End),
            ["returned_during_browser_close"] = calls.Count(call => call.Returned >= second.Start && call.Returned < second.End),
            ["returned_after_close"] = calls.Count(call => call.Returned >= second.End),
            ["never_entered"] = Math.Max(0, expected - entered.Count),
            ["context_close_ms"] = Math.Round(first.End - first.Start, 1),
            ["browser_close_ms"] = Math.Round(second.End - second.Start, 1),
            ["errors"] = new JsonArray([.. errors.Select(error => (JsonNode)$"{error.GetType().Name}: {error.Message}".ReplaceLineEndings(" / "))]),
        };
        lock (typeof(BenchmarkRow)) File.AppendAllText(Path.ChangeExtension(rows, ".closing.jsonl"), record.ToJsonString() + "\n");
    }

    // After closing, waits for observer calls still to come until none has entered or returned for twice the work's duration.
    private static async Task WaitForStragglersAsync(Func<int> activity, TimeSpan work)
    {
        var quiet = Stopwatch.StartNew();
        for (var last = activity(); quiet.Elapsed < work * 2; await Task.Delay(100))
        {
            if (activity() == last) continue;
            last = activity();
            quiet.Restart();
        }
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "intercept")]
    [DataRow("http://127.0.0.1:8740/control/burst/10", "observe")]
    public async Task Throws(string site, string mode)
    {
        int calls = 0, afterThrow = 0, continuedAfterThrow = 0, thrown = 0;
        if (mode == "intercept")
        {
            await Page.RouteAsync("**/*", async route =>
            {
                Interlocked.Increment(ref calls);
                var after = Volatile.Read(ref thrown) == 1;
                if (after) Interlocked.Increment(ref afterThrow);
                if (route.Request.Url.EndsWith(Throwing))
                {
                    Volatile.Write(ref thrown, 1);
                    throw new InvalidOperationException("the handler failed for " + Throwing);
                }
                await route.ContinueAsync();
                if (after) Interlocked.Increment(ref continuedAfterThrow);
            });
        }
        else
        {
            Page.Response += (_, response) =>
            {
                Interlocked.Increment(ref calls);
                if (Volatile.Read(ref thrown) == 1) Interlocked.Increment(ref afterThrow);
                if (!response.Url.EndsWith(Throwing)) return;
                Volatile.Write(ref thrown, 1);
                throw new InvalidOperationException("the handler failed for " + Throwing);
            };
        }

        var reached = new Dictionary<string, string?>();
        reached["navigation"] = await Attempt(() => Page.GotoAsync(site, new() { Timeout = 10_000 }));
        reached["next_command"] = await Attempt(() => Page.EvaluateAsync<string>("() => document.title").WaitAsync(TimeSpan.FromSeconds(10)));
        string? page = null;
        reached["read_page"] = await Attempt(async () => page = await Page.EvaluateAsync<string>(ReadPage).WaitAsync(TimeSpan.FromSeconds(5)));
        reached["unroute"] = await Attempt(() => Page.UnrouteAllAsync());
        reached["close_context"] = await Attempt(() => Context.CloseAsync());
        reached["close_browser"] = await Attempt(() => Browser.CloseAsync());

        RecordThrows(mode, calls, afterThrow, continuedAfterThrow, page, reached);
    }
    private const string Throwing = "/control/burst/10/3.js";

    // One JSON line per load beside the rows, for a handler that throws for one request: the load may never finish, so there is no row.
    private void RecordThrows(string mode, int calls, int afterThrow, int continuedAfterThrow, string? page, IReadOnlyDictionary<string, string?> reached)
    {
        if (Environment.GetEnvironmentVariable("BENCHMARK") is not { } rows) return;
        var scripts = page is null ? null : JsonNode.Parse(page)!["requests"]!.AsArray().Select(entry => (string?)entry!["url"]).Where(url => url!.EndsWith(".js")).ToList();
        var record = new JsonObject
        {
            ["run"] = Environment.GetEnvironmentVariable("BENCHMARK_RUN") ?? "manual",
            ["round"] = Environment.GetEnvironmentVariable("BENCHMARK_ROUND") ?? "",
            ["library"] = "Playwright",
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
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        var held = new TaskCompletionSource();
        var returned = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Page.RouteAsync("**/*", async route =>
        {
            var received = BenchmarkRow.Now();
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var isSlow = route.Request.Url.EndsWith(slow);
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (isSlow)
                {
                    held.TrySetResult();
                    await Task.Delay(hold);
                }
                await route.ContinueAsync();
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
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

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));
        double? closing = null, closed = null;
        if (close)
        {
            closing = BenchmarkRow.Now();
            await Browser.CloseAsync();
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
