using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Auth;

[TestClass]
public class SchemesTest : PageTest
{
    [TestMethod]
    public async Task Digest()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") != "firefox")
        {
            Assert.Inconclusive("Chromium reports the challenge with status -1, which WebDriverBiDi.NET 0.0.63 cannot parse, so it is never answered");
        }

        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.UserContextIds.Add(Browser.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin"));
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/digest_auth");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");
    }
}
