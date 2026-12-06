using System.Collections.Concurrent;
using System.Diagnostics;
using Dramaturge;
using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// No Predicate test: a route's condition always runs in the client, so a predicate route is the Universal test.
[TestClass]
[BenchmarkOnly]
public class BlockTest : NewBrowserPageTest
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
        ConcurrentQueue<(string Method, string Url, int? Status, bool? Blocked, double? Started)> log = new();
        ConcurrentQueue<(double Started, TimeSpan Hold)> holds = new();
        ConcurrentQueue<Exception> errors = new();
        async Task Block(Route route)
        {
            log.Enqueue((route.Request.Method, route.Request.Url, null, true, route.Request.Timings.TimeOrigin));
            long start = Stopwatch.GetTimestamp();
            try
            {
                await route.AbortAsync();
                holds.Enqueue((route.Request.Timings.TimeOrigin, Stopwatch.GetElapsedTime(start)));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }
        foreach (string host in Hosts) await Page.RouteAsync(_ => true, Block, filter: new UrlPatternPattern { HostName = host });

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    [TestMethod]
    [DataRow("https://www.foxnews.com/")]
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
                if (Hosts.Contains(new Uri(route.Request.Url).Host))
                    await route.AbortAsync();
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

        BenchmarkRow.Append(TestContext, site, page, log, holds, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }
}
