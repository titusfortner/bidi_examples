from playwright.async_api import Page


async def test_read_json(page: Page):
    async with page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as response:
        await page.goto("https://demo.playwright.dev/api-mocking/")

    fruits = await (await response.value).json()

    assert any(fruit["name"] == "Strawberry" for fruit in fruits)
