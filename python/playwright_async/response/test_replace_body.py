from playwright.async_api import Page, Route, expect


async def test_replace_body(page: Page):
    async def replace(route: Route):
        await route.fulfill(response=await route.fetch(), json=[{"name": "Replaced Fruit", "id": 1}])

    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", replace)

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Replaced Fruit")).to_be_visible()
    await expect(page.get_by_text("Strawberry")).not_to_be_visible()
