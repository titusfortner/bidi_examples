using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.Auth;

// Credentials are chosen by the challenge's realm, not its origin; each site here sends a realm of its own.
[TestClass]
public class ByOriginTest : PageTest
{
    [TestMethod]
    public async Task CredentialsPerOrigin()
    {
        if (Environment.GetEnvironmentVariable("BROWSER") != "firefox")
        {
            Assert.Inconclusive("Chromium reports the challenge with status -1, which WebDriverBiDi.NET 0.0.63 cannot parse, so it is never answered");
        }

        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.UserContextIds.Add(Browser.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin") { Realm = "Restricted Area" });
        options.AuthCredentials.Add(new AuthChallengeCredentials("alice", "wonderland") { Realm = "Fake Realm" });
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://the-internet.herokuapp.com/basic_auth");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Congratulations!");
        await Page.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("alice", (string?)echo["user"]);
    }

    [TestMethod]
    [Ignore("Chromium cannot parse the challenge (status -1) and Firefox holds a challenge nobody answers on its login prompt")]
    public async Task OriginWithoutCredentials()
    {
        NetworkTrafficMonitorOptions options = new() { CaptureBodies = false };
        options.UserContextIds.Add(Browser.Id);
        options.AuthCredentials.Add(new AuthChallengeCredentials("admin", "admin") { Realm = "Restricted Area" });
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/basic-auth/alice/wonderland");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(401UL, traffic.Single(request => request.Url == "https://httpbin.org/basic-auth/alice/wonderland").ResponseStatusCode);
    }
}
