from playwright.sync_api import Error, Page, Route, expect


def test_settle_twice(page: Page):
    errors = []

    def settle_twice(route: Route):
        route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])
        try:
            route.abort()
        except Error as error:
            errors.append(error)

    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", settle_twice)

    page.goto("https://demo.playwright.dev/api-mocking/")

    expect(page.get_by_text("Mocked Fruit")).to_be_visible()
    assert len(errors) == 1
