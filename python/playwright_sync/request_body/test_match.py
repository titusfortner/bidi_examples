from playwright.sync_api import Page, Route

CALL_GET_USER = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({operationName: 'GetUser'})}).then(response => response.json())"
)
CALL_GET_ORDERS = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({operationName: 'GetOrders'})}).then(response => response.json())"
)


def test_mock_by_operation(page: Page):
    def mock_get_user(route: Route):
        if route.request.post_data_json["operationName"] == "GetUser":
            route.fulfill(json={"data": {"user": "Mocked User"}})
        else:
            route.fallback()

    page.route("https://httpbin.org/post", mock_get_user)

    page.goto("https://httpbin.org/html")
    first = page.evaluate(CALL_GET_USER)
    second = page.evaluate(CALL_GET_ORDERS)

    assert first == {"data": {"user": "Mocked User"}}
    assert second["json"]["operationName"] == "GetOrders"
