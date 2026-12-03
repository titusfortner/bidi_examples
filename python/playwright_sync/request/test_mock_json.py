from pathlib import Path

from playwright.sync_api import Page, expect

FRUITS_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "fruits.json"


def test_mock_inline(page: Page):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(
            status=200,
            headers={"Content-Type": "application/json"},
            body='[{"name":"Mocked Fruit","id":1}]',
        ),
    )

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Mocked Fruit")).to_be_visible()
    expect(page.get_by_text("Strawberry")).not_to_be_visible()


def test_mock_from_file(page: Page):
    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", lambda route: route.fulfill(path=FRUITS_FILE))

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Fixture Apple")).to_be_visible()
    expect(page.get_by_text("Fixture Banana")).to_be_visible()
