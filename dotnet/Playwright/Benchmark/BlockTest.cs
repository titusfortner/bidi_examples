using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Playwright;

namespace Playwright.Benchmark;

[TestClass]
[BenchmarkOnly]
public class BlockTest : BrowserTest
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

    private static readonly string[] Hosts =
    [
        "a57.foxnews.com", "images.taboola.com", "cdn.taboola.com", "trc.taboola.com",
        "c.amazon-adsystem.com", "config.aps.amazon-adsystem.com", "aax.amazon-adsystem.com",
        "static.criteo.net", "gum.criteo.com", "cdn.confiant-integrations.net",
        "www.googletagmanager.com", "static.chartbeat.com", "ping.chartbeat.net", "mabping.chartbeat.net",
        "sb.scorecardresearch.com", "dpm.demdex.net", "bat.bing.com", "cdn-gl.imrworldwide.com",
        "cdn.segment.com", "cdn.optimizely.com",
    ];

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
    public async Task Narrow(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        async Task Block(IRoute route)
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, received));
            var start = Stopwatch.GetTimestamp();
            try
            {
                await route.AbortAsync();
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }
        foreach (var host in Hosts) await Page.RouteAsync($"https://{host}/**", Block);

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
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
                if (Hosts.Contains(new Uri(route.Request.Url).Host))
                    await route.AbortAsync();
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
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
    public async Task Predicate(string site)
    {
        var log = new ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)>();
        var holds = new ConcurrentQueue<(double Started, TimeSpan Hold)>();
        var errors = new ConcurrentQueue<Exception>();
        // Logged in the predicate: requests it rejects are continued by Playwright and never reach the handler.
        await Page.RouteAsync(url =>
        {
            log.Enqueue(("", url, null, true, (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds));
            return Hosts.Contains(new Uri(url).Host);
        }, async route =>
        {
            var received = (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            var start = Stopwatch.GetTimestamp();
            try
            {
                await route.AbortAsync();
                holds.Enqueue((received, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        });

        await Page.GotoAsync(site);
        var navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        var nextCommand = BenchmarkRow.Now();
        var page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
