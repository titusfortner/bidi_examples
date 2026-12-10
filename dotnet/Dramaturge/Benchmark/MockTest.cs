using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// Predicate matches in the route's condition, which logs every request: Dramaturge continues those it rejects without calling the handler.
[TestClass]
[BenchmarkOnly]
public class MockTest : NewBrowserPageTest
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
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(request =>
        {
            log.Enqueue((request.Method, request.Url, null, true, request.Timings.TimeOrigin));
            return request.Url == Fruits;
        }, async route =>
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.FulfillAsync(200, Stub, new Dictionary<string, string> { ["Content-Type"] = "application/json" });
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }, filter: new UrlPatternString(Fruits));

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);
        Shown shown = JsonSerializer.Deserialize<Shown>(await Page.EvaluateAsync<string>(ReadFruits), JsonSerializerOptions.Web)!;

        CollectionAssert.Contains(shown.Fruits, "Benchmark Fruit");
        Assert.IsNotNull(shown.Delivered);
        BenchmarkRow.Append(TestContext, site, page, log, holds, shown.Delivered, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(_ => true, async route =>
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            long start = Stopwatch.GetTimestamp();
            try
            {
                if (route.Request.Url == Fruits)
                    await route.FulfillAsync(200, Stub, new Dictionary<string, string> { ["Content-Type"] = "application/json" });
                else
                    await route.ContinueAsync();
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);
        Shown shown = JsonSerializer.Deserialize<Shown>(await Page.EvaluateAsync<string>(ReadFruits), JsonSerializerOptions.Web)!;

        CollectionAssert.Contains(shown.Fruits, "Benchmark Fruit");
        Assert.IsNotNull(shown.Delivered);
        BenchmarkRow.Append(TestContext, site, page, log, holds, shown.Delivered, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Predicate(string site)
    {
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        await Page.RouteAsync(request =>
        {
            log.Enqueue((request.Method, request.Url, null, true, request.Timings.TimeOrigin));
            return request.Url == Fruits;
        }, async route =>
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.FulfillAsync(200, Stub, new Dictionary<string, string> { ["Content-Type"] = "application/json" });
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);
        Shown shown = JsonSerializer.Deserialize<Shown>(await Page.EvaluateAsync<string>(ReadFruits), JsonSerializerOptions.Web)!;

        CollectionAssert.Contains(shown.Fruits, "Benchmark Fruit");
        Assert.IsNotNull(shown.Delivered);
        BenchmarkRow.Append(TestContext, site, page, log, holds, shown.Delivered, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    private sealed record Shown(string[] Fruits, double? Delivered);
}
