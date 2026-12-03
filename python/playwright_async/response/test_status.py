from playwright.async_api import Page, Route

CALL_GET = "fetch('/get').then(response => response.status)"
CALL_NOT_FOUND = "fetch('/status/404').then(async response => ({status: response.status, json: await response.json()}))"


async def test_change_status(page: Page):
    async def unavailable(route: Route):
        await route.fulfill(response=await route.fetch(), status=503)

    await page.route("https://httpbin.org/get", unavailable)

    await page.goto("https://httpbin.org/html")
    status = await page.evaluate(CALL_GET)

    assert status == 503


async def test_change_status_and_body(page: Page):
    async def found(route: Route):
        await route.fulfill(response=await route.fetch(), status=200, json={"found": True})

    await page.route("https://httpbin.org/status/404", found)

    await page.goto("https://httpbin.org/html")
    result = await page.evaluate(CALL_NOT_FOUND)

    assert result == {"status": 200, "json": {"found": True}}
