using OpenQA.Selenium.BiDi;
using OpenQA.Selenium.BiDi.BrowsingContext;

namespace Selenium.Benchmark;

// Thirty loads in one browser, to see whether a load's cost changes as the browser's profile fills: the same URL each time, or a
// query string that changes. The variant is the mode and the load's place in the sequence.
[TestClass]
[DoNotParallelize]
[BenchmarkOnly]
public class SequenceTest : DriverTest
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
    [DataRow("http://127.0.0.1:8740/control/burst/200", "same")]
    [DataRow("http://127.0.0.1:8740/control/burst/200", "varied")]
    public async Task Baseline(string site, string mode)
    {
        await using var bidi = await Driver.AsBiDiAsync();
        var context = (await bidi.BrowsingContext.GetTreeAsync()).Contexts[0].Context;
        for (var i = 1; i <= 30; i++)
        {
            await context.NavigateAsync(mode == "varied" ? $"{site}?n={i}" : site, new() { Wait = ReadinessState.Complete }, NavigationTimeout);
            var navigated = BenchmarkRow.Now();
            await context.Script.EvaluateAsync<string>("document.title", awaitPromise: false);
            var nextCommand = BenchmarkRow.Now();
            var page = await context.Script.CallFunctionAsync<string>(ReadPage, awaitPromise: true);

            BenchmarkRow.Append(TestContext, site, page!, [], [], variant: $"{mode}-{i:D2}", navigated: navigated, nextCommand: nextCommand);
        }
    }
}
