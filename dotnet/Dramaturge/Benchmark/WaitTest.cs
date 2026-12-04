using WebDriverBiDi.Network;

namespace DramaturgeExamples.Benchmark;

// No Intercept test: Dramaturge has no response-phase interception.
[TestClass]
[BenchmarkOnly]
public class WaitTest : NewBrowserPageTest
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
    [DataRow("https://demo.playwright.dev/api-mocking/", "https://demo.playwright.dev/api-mocking/api/v1/fruits")]
    public async Task Observe(string site, string url)
    {
        ResponseCompletedEventArgs response = await Page.RunAndWaitForResponseAsync(() => Page.NavigateAsync(site), url);
        double finished = Now();
        string page = await Page.EvaluateAsync<string>(ReadPage);

        Assert.AreEqual(200UL, response.Response.Status);
        BenchmarkRow.Append(TestContext, site, page, [(response.Request.Method, response.Request.Url, (int?)response.Response.Status, (bool?)null, (double?)response.Request.Timings.TimeOrigin)], [], finished);
    }

    private static double Now() => (DateTimeOffset.UtcNow - DateTimeOffset.UnixEpoch).TotalMilliseconds;
}
