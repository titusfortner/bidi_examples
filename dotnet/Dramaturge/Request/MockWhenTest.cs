using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockWhenTest : PageTest
{
    private const string CallGet = "() => fetch('/anything').then(response => response.text())";
    private const string CallPost = "() => fetch('/anything', {method: 'POST'}).then(response => response.text())";
    private const string CallMockQuery = "() => fetch('/anything?mock=1').then(response => response.text())";
    private const string CallWithHeader = "() => fetch('/anything', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task MockGetOnly()
    {
        await Page.RouteAsync(new Regex("^https://httpbin\\.org/anything"), route => route.Request.Method == "GET"
            ? route.FulfillAsync(200, """{"mocked":true}""", new Dictionary<string, string> { ["Content-Type"] = "application/json" })
            : Task.CompletedTask);

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode first = JsonNode.Parse(await Page.EvaluateAsync<string>(CallGet))!;
        JsonNode second = JsonNode.Parse(await Page.EvaluateAsync<string>(CallPost))!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.AreEqual("POST", (string?)second["method"]);
    }

    [TestMethod]
    public async Task MockByQuery()
    {
        await Page.RouteAsync(new Regex("^https://httpbin\\.org/anything"), route => route.Request.Url.Contains("mock=1")
            ? route.FulfillAsync(200, """{"mocked":true}""", new Dictionary<string, string> { ["Content-Type"] = "application/json" })
            : Task.CompletedTask);

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode first = JsonNode.Parse(await Page.EvaluateAsync<string>(CallMockQuery))!;
        JsonNode second = JsonNode.Parse(await Page.EvaluateAsync<string>(CallGet))!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.IsNotNull(second["url"]);
    }

    [TestMethod]
    public async Task MockByHeader()
    {
        await Page.RouteAsync(new Regex("^https://httpbin\\.org/anything"), route => route.Request.Headers.Any(header =>
            header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase) && header.Value.Value == "1.0")
            ? route.FulfillAsync(200, """{"mocked":true}""", new Dictionary<string, string> { ["Content-Type"] = "application/json" })
            : Task.CompletedTask);

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode first = JsonNode.Parse(await Page.EvaluateAsync<string>(CallWithHeader))!;
        JsonNode second = JsonNode.Parse(await Page.EvaluateAsync<string>(CallGet))!;

        Assert.IsTrue((bool?)first["mocked"]);
        Assert.IsNotNull(second["url"]);
    }
}
