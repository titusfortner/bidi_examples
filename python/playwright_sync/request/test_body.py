import json

from playwright.sync_api import Page


def test_replace_body(page: Page):
    page.route("https://httpbin.org/post", lambda route: route.continue_(post_data="custname=Replaced"))

    page.goto("https://httpbin.org/forms/post")
    page.fill("input[name=custname]", "Original")
    page.get_by_role("button", name="Submit order").click()
    page.wait_for_url("https://httpbin.org/post")
    echo = json.loads(page.inner_text("body"))

    assert echo["form"] == {"custname": "Replaced"}
