using System.Text.Json.Nodes;
using Dramaturge;
using Dramaturge.MSTest;

namespace DramaturgeExamples.Request;

[TestClass]
public class HeadersTest : PageTest
{
    private const string CallHeaders = "() => fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.text())";

    [TestMethod]
    public async Task AddHeader()
    {
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers.ToDictionary(header => header.Name, header => header.Value.Value);
            headers["Authorization"] = "Bearer token-123";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode headers = JsonNode.Parse(await Page.EvaluateAsync<string>(CallHeaders))!["headers"]!;

        Assert.AreEqual("Bearer token-123", (string?)headers["Authorization"]);
    }

    [TestMethod]
    public async Task RemoveHeader()
    {
        await Page.RouteAsync("https://httpbin.org/headers", route => route.ContinueAsync(new RouteOverrides
        {
            Headers = route.Request.Headers
                .Where(header => !header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(header => header.Name, header => header.Value.Value),
        }));

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode headers = JsonNode.Parse(await Page.EvaluateAsync<string>(CallHeaders))!["headers"]!;

        Assert.IsNull(headers["X-App-Version"]);
    }

    [TestMethod]
    public async Task ReplaceHeader()
    {
        await Page.RouteAsync("https://httpbin.org/headers", route =>
        {
            Dictionary<string, string> headers = route.Request.Headers
                .Where(header => !header.Name.Equals("X-App-Version", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(header => header.Name, header => header.Value.Value);
            headers["X-App-Version"] = "2.0";
            return route.ContinueAsync(new RouteOverrides { Headers = headers });
        });

        await Page.NavigateAsync("https://httpbin.org/html");
        JsonNode headers = JsonNode.Parse(await Page.EvaluateAsync<string>(CallHeaders))!["headers"]!;

        Assert.AreEqual("2.0", (string?)headers["X-App-Version"]);
    }
}
