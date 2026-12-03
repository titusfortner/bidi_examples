import json

from playwright.async_api import Page, Route

CALL_POST = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({name: 'cherry', qty: 2})}).then(response => response.json())"
)


async def test_patch_field(page: Page):
    async def patch_name(route: Route):
        body = route.request.post_data_json
        body["name"] = "cherry pie"
        await route.continue_(post_data=json.dumps(body))

    await page.route("https://httpbin.org/post", patch_name)

    await page.goto("https://httpbin.org/html")
    echo = await page.evaluate(CALL_POST)

    assert echo["json"] == {"name": "cherry pie", "qty": 2}
