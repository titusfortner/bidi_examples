using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.RequestBody;

[TestClass]
public class MatchTest : BrowserTest
{
    private const string CallGetUser =
        "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, " +
        "body: JSON.stringify({operationName: 'GetUser'})}).then(response => response.json())";
    private const string CallGetOrders =
        "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, " +
        "body: JSON.stringify({operationName: 'GetOrders'})}).then(response => response.json())";

    [TestMethod]
    public async Task MockByOperation()
    {
        static Task MockGetUser(IRoute route) =>
            route.Request.PostDataJSON()!.Value.GetProperty("operationName").GetString() == "GetUser"
                ? route.FulfillAsync(new() { Json = new { data = new { user = "Mocked User" } } })
                : route.FallbackAsync();

        await Page.RouteAsync("https://httpbin.org/post", MockGetUser);

        await Page.GotoAsync("https://httpbin.org/html");
        var first = await Page.EvaluateAsync<JsonElement>(CallGetUser);
        var second = await Page.EvaluateAsync<JsonElement>(CallGetOrders);

        Assert.AreEqual("Mocked User", first.GetProperty("data").GetProperty("user").GetString());
        Assert.AreEqual("GetOrders", second.GetProperty("json").GetProperty("operationName").GetString());
    }
}
