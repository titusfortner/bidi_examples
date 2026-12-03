from playwright.async_api import Page, Route


async def test_invalid_pattern(page: Page):
    matched = []

    async def record(route: Route):
        matched.append(route.request.url)
        await route.continue_()

    await page.route("http://[not a url", record)

    await page.goto("https://httpbin.org/html")

    assert matched == []
