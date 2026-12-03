import pytest
from playwright.async_api import Page, expect


@pytest.fixture
async def default_fruit(page: Page):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Default Fruit", "id": 1}]),
    )


async def test_default_mock(page: Page, default_fruit):
    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Default Fruit")).to_be_visible()


async def test_override_mock(page: Page, default_fruit):
    await page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Override Fruit", "id": 1}]),
    )

    await page.goto("https://demo.playwright.dev/api-mocking/")

    await expect(page.get_by_text("Override Fruit")).to_be_visible()
