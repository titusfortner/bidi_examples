using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Dramaturge.Network;

namespace DramaturgeExamples.Benchmark;

// None monitors traffic without capturing bodies; All captures every body and reads them once the monitor has them all.
[TestClass]
[BenchmarkOnly]
public class BodyTest : NewBrowserPageTest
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
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/100000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000000")]
    public async Task None(string site)
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);
        IReadOnlyList<NetworkRequest> log = await monitor.GetCapturedTrafficAsync(TimeSpan.Zero);

        BenchmarkRow.Append(TestContext, site, page, [.. log.Select(request => (request.Method, request.Url, (int?)request.ResponseStatusCode, (bool?)null, (double?)(request.StartedDateTime - DateTime.UnixEpoch).TotalMilliseconds))], [], navigated: navigated, nextCommand: nextCommand);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/100000")]
    [DataRow("http://127.0.0.1:8740/control/bodies/10/1000000")]
    public async Task All(string site)
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();
        ConcurrentQueue<Exception> errors = new();
        int read = 0;

        await Page.NavigateAsync(site);
        double navigated = BenchmarkRow.Now();
        await Page.EvaluateAsync<string>("() => document.title");
        double nextCommand = BenchmarkRow.Now();
        IReadOnlyList<NetworkRequest> log = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(60));
        List<(string Url, double? Started, double Finished)> finished = [];
        foreach (NetworkRequest request in log)
        {
            try
            {
                Check(request.Url, request.IsResponseBodyBase64Encoded ? Convert.FromBase64String(request.ResponseBody ?? "") : Encoding.UTF8.GetBytes(request.ResponseBody ?? ""), ref read);
                finished.Add((request.Url, (request.StartedDateTime - DateTime.UnixEpoch).TotalMilliseconds, BenchmarkRow.Now()));
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        }
        string page = await Page.EvaluateAsync<string>(ReadPage);
        if (read < Scripts(site)) errors.Enqueue(new InvalidDataException($"{read} of {Scripts(site)} bodies read"));

        Func<string, double?, bool?> beforeLoad = BenchmarkRow.StartedBeforeLoad(page);
        double? last = finished.Where(entry => beforeLoad(entry.Url, entry.Started) == true).Max(entry => (double?)entry.Finished);
        BenchmarkRow.Append(TestContext, site, page, [.. log.Select(request => (request.Method, request.Url, (int?)request.ResponseStatusCode, (bool?)null, (double?)(request.StartedDateTime - DateTime.UnixEpoch).TotalMilliseconds))], [], last, null, finished, navigated: navigated, nextCommand: nextCommand, errors: errors);
    }

    // Each script's body is known from its URL, so a body read can be checked byte for byte.
    private static void Check(string url, byte[] body, ref int read)
    {
        Match script = Regex.Match(url, @"/control/bodies/\d+/(\d+)/(\d+)\.js$");
        if (!script.Success) return;
        string prefix = $"//{int.Parse(script.Groups[2].Value):D6}";
        byte[] expected = Encoding.ASCII.GetBytes(prefix + new string('x', int.Parse(script.Groups[1].Value) - prefix.Length - 1) + "\n");
        if (!body.AsSpan().SequenceEqual(expected)) throw new InvalidDataException($"{url}: {body.Length} bytes, not the {expected.Length} sent");
        Interlocked.Increment(ref read);
    }

    private static int Scripts(string site) => int.Parse(Regex.Match(site, @"/control/bodies/(\d+)/").Groups[1].Value);
}
