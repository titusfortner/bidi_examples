import pytest

pytestmark = pytest.mark.xfail(
    strict=True,
    reason="pending: Selenium Python does not implement decision record 18279 yet (SeleniumHQ/selenium#18051)",
)

CALL_HEADERS = "return fetch('/headers', {headers: {'X-App-Version': '1.0'}}).then(response => response.json())"


def test_add_header(driver):
    # Expected API:
    # driver.network.add_request_handler(
    #     ["https://httpbin.org/headers"],
    #     lambda request: request.add_header("Authorization", "Bearer token-123"),
    # )

    driver.get("https://httpbin.org/html")
    headers = driver.execute_script(CALL_HEADERS)["headers"]

    assert headers.get("Authorization") == "Bearer token-123"


def test_remove_header(driver):
    # Expected API:
    # driver.network.add_request_handler(
    #     ["https://httpbin.org/headers"],
    #     lambda request: request.remove_header("X-App-Version"),
    # )

    driver.get("https://httpbin.org/html")
    headers = driver.execute_script(CALL_HEADERS)["headers"]

    assert "X-App-Version" not in headers


def test_replace_header(driver):
    # Expected API:
    # driver.network.add_request_handler(
    #     ["https://httpbin.org/headers"],
    #     lambda request: request.add_header("X-App-Version", "2.0"),
    # )

    driver.get("https://httpbin.org/html")
    headers = driver.execute_script(CALL_HEADERS)["headers"]

    assert headers.get("X-App-Version") == "2.0"
