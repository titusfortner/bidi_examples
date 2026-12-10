using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;
using OpenQA.Selenium.BiDi.Network;

namespace Selenium.Benchmark;

// Classic navigation and scripts hang in Chrome while a request is intercepted (SeleniumHQ/selenium#17373),
// so every test here navigates and reads the page through the BiDi browsing context.
// No Predicate test: a BiDi intercept takes only URL patterns, so matching in the client is the Universal test.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class MockTest : DriverTest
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

    // Waits for the list and returns when the fruits response reached the page, on the page's clock: the list may already
    // be there when this runs, so the time it is first seen would measure the test, not the stub.
    private const string ReadFruits = """
        async () => {
            const delivered = () => performance.getEntriesByName('https://demo.playwright.dev/api-mocking/api/v1/fruits')[0];
            for (let tries = 0; tries < 200 && (document.querySelectorAll('li').length === 0 || !delivered()); tries++) {
                await new Promise(resolve => setTimeout(resolve, 50));
            }
            return JSON.stringify({
                fruits: [...document.querySelectorAll('li')].map(item => item.textContent),
                delivered: delivered() ? performance.timeOrigin + delivered().responseEnd : null,
            });
        }
        """;

    private const string Fruits = "https://demo.playwright.dev/api-mocking/api/v1/fruits";

    private const string Stub = """[{"name":"Benchmark Fruit","id":1}]""";

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Narrow(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent], new() { UrlPatterns = [Fruits] });
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                {
                    StatusCode = 200,
                    Headers = [new Header("Content-Type", "application/json")],
                    Body = Stub
                });
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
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
        var shown = JsonSerializer.Deserialize<Shown>((await context.Script.CallFunctionAsync<string>(ReadFruits, awaitPromise: true))!, JsonSerializerOptions.Web)!;

        CollectionAssert.Contains(shown.Fruits, "Benchmark Fruit");
        Assert.IsNotNull(shown.Delivered);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, shown.Delivered, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await bidi.Network.AddInterceptAsync([InterceptPhase.BeforeRequestSent]);
        await using var handler = await bidi.Network.BeforeRequestSent.SubscribeAsync(async e =>
        {
            log.Enqueue((e.Request.Method, e.Request.Url, null, e.IsBlocked, e.Timestamp.ToUnixTimeMilliseconds()));
            if (!e.IsBlocked) return;
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (e.Request.Url == Fruits)
                    await bidi.Network.ProvideResponseAsync(e.Request.Request, new()
                    {
                        StatusCode = 200,
                        Headers = [new Header("Content-Type", "application/json")],
                        Body = Stub
                    });
                else
                    await bidi.Network.ContinueRequestAsync(e.Request.Request);
                holds.Enqueue((e.Timestamp.ToUnixTimeMilliseconds(), Stopwatch.GetElapsedTime(start)));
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
        var shown = JsonSerializer.Deserialize<Shown>((await context.Script.CallFunctionAsync<string>(ReadFruits, awaitPromise: true))!, JsonSerializerOptions.Web)!;

        CollectionAssert.Contains(shown.Fruits, "Benchmark Fruit");
        Assert.IsNotNull(shown.Delivered);
        BenchmarkRow.Append(TestContext, site, page!, log, holds, shown.Delivered, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private sealed record Shown(string[] Fruits, double? Delivered);
}
