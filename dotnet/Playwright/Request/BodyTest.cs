using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace Playwright.Request;

[TestClass]
public class BodyTest : BrowserTest
{
    [TestMethod]
    public async Task ReplaceBody()
    {
        await Page.RouteAsync("https://httpbin.org/post", route =>
            route.ContinueAsync(new() { PostData = Encoding.UTF8.GetBytes("custname=Replaced") }));

        await Page.GotoAsync("https://httpbin.org/forms/post");
        await Page.FillAsync("input[name=custname]", "Original");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Submit order" }).ClickAsync();
        await Page.WaitForURLAsync("https://httpbin.org/post");
        var echo = JsonElement.Parse(await Page.InnerTextAsync("body"));

        Assert.IsTrue(JsonElement.DeepEquals(JsonElement.Parse("""{"custname": "Replaced"}"""), echo.GetProperty("form")));
    }
}
