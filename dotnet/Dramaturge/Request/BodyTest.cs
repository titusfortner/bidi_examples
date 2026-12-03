using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;
using WebDriverBiDi.BrowsingContext;

namespace DramaturgeExamples.Request;

[TestClass]
public class BodyTest : PageTest
{
    [TestMethod]
    public async Task ReplaceBody()
    {
        await Page.RouteAsync("https://httpbin.org/post", route => route.ContinueAsync(new RouteOverrides { Body = "custname=Replaced" }));

        await Page.NavigateAsync("https://httpbin.org/forms/post");
        await Page.Locate(new CssLocator("input[name=custname]")).FillAsync("Original");
        await Page.GetByRole("button", "Submit order").ClickAsync();
        await Page.WaitForUrlAsync("https://httpbin.org/post");
        JsonNode echo = JsonNode.Parse(await Page.Locate(new CssLocator("body")).InnerTextAsync())!;

        Assert.AreEqual("""{"custname":"Replaced"}""", echo["form"]!.ToJsonString());
    }
}
