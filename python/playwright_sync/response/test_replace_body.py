from playwright.sync_api import Page, Route, expect


def test_replace_body(page: Page):
    def replace(route: Route):
        route.fulfill(response=route.fetch(), json=[{"name": "Replaced Fruit", "id": 1}])

    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", replace)

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Replaced Fruit")).to_be_visible()
    expect(page.get_by_text("Strawberry")).not_to_be_visible()
