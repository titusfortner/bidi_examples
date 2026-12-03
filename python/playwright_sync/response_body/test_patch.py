from playwright.sync_api import Page, Route, expect


def test_patch_field(page: Page):
    def add_loquat(route: Route):
        response = route.fetch()
        fruits = response.json()
        fruits.append({"name": "Loquat", "id": 100})
        route.fulfill(response=response, json=fruits)

    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", add_loquat)

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Strawberry")).to_be_visible()
    expect(page.get_by_text("Loquat")).to_be_visible()
