import os

import pytest
from playwright.sync_api import Page, Response, expect


@pytest.mark.skipif(
    os.environ.get("BROWSER") == "firefox",
    reason="Firefox reports the revalidated third response as 304, not 200",
)
def test_third_call(page: Page):
    fruits = []

    def third_fruits_response(response: Response):
        if response.url == "https://demo.playwright.dev/api-mocking/api/v1/fruits":
            fruits.append(response)
        return len(fruits) == 3

    with page.expect_response(third_fruits_response) as response:
        page.goto("https://demo.playwright.dev/api-mocking/")
        for _ in range(2):
            expect(page.get_by_text("Strawberry")).to_be_visible()
            page.reload()

    assert response.value.status == 200


def test_several_in_any_order(page: Page):
    with (
        page.expect_response("https://demo.playwright.dev/api-mocking/api/v1/fruits") as fruits,
        page.expect_response("https://demo.playwright.dev/api-mocking/assets/*.css") as stylesheet,
    ):
        page.goto("https://demo.playwright.dev/api-mocking/")

    assert fruits.value.status == 200
    assert stylesheet.value.status == 200
