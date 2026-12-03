using System.Text.Json.Nodes;
using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class MockCorsTest : PageTest
{
    private const string CallHttpbin = "() => fetch('https://httpbin.org/get').then(response => response.text(), () => 'rejected')";

    [TestMethod]
    public async Task MockWithCorsHeaders()
    {
        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(
            200,
            """{"mocked":true}""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json", ["Access-Control-Allow-Origin"] = "*" }));

        JsonNode result = JsonNode.Parse(await Page.EvaluateAsync<string>(CallHttpbin))!;

        Assert.IsTrue((bool?)result["mocked"]);
    }

    [TestMethod]
    public async Task MockWithoutCorsHeaders()
    {
        await Page.NavigateAsync("https://demo.playwright.dev/api-mocking/");
        await Page.RouteAsync("https://httpbin.org/get", route => route.FulfillAsync(
            200,
            """{"mocked":true}""",
            new Dictionary<string, string> { ["Content-Type"] = "application/json" }));

        string result = await Page.EvaluateAsync<string>(CallHttpbin);

        Assert.AreEqual("rejected", result);
    }
}
