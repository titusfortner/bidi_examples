from playwright.sync_api import Error, Page, Route, expect


def test_remove_handler(page: Page):
    mock = page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
    )

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    mock.close()
    page.reload()
    expect(page.get_by_text("Strawberry")).to_be_visible()


def test_clear_handlers(page: Page):
    page.route(
        "https://demo.playwright.dev/api-mocking/api/v1/fruits",
        lambda route: route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}]),
    )
    page.route("**/*.css", lambda route: route.abort())

    page.goto("https://demo.playwright.dev/api-mocking/")
    expect(page.get_by_text("Mocked Fruit")).to_be_visible()

    page.unroute_all()
    page.reload()
    expect(page.get_by_text("Strawberry")).to_be_visible()


def test_remove_while_in_flight(page: Page):
    state = {"in_flight": False, "removed": False}
    errors = []

    def held_mock(route: Route):
        state["in_flight"] = True
        while not state["removed"]:
            page.wait_for_timeout(100)
        try:
            route.fulfill(json=[{"name": "Mocked Fruit", "id": 1}])
        except Error as error:
            errors.append(error)

    page.route("https://demo.playwright.dev/api-mocking/api/v1/fruits", held_mock)

    page.goto("https://demo.playwright.dev/api-mocking/")
    while not state["in_flight"]:
        page.wait_for_timeout(100)
    page.unroute("https://demo.playwright.dev/api-mocking/api/v1/fruits", held_mock)
    expect(page.get_by_text("Strawberry")).to_be_visible()

    state["removed"] = True
    while not errors:
        page.wait_for_timeout(100)
    assert "Route is already handled" in errors[0].message

    page.reload()
    expect(page.get_by_text("Strawberry")).to_be_visible()
