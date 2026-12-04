using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// Requests the route's condition rejects are continued by Dramaturge and never reach the handler, so the
// condition logs every request the browser held. No Predicate test: a predicate route is the Universal test.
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
        string page = await Page.EvaluateAsync<string>(ReadPage);
        string[] fruits = JsonSerializer.Deserialize<string[]>(await Page.EvaluateAsync<string>(ReadFruits))!;

        Assert.IsEmpty(errors);
        CollectionAssert.Contains(fruits, "Benchmark Fruit");
        BenchmarkRow.Append(TestContext, site, page, log, holds);
    }

    [TestMethod]
    [DataRow("https://demo.playwright.dev/api-mocking/")]
    public async Task Universal(string site)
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
        string page = await Page.EvaluateAsync<string>(ReadPage);
        string[] fruits = JsonSerializer.Deserialize<string[]>(await Page.EvaluateAsync<string>(ReadFruits))!;

        Assert.IsEmpty(errors);
        CollectionAssert.Contains(fruits, "Benchmark Fruit");
        BenchmarkRow.Append(TestContext, site, page, log, holds);
    }
}
