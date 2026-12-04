using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class MockTest : BrowserTest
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
                requests: [timing, ...performance.getEntriesByType('resource')].map(entry => ({ url: entry.name, startTime: entry.startTime, initiator: entry.initiatorType, status: entry.responseStatus })),
            });
        }
        """;

    private const string ReadFruits = """
        async () => {
            for (let tries = 0; tries < 200 && document.querySelectorAll('li').length === 0; tries++) {
                await new Promise(resolve => setTimeout(resolve, 50));
            }
            return JSON.stringify([...document.querySelectorAll('li')].map(item => item.textContent));
        }
        """;

    private const string Fruits = "https://demo.playwright.dev/api-mocking/api/v1/fruits";

    private const string Stub = """[{"name":"Benchmark Fruit","id":1}]""";

    private static readonly RouteFulfillOptions StubResponse = new()
    {
        Status = 200,
        Headers = new Dictionary<string, string> { ["Content-Type"] = "application/json" },
        Body = Stub,
    };

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Narrow(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync(Fruits, async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var start = Stopwatch.GetTimestamp();
            try
            {
                await route.FulfillAsync(StubResponse);
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);
        var fruits = JsonSerializer.Deserialize<string[]>(await Page.EvaluateAsync<string>(ReadFruits))!;

        Assert.IsEmpty(errors);
        CollectionAssert.Contains(fruits, "Benchmark Fruit");
        BenchmarkRow.Append(TestContext, site, page, log, holds);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        await Page.RouteAsync("**/*", async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var start = Stopwatch.GetTimestamp();
            try
            {
                if (route.Request.Url == Fruits)
                    await route.FulfillAsync(StubResponse);
                else
                    await route.ContinueAsync();
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);
        var fruits = JsonSerializer.Deserialize<string[]>(await Page.EvaluateAsync<string>(ReadFruits))!;

        Assert.IsEmpty(errors);
        CollectionAssert.Contains(fruits, "Benchmark Fruit");
        BenchmarkRow.Append(TestContext, site, page, log, holds);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Predicate(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        // Logged in the predicate: requests it rejects are continued by Playwright and never reach the handler.
        await Page.RouteAsync(url =>
        {
            log.Enqueue(("", url, null, true, (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds));
            return url == Fruits;
        }, async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await route.FulfillAsync(StubResponse);
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.GotoAsync(site);
        var page = await Page.EvaluateAsync<string>(ReadPage);
        var fruits = JsonSerializer.Deserialize<string[]>(await Page.EvaluateAsync<string>(ReadFruits))!;

        Assert.IsEmpty(errors);
        CollectionAssert.Contains(fruits, "Benchmark Fruit");
        BenchmarkRow.Append(TestContext, site, page, log, holds);
    }
}
