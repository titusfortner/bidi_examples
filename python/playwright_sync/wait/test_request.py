from playwright.sync_api import Page


def test_wait_for_request(page: Page):
    page.goto("https://httpbin.org/forms/post")

    with page.expect_request("https://httpbin.org/post") as request:
        page.get_by_role("button", name="Submit order").click()

    assert request.value.method == "POST"
