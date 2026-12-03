import os
from pathlib import Path

import pytest
from playwright.async_api import Page, Route, expect

UPLOAD_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "upload.txt"


async def test_urlencoded(page: Page):
    bodies = []

    async def keep_body(route: Route):
        bodies.append(route.request.post_data)
        await route.continue_()

    await page.route("https://httpbin.org/post", keep_body)

    await page.goto("https://httpbin.org/forms/post")
    await page.fill("input[name=custname]", "Ada")
    await page.get_by_role("button", name="Submit order").click()
    await page.wait_for_url("https://httpbin.org/post")

    assert "custname=Ada" in bodies[0]


@pytest.mark.skipif(
    os.environ.get("BROWSER", "chromium") == "chromium",
    reason="Chromium leaves the file content out of the multipart body a route sees",
)
async def test_multipart(page: Page):
    bodies = []

    async def keep_body(route: Route):
        if route.request.method == "POST":
            bodies.append(route.request.post_data)
        await route.continue_()

    await page.route("https://the-internet.herokuapp.com/upload", keep_body)

    await page.goto("https://the-internet.herokuapp.com/upload")
    await page.set_input_files("#file-upload", UPLOAD_FILE)
    await page.click("#file-submit")
    await expect(page.get_by_text("File Uploaded!")).to_be_visible()

    assert 'filename="upload.txt"' in bodies[0]
    assert "hello upload" in bodies[0]
