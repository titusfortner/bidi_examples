from playwright.async_api import Page, Route

CALL_CACHE = "fetch('/cache/60').then(response => response.headers.get('cache-control'))"


async def test_disable_caching(page: Page):
    async def no_store(route: Route):
        response = await route.fetch()
        await route.fulfill(response=response, headers={**response.headers, "cache-control": "no-store"})

    await page.route("https://httpbin.org/cache/60", no_store)

    await page.goto("https://httpbin.org/html")
    cache_control = await page.evaluate(CALL_CACHE)

    assert cache_control == "no-store"
