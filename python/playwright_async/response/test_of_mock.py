from playwright.async_api import Page, Response, expect


async def test_observe_mock(page: Page):
    responses = []

    async def record(response: Response):
        if response.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits":
            responses.append((response.status, response.headers))

    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}], headers={"X-Mocked": "true"}),
    )
    page.on("response", record)

    await page.goto("https://demo.playwright.dev/api-mocking/")
    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    status, headers = responses[0]
    assert status == 200
    assert headers["x-mocked"] == "true"
