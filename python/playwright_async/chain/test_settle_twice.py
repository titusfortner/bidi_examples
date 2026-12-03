from playwright.async_api import Error, Page, Route, expect


async def test_settle_twice(page: Page):
    errors = []

    async def settle_twice(route: Route):
        await route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])
        try:
            await route.abort()
        except Error as error:
            errors.append(error)

    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", settle_twice)

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()
    assert len(errors) == 1
