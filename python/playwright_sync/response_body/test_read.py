from playwright.sync_api import Page


def test_read_json(page: Page):
    with page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as response:
        page.goto("https://demo.playwright.dev/api-mocking/")

    fruits = response.value.json()

    assert any(fruit["name"] == "Strawberry" for fruit in fruits)
