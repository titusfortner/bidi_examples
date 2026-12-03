import json

from playwright.async_api import Page


async def test_mock_redirect(page: Page):
    await page.route(
        "https://example.com/",
        lambda route: route.fulfill(status=302, headers={"Location": "https://httpbin.org/get"}),
    )

    await page.goto("https://example.com/")
    echo = json.loads(await page.inner_text("body"))

    assert echo["url"] == "https://httpbin.org/get"
