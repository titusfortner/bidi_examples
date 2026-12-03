using Dramaturge;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Auth;

[TestClass]
public class NewTabTest : PageTest
{
    [TestMethod]
    public async Task TabOpenedLater()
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

        Page newTab = await Browser.NewPageAsync();
        await newTab.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");

        await Expect(newTab.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");
    }

    [TestMethod]
    [Ignore("Chromium cannot parse the challenge (status -1) and Firefox holds a challenge nobody answers on its login prompt")]
    public async Task OneTabOnly()
    {
        Page second = await Browser.NewPageAsync();
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.BrowsingContextIds.Add(Page.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin") { Realm = "Restricted Area" });
        options.AuthCredentials.Add(new AuthChallengeCredentials("alice", "wonderland") { Realm = "Fake Realm" });
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");
        await second.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland");

        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");
        Assert.DoesNotContain("\"user\"", await second.Locate(new CssLocator("body")).InnerTextAsync());
    }
}
