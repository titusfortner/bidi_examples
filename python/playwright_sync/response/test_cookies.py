import json

from playwright.sync_api import Page

CALL_GET = "fetch('/get').then(response => response.status)"


def test_mock_sets_cookie(page: Page):
    page.route(
        "https://httpbin.org/get",
        lambda route: route.fulfill(json={}, headers={"Set-Cookie": "flavor=mocked; Path=/"}),
    )

    page.goto("https://httpbin.org/html")
    page.evaluate(CALL_GET)
    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"]["flavor"] == "mocked"
