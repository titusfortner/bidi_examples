import pytest
from playwright.sync_api import Page, expect


@pytest.fixture
def default_fruit(page: Page):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Default Fruit", "id": 1}]),
    )


def test_default_mock(page: Page, default_fruit):
    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Default Fruit")).to_be_visible()


def test_override_mock(page: Page, default_fruit):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Override Fruit", "id": 1}]),
    )

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Override Fruit")).to_be_visible()
