using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;

namespace Playwright.RequestBody;

[TestClass]
public class PatchTest : BrowserTest
{
    private const string CallPost =
        "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, " +
        "body: JSON.stringify({name: 'cherry', qty: 2})}).then(response => response.json())";

    [TestMethod]
    public async Task PatchField()
    {
        static Task PatchName(IRoute route)
        {
            var body = JsonNode.Parse(route.Request.PostData!)!;
            body["name"] = "cherry pie";
            return route.ContinueAsync(new() { PostData = Encoding.UTF8.GetBytes(body.ToJsonString()) });
        }

        await Page.RouteAsync("https://httpbin.org/post", PatchName);

        await Page.GotoAsync("https://httpbin.org/html");
        var echo = await Page.EvaluateAsync<JsonElement>(CallPost);

        Assert.AreEqual("cherry pie", echo.GetProperty("json").GetProperty("name").GetString());
        Assert.AreEqual(2, echo.GetProperty("json").GetProperty("qty").GetInt32());
    }
}
