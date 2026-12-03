from playwright.sync_api import Page, Route, expect


def test_delayed_mock(page: Page):
    def delayed(route: Route):
        page.wait_for_timeout(1000)
        route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])

    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", delayed)

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Loading...")).to_be_visible()
    expect(page.get_by_text("Mocked Fruit")).to_be_visible()
