import json

from playwright.async_api import Page, Route

CALL_POST = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({name: 'cherry'})}).then(response => response.json())"
)


async def test_without_opt_in(page: Page):
    bodies = []

    async def read_body(route: Route):
        bodies.append(route.request.post_data)
        await route.continue_()

    await page.route("https://httpbin.org/post", read_body)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_POST)

    assert json.loads(bodies[0]) == {"name": "cherry"}
