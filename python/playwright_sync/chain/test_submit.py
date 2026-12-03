import json

from playwright.sync_api import Page


def test_submit_skips_earlier_handlers(page: Page):
    page.route(
        "https://httpbin.org/headers",
        lambda route: route.fallback(headers={**route.request.headers, "x-first": "1"}),
    )
    page.route(
        "https://httpbin.org/headers",
        lambda route: route.continue_(headers={**route.request.headers, "x-second": "2"}),
    )

    page.goto("https://httpbin.org/headers")
    echo = json.loads(page.inner_text("body"))

    assert echo["headers"]["X-Second"] == "2"
    assert "X-First" not in echo["headers"]
