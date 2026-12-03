import json

from playwright.sync_api import Page, Route

CALL_POST = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({name: 'cherry', qty: 2})}).then(response => response.json())"
)


def test_patch_field(page: Page):
    def patch_name(route: Route):
        body = route.request.post_data_json
        body["name"] = "cherry pie"
        route.continue_(post_data=json.dumps(body))

    page.route("https://httpbin.org/post", patch_name)

    page.goto("https://httpbin.org/html")
    echo = page.evaluate(CALL_POST)

    assert echo["json"] == {"name": "cherry pie", "qty": 2}
