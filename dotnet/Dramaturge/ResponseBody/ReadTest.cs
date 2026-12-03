using System.Text;
using System.Text.Json.Nodes;
using Dramaturge.MSTest;
using Dramaturge.Network;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.Assertions;

namespace DramaturgeExamples.ResponseBody;

[TestClass]
public class ReadTest : PageTest
{
    [TestMethod]
    public async Task ReadJson()
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Expect(Page.Locate(new CssLocator("body"))).ToContainTextAsync("Strawberry");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest response = traffic.Single(request => request.Url == "https://demo.playwright.dev/api-mocking/api/v1/fruits");
        string body = response.IsResponseBodyBase64Encoded ? Encoding.UTF8.GetString(Convert.FromBase64String(response.ResponseBody)) : response.ResponseBody;
        JsonArray fruits = JsonNode.Parse(body)!.AsArray();

        Assert.IsTrue(fruits.Any(fruit => (string?)fruit!["name"] == "Strawberry"));
    }

    [TestMethod]
    public async Task SaveImage()
    {
        NetworkTrafficMonitorOptions options = new();
        options.BrowsingContextIds.Add(Page.Id);
        await using NetworkTrafficMonitor monitor = new(Browser.Group.Driver, options);
        await monitor.StartMonitoringAsync();

        await Page.NavigateAsync("https://httpbin.org/image/png");
        IReadOnlyList<NetworkRequest> traffic = await monitor.GetCapturedTrafficAsync(TimeSpan.FromSeconds(5));
        NetworkRequest response = traffic.Single(request => request.Url == "https://httpbin.org/image/png");
        string image = Path.Combine(Directory.CreateTempSubdirectory().FullName, "image.png");
        await File.WriteAllBytesAsync(image, Convert.FromBase64String(response.ResponseBody));

        CollectionAssert.AreEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(image)[..4]);
    }
}
