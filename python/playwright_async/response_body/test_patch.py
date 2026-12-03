from playwright.async_api import Page, Route, expect


async def test_patch_field(page: Page):
    async def add_loquat(route: Route):
        response = await route.fetch()
        fruits = await response.json()
        fruits.append({"name": "Loquat", "id": 100})
        await route.fulfill(response=response, json=fruits)

    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", add_loquat)

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Strawberry")).to_be_visible()
    await expect(page.get_by_text("Loquat")).to_be_visible()
