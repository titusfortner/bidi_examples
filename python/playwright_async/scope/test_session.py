import json

from playwright.async_api import BrowserContext, Page


async def test_tab_opened_later(context: BrowserContext, page: Page):
    await context.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-test": "1"}),
    )

    new_tab = await context.new_page()
    await new_tab.goto("https://httpbin.org/headers")
    echo = json.loads(await new_tab.inner_text("body"))

    assert echo["headers"]["X-Test"] == "1"
