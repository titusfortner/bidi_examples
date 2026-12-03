from playwright.async_api import Page, Request

CALL_BOTH = (
    "Promise.all(['GetUser', 'GetOrders'].map(operationName => fetch('/post', {method: 'POST', "
    "headers: {'Content-Type': 'application/json'}, body: JSON.stringify({operationName})})))"
    ".then(() => null)"
)


async def test_wait_for_operation(page: Page):
    def get_orders(request: Request):
        return request.url == "https://httpbin.org/post" and request.post_data_json["operationName"] == "GetOrders"

    await page.goto("https://httpbin.org/html")

    async with page.expect_request(get_orders) as request:
        await page.evaluate(CALL_BOTH)

    assert (await request.value).post_data_json["operationName"] == "GetOrders"
