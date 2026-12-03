from playwright.async_api import Page

CALL_FRUITS = "fetch('api/v1/fruits').then(response => response.status)"


async def test_mock_server_error(page: Page):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(status=500, json={"error": "mocked failure"}),
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")
    status = await page.evaluate(CALL_FRUITS)

    assert status == 500
