import json

from playwright.sync_api import BrowserContext, Page, Route


def test_add_cookie(context: BrowserContext, page: Page):
    def add_cookie(route: Route):
        context.add_cookies([{"name": "flavor", "value": "mint", "url": "https://httpbin.org/cookies"}])
        route.continue_()

    page.route("https://httpbin.org/cookies", add_cookie)

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {"flavor": "mint"}


def test_drop_cookie(context: BrowserContext, page: Page):
    def drop_cookie(route: Route):
        context.clear_cookies(name="flavor")
        route.continue_()

    page.goto("https://httpbin.org/cookies/set?flavor=vanilla")
    page.route("https://httpbin.org/cookies", drop_cookie)

    page.goto("https://httpbin.org/cookies")
    echo = json.loads(page.inner_text("body"))

    assert echo["cookies"] == {}
