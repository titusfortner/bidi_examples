from playwright.async_api import Page, Route

CALL_GET = "fetch('/anything').then(response => response.json())"
CALL_POST = "fetch('/anything', {method: 'POST'}).then(response => response.json())"
CALL_MOCK_QUERY = "fetch('/anything?mock=1').then(response => response.json())"
CALL_WITH_HEADER = "fetch('/anything', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


async def test_mock_get_only(page: Page):
    async def mock_get(route: Route):
        if route.request.method == "GET":
            await route.fulfill(json={"mocked": True})
        else:
            await route.fallback()

    await page.route("https://httpbin.org/anything*", mock_get)

    await page.goto("https://httpbin.org/html")
    first = await page.evaluate(CALL_GET)
    second = await page.evaluate(CALL_POST)

    assert first == {"mocked": True}
    assert second["method"] == "POST"


async def test_mock_by_query(page: Page):
    async def mock_flagged(route: Route):
        if "mock=1" in route.request.url:
            await route.fulfill(json={"mocked": True})
        else:
            await route.fallback()

    await page.route("https://httpbin.org/anything*", mock_flagged)

    await page.goto("https://httpbin.org/html")
    first = await page.evaluate(CALL_MOCK_QUERY)
    second = await page.evaluate(CALL_GET)

    assert first == {"mocked": True}
    assert "url" in second


async def test_mock_by_header(page: Page):
    async def mock_versioned(route: Route):
        if route.request.headers.get("x-app-version") == "1.0":
            await route.fulfill(json={"mocked": True})
        else:
            await route.fallback()

    await page.route("https://httpbin.org/anything*", mock_versioned)

    await page.goto("https://httpbin.org/html")
    first = await page.evaluate(CALL_WITH_HEADER)
    second = await page.evaluate(CALL_GET)

    assert first == {"mocked": True}
    assert "url" in second
