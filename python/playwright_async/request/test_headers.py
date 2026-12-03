from playwright.async_api import Page, Route

CALL_HEADERS = "fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


async def test_add_header(page: Page):
    async def add_token(route: Route):
        await route.continue_(headers={**route.request.headers, "authorization": "Bearer token-123"})

    await page.route("https://httpbin.org/headers", add_token)

    await page.goto("https://httpbin.org/html")
    headers = (await page.evaluate(CALL_HEADERS))["headers"]

    assert headers["Authorization"] == "Bearer token-123"


async def test_remove_header(page: Page):
    async def remove_version(route: Route):
        headers = route.request.headers
        del headers["x-app-version"]
        await route.continue_(headers=headers)

    await page.route("https://httpbin.org/headers", remove_version)

    await page.goto("https://httpbin.org/html")
    headers = (await page.evaluate(CALL_HEADERS))["headers"]

    assert "X-App-Version" not in headers


async def test_replace_header(page: Page):
    async def replace_version(route: Route):
        await route.continue_(headers={**route.request.headers, "x-app-version": "2.0"})

    await page.route("https://httpbin.org/headers", replace_version)

    await page.goto("https://httpbin.org/html")
    headers = (await page.evaluate(CALL_HEADERS))["headers"]

    assert headers["X-App-Version"] == "2.0"
