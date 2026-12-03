from playwright.async_api import Page, Route

CALL_GET = "fetch('/get').then(() => 'resolved', () => 'rejected')"


async def test_fail_response(page: Page):
    async def fail_after_response(route: Route):
        await route.fetch()
        await route.abort()

    await page.goto("https://httpbin.org/html")
    await page.route("https://httpbin.org/get", fail_after_response)

    result = await page.evaluate(CALL_GET)

    assert result == "rejected"
