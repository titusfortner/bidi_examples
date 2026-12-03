import json
import os
from pathlib import Path

import pytest
from playwright.async_api import Page, Route, expect

CALL_POST = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/json'}, "
    "body: JSON.stringify({name: 'cherry'})}).then(response => response.json())"
)
UPLOAD_FILE = Path(__file__).parents[3] / "cases" / "fixtures" / "upload.txt"
CALL_POST_BYTES = (
    "fetch('/post', {method: 'POST', headers: {'Content-Type': 'application/octet-stream'}, "
    "body: new Uint8Array([0x00, 0xFF, 0x10, 0x80])}).then(response => response.json())"
)


async def test_read_json(page: Page):
    bodies = []

    async def keep_body(route: Route):
        bodies.append(route.request.post_data)
        await route.continue_()

    await page.route("https://httpbin.org/post", keep_body)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_POST)

    assert json.loads(bodies[0]) == {"name": "cherry"}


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


async def test_binary_upload(page: Page):
    bodies = []

    async def keep_body(route: Route):
        bodies.append(route.request.post_data_buffer)
        await route.continue_()

    await page.route("https://httpbin.org/post", keep_body)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_POST_BYTES)

    assert bodies[0] == bytes([0x00, 0xFF, 0x10, 0x80])


async def test_without_opt_in(page: Page):
    bodies = []

    async def read_body(route: Route):
        bodies.append(route.request.post_data)
        await route.continue_()

    await page.route("https://httpbin.org/post", read_body)

    await page.goto("https://httpbin.org/html")
    await page.evaluate(CALL_POST)

    assert json.loads(bodies[0]) == {"name": "cherry"}
