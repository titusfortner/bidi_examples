from playwright.async_api import Page, Route, expect


async def test_delayed_mock(page: Page):
    async def delayed(route: Route):
        await page.wait_for_timeout(1000)
        await route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])

    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", delayed)

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Loading...")).to_be_visible()
    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()
