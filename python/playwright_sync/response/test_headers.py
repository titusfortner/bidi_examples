from playwright.sync_api import Page, Route

CALL_CACHE = "fetch('/cache/60').then(response => response.headers.get('cache-control'))"


def test_disable_caching(page: Page):
    def no_store(route: Route):
        response = route.fetch()
        route.fulfill(response=response, headers={**response.headers, "cache-control": "no-store"})

    page.route("https://httpbin.org/cache/60", no_store)

    page.goto("https://httpbin.org/html")
    cache_control = page.evaluate(CALL_CACHE)

    assert cache_control == "no-store"
