from playwright.async_api import Page

CALL_HTTPBIN = "fetch('https://httpbin.org/get').then(response => response.json(), () => 'rejected')"


async def test_mock_with_cors_headers(page: Page):
    await page.goto("https://demo.playwright.dev/api-mocking/")
    await page.route(
        "https://httpbin.org/get",
        lambda route: route.fulfill(json={"mocked": True}, headers={"Access-Control-Allow-Origin": "*"}),
    )

    result = await page.evaluate(CALL_HTTPBIN)

    assert result == {"mocked": True}


async def test_mock_without_cors_headers(page: Page):
    await page.goto("https://demo.playwright.dev/api-mocking/")
    await page.route("https://httpbin.org/get", lambda route: route.fulfill(json={"mocked": True}))

    result = await page.evaluate(CALL_HTTPBIN)

    assert result == {"mocked": True}
