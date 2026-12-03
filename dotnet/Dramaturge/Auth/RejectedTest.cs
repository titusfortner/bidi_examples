using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Auth;

[TestClass]
public class RejectedTest : PageTest
{
    [TestMethod]
    public async Task WrongCredentials()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") != "firefox")
        {
            Assert.Inconclusive("Chromium reports the challenge with status -1, which WebDriverBiDi.NET 0.0.63 cannot parse, so it is never answered");
        }

        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.UserContextIds.Add(Browser.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "wrong"));
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");
        string body = await Page.Locate(new CssLocator("body")).InnerTextAsync();
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));

        Assert.DoesNotContain("Congratulations!", body);
        Assert.AreEqual(401UL, traffic.Single(request => request.Url == "https://the-internet.herokuapp.com/basic_auth").ResponseStatusCode);
    }
}
