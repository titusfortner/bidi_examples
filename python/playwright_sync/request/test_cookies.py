import json

from playwright.sync_api import BrowserContext, Page, Route


def test_add_cookie(page: Page):
    page.route(
        "https://httpbin.org/cookies",
        lambda route: route.continue_(headers={**route.request.headers, "cookie": "flavor=mint"}),
    )

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {}


def test_drop_cookie(page: Page):
    def drop_cookie(route: Route):
        headers = {name: value for name, value in route.request.headers.items() if name != "cookie"}
        route.continue_(headers=headers)

    page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    page.route("https://httpbin.org/cookies", drop_cookie)

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "vanilla"}


def test_add_cookie_through_context(context: BrowserContext, page: Page):
    context.add_cookies([{"name": "flavor", "value": "mint", "url": "https://httpbin.org/cookies"}])

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "mint"}


def test_drop_cookie_through_context(context: BrowserContext, page: Page):
    page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    context.clear_cookies(name="flavor")

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {}


def test_add_cookie_in_handler(context: BrowserContext, page: Page):
    def add_cookie(route: Route):
        context.add_cookies([{"name": "flavor", "value": "mint", "url": "https://httpbin.org/cookies"}])
        route.continue_()

    page.route("https://httpbin.org/cookies", add_cookie)

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "mint"}


def test_drop_cookie_in_handler(context: BrowserContext, page: Page):
    def drop_cookie(route: Route):
        context.clear_cookies(name="flavor")
        route.continue_()

    page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    page.route("https://httpbin.org/cookies", drop_cookie)

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {}
