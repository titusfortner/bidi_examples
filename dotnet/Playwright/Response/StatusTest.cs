using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Response;

[TestClass]
public class StatusTest : BrowserTest
{
    private const string CallGet = "fetch('/get').then(response => response.status)";
    private const string CallNotFound = "fetch('/status/404').then(async response => ({status: response.status, json: await response.json()}))";

    [TestMethod]
    public async Task ChangeStatus()
    {
        static async Task Unavailable(IRoute route) =>
            await route.FulfillAsync(new() { Response = await route.FetchAsync(), Status = 503 });

        await Page.RouteAsync("https://httpbin.org/get", Unavailable);

        await Page.GotoAsync("https://httpbin.org/html");
        var status = await Page.EvaluateAsync<int>(CallGet);

        Assert.AreEqual(503, status);
    }

    [TestMethod]
    public async Task ChangeStatusAndBody()
    {
        static async Task Found(IRoute route) =>
            await route.FulfillAsync(new() { Response = await route.FetchAsync(), Status = 200, Json = new { found = true } });

        await Page.RouteAsync("https://httpbin.org/status/404", Found);

        await Page.GotoAsync("https://httpbin.org/html");
        var result = await Page.EvaluateAsync<JsonElement>(CallNotFound);

        Assert.AreEqual(200, result.GetProperty("status").GetInt32());
        Assert.IsTrue(result.GetProperty("json").GetProperty("found").GetBoolean());
    }
}
