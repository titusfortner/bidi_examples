using Dramaturge.MSTest;
using Dramaturge.Network;

namespace DramaturgeExamples.Observe;

[TestClass]
public class FetchErrorTest : PageTest
{
    private const string CallInvalid = "() => fetch('https://nonexistent.invalid/').then(() => 'resolved', () => 'rejected')";

    [TestMethod]
    public async Task LogFailedRequests()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/html");
        await Page.EvaluateAsync<string>(CallInvalid);
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest failure = traffic.Where(request => request.IsFailed).Single();

        Assert.AreEqual("https://nonexistent.invalid/", failure.Url);
        Assert.IsFalse(string.IsNullOrEmpty(failure.FetchErrorText));
    }
}
