from playwright.sync_api import Page, Route


def test_invalid_pattern(page: Page):
    matched = []

    def record(route: Route):
        matched.append(route.request.url)
        route.continue_()

    page.route("http://[not a url", record)

    page.goto("https://httpbin.org/html")

    assert matched == []
