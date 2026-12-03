from playwright.async_api import Page, Response


async def test_redirect_chain(page: Page):
    chain = []

    async def record(response: Response):
        if response.request.resource_type == "document":
            chain.append((response.status, response.url))

    page.on("response", record)

    await page.goto("https://httpbin.org/redirect/2")

    assert chain == [
        (302, "https://httpbin.org/redirect/2"),
        (302, "https://httpbin.org/relative-redirect/1"),
        (200, "https://httpbin.org/get"),
    ]
