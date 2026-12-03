using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Auth;

// A monitor reads its credentials once, when it starts, so changing them means starting another monitor.
[TestClass]
public class ChangeTest : PageTest
{
    [TestMethod]
    public async Task ChangeCredentials()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") != "firefox")
        {
            Assert.Inconclusive("Chromium reports the challenge with status -1, which WebDriverBiDi.NET 0.0.63 cannot parse, so it is never answered");
        }

        NetworkTrafficMonitorOptions admin = new() { CaptureBodies = false };
        admin.UserContextIds.Add(Browser.Id);
        admin.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin"));
        NetworkTrafficMonitor adminMonitor = new(Browser.Group.Driver, admin);
        await adminMonitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");

        await adminMonitor.DisposeAsync();
        NetworkTrafficMonitorOptions alice = new() { CaptureBodies = false };
        alice.UserContextIds.Add(Browser.Id);
        alice.AuthCredentials.Add(new AuthChallengeCredentials("alice", "wonderland"));
        await using NetworkTrafficMonitor aliceMonitor = new(Browser.Group.Driver, alice);
        await aliceMonitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("alice", (string?)echo["user"]);
    }

    [TestMethod]
    [Ignore("Chromium cannot parse the challenge (status -1) and Firefox holds a challenge nobody answers on its login prompt")]
    public async Task RemoveCredentials()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.UserContextIds.Add(Browser.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin") { Realm = "Restricted Area" });
        options.AuthCredentials.Add(new AuthChallengeCredentials("alice", "wonderland") { Realm = "Fake Realm" });
        NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");

        await monitor.DisposeAsync();
        await Page.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland");
        string body = await Page.Locate(new CssLocator("body")).InnerTextAsync();

        Assert.DoesNotContain("\"user\"", body);
    }
}
