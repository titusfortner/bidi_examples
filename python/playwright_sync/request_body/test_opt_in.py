import json

from playwright.sync_api import Page, Route

CALL_POST = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({name: 'cherry'})}).then(response => response.json())"
)


def test_without_opt_in(page: Page):
    bodies = []

    def read_body(route: Route):
        bodies.append(route.request.post_data)
        route.continue_()

    page.route("https://httpbin.org/post", read_body)

    page.goto("https://httpbin.org/html")
    page.evaluate(CALL_POST)

    assert json.loads(bodies[0]) == {"name": "cherry"}
