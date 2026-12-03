import os

import pytest
from playwright.async_api import Page, Response, expect


@pytest.mark.skipif(
    os.environ.get("BROWSER") == "firefox",
    reason="Firefox reports the revalidated third response as 304, not 200",
)
async def test_third_call(page: Page):
    fruits = []

    def third_fruits_response(response: Response):
        if response.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits":
            fruits.append(response)
        return len(fruits) == 3

    async with page.expect_response(third_fruits_response) as response:
        await page.goto("https://demo.playwright.dev/api-mocking/")
        for _ in range(2):
            await expect(page.get_by_text("Strawberry")).to_be_visible()
            await page.reload()

    assert (await response.value).status == 200


async def test_several_in_any_order(page: Page):
    async with (
        page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as fruits,
        page.expect_response("https://demo.playwright.dev/api-mocking/assets/*.css") as stylesheet,
    ):
        await page.goto("https://demo.playwright.dev/api-mocking/")

    assert (await fruits.value).status == 200
    assert (await stylesheet.value).status == 200
