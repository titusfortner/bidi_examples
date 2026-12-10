using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Aborted: the handler continues a request 500 ms after the page aborted it. Closed: the browser is closed while a handler is
// still holding a request; navigated_ms and next_command_ms are when closing started and returned. Unwaited: the test ends the
// session right after the load while slow observers are still running, and writes what became of each call to .closing.jsonl.
// Throws: a handler throws for one request without continuing it; what became of the load and where the exception surfaced go to .throws.jsonl.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class ReliabilityTest : DriverTest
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
        var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var entered = new ConcurrentQueue<(string Url, double Entered)>();
        var calls = new ConcurrentQueue<(string Url, double Entered, double Returned)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.ResponseCompleted.SubscribeAsync(async e =>
        {
            var start = BenchmarkRow.Now();
            entered.Enqueue((e.Request.Url, start));
            log.Enqueue((e.Request.Method, e.Request.Url, (int)e.Response.Status, null, e.Timestamp.ToUnixTimeMilliseconds()));
            try
            {
                if (blocking) Thread.Sleep(duration);
                else await Task.Delay(duration);
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
            calls.Enqueue((e.Request.Url, start, BenchmarkRow.Now()));
        });

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var navigated = BenchmarkRow.Now();
        await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
        var nextCommand = BenchmarkRow.Now();
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);
        var disposing = BenchmarkRow.Now();
        try
        {
            await bidi.DisposeAsync();
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }
        var disposed = BenchmarkRow.Now();
        try
        {
            QuitDriver();
            Driver = null!;
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }
        var quit = BenchmarkRow.Now();
        await WaitForStragglersAsync(() => entered.Count + calls.Count, duration);

        RecordClosing(site, work, page!, calls, entered, (disposing, disposed), (disposed, quit), errors);
        BenchmarkRow.Append(TestContext, site, page!, log, [], calls.Max(call => (double?)call.Returned), work, [.. calls.Select(call => (call.Url, (double?)call.Entered, call.Returned))],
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
            ["library"] = "Selenium",
            ["user_context"] = BenchmarkRow.UserContext,
            ["test"] = TestContext.TestName,
            ["site"] = site,
            ["work"] = work,
            ["responses_in_page"] = expected,
            ["entered"] = entered.Count,
            ["entered_before_close"] = entered.Count(call => call.Entered < first.Start),
            ["returned_before_close"] = calls.Count(call => call.Returned < first.Start),
            ["returned_during_dispose"] = calls.Count(call => call.Returned >= first.Start && call.Returned < first.End),
            ["returned_during_quit"] = calls.Count(call => call.Returned >= second.Start && call.Returned < second.End),
            ["returned_after_close"] = calls.Count(call => call.Returned >= second.End),
            ["never_entered"] = Math.Max(0, expected - entered.Count),
            ["dispose_ms"] = Math.Round(first.End - first.Start, 1),
            ["quit_ms"] = Math.Round(second.End - second.Start, 1),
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
        var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        int calls = 0, afterThrow = 0, continuedAfterThrow = 0, thrown = 0;
        IAsyncDisposable subscription;
        if (mode == "intercept")
        {
            await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
            subscription = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
            {
                Interlocked.Increment(ref calls);
                var after = Volatile.Read(ref thrown) == 1;
                if (after) Interlocked.Increment(ref afterThrow);
                if (!e.IsBlocked) return;
                if (e.Request.Url.EndsWith(Throwing))
                {
                    Volatile.Write(ref thrown, 1);
                    throw new InvalidOperationException("the handler failed for " + Throwing);
                }
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                if (after) Interlocked.Increment(ref continuedAfterThrow);
            });
        }
        else
        {
            subscription = await bidi.Network.ResponseCompleted.SubscribeAsync(e =>
            {
                Interlocked.Increment(ref calls);
                if (Volatile.Read(ref thrown) == 1) Interlocked.Increment(ref afterThrow);
                if (!e.Request.Url.EndsWith(Throwing)) return;
                Volatile.Write(ref thrown, 1);
                throw new InvalidOperationException("the handler failed for " + Throwing);
            });
        }

        var reached = new Dictionary<string, string?>();
        reached["navigation"] = await Attempt(() => context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token));
        reached["next_command"] = await Attempt(() => context.Script.EvaluateAsync<string>("document.title", awaitPromise: false, cancellationToken: new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token));
        string? page = null;
        reached["read_page"] = await Attempt(async () => page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true, cancellationToken: new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token));
        reached["dispose_subscription"] = await Attempt(async () => await subscription.DisposeAsync());
        reached["dispose_connection"] = await Attempt(async () => await bidi.DisposeAsync());
        reached["quit"] = await Attempt(() =>
        {
            QuitDriver();
            Driver = null!;
            return Task.CompletedTask;
        });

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
            ["library"] = "Selenium",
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
        var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        var held = new TaskCompletionSource();
        var returned = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var isSlow = e.Request.Url.EndsWith(slow);
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (isSlow)
                {
                    held.TrySetResult();
                    await Task.Delay(hold);
                }
                await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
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

        await context.NavigateAsync(site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
        var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);
        await held.Task.WaitAsync(TimeSpan.FromSeconds(10));
        double? closing = null, closed = null;
        if (close)
        {
            closing = BenchmarkRow.Now();
            QuitDriver();
            Driver = null!;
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
        try
        {
            await handler.DisposeAsync();
            await bidi.DisposeAsync();
        }
        catch (Exception exception)
        {
            errors.Enqueue(exception);
        }

        BenchmarkRow.Append(TestContext, site, page!, log, holds, finished, navigated: closing, nextCommand: closed, errors: errors);
    }
}
