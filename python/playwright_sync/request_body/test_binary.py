from playwright.sync_api import Page, Route

CALL_POST_BYTES = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/octet-stream'}, "
    "body: new Uint8Array([0x00, 0xFF, 0x10, 0x80])}).then(response => response.json())"
)


def test_binary_upload(page: Page):
    bodies = []

    def keep_body(route: Route):
        bodies.append(route.request.post_data_buffer)
        route.continue_()

    page.route("https://httpbin.org/post", keep_body)

    page.goto("https://httpbin.org/html")
    page.evaluate(CALL_POST_BYTES)

    assert bodies[0] == bytes([0x00, 0xFF, 0x10, 0x80])
