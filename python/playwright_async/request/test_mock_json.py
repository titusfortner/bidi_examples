from pathlib import Path

from playwright.async_api import Page, expect

FRUITS_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "fruits.json"


async def test_mock_inline(page: Page):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(
            status=200,
            headers={"Content-Type": "application/json"},
            body='[{"name":"Mocked Fruit","id":1}]',
        ),
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Mocked Fruit")).to_be_visible()
    await expect(page.get_by_text("Strawberry")).not_to_be_visible()


async def test_mock_from_file(page: Page):
    await page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.fulfill(path=FRUITS_FILE))

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Fixture Apple")).to_be_visible()
    await expect(page.get_by_text("Fixture Banana")).to_be_visible()
