from playwright.async_api import Page, Route

CALL_GET_USER = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({operationName: 'GetUser'})}).then(response => response.json())"
)
CALL_GET_ORDERS = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({operationName: 'GetOrders'})}).then(response => response.json())"
)


async def test_mock_by_operation(page: Page):
    async def mock_get_user(route: Route):
        if route.request.post_data_json["operationName"] == "GetUser":
            await route.fulfill(json={"data": {"user": "Mocked User"}})
        else:
            await route.fallback()

    await page.route("https://httpbin.org/post", mock_get_user)

    await page.goto("https://httpbin.org/html")
    first = await page.evaluate(CALL_GET_USER)
    second = await page.evaluate(CALL_GET_ORDERS)

    assert first == {"data": {"user": "Mocked User"}}
    assert second["json"]["operationName"] == "GetOrders"
