import os

import pytest
from playwright.async_api import async_playwright


@pytest.fixture
async def browser():
    async with async_playwright() as playwright:
        browser_type = getattr(playwright, os.environ.get("BROWSER", "chromium"))
        browser = await browser_type.launch(
            headless="HEADED" not in os.environ,
            firefox_user_prefs={"devtools.jsonview.enabled": False},
        )
        yield browser
        await browser.close()


@pytest.fixture
async def context(browser):
    context = await browser.new_context()
    yield context
    await context.close()


@pytest.fixture
async def page(context):
    return await context.new_page()
