"""Capture genuine RabbitMQ Management screenshots from the local Bai8 container.

Run with: python capture_rabbit_ui.py overview|connections|queues output.png
The Bai8 Compose override maps the management UI to port 15676.
"""

import sys
from pathlib import Path

from selenium import webdriver
from selenium.webdriver.chrome.options import Options
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait


def main() -> None:
    section, output = sys.argv[1], Path(sys.argv[2]).resolve()
    if section not in {"overview", "connections", "queues"}:
        raise ValueError(section)

    options = Options()
    options.binary_location = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
    options.add_argument("--headless=new")
    options.add_argument("--no-first-run")
    options.add_argument("--disable-extensions")
    driver = webdriver.Chrome(options=options)
    try:
        driver.set_window_size(1440, 1000)
        driver.get("http://127.0.0.1:15676/")
        driver.find_element(By.NAME, "username").send_keys("guest")
        driver.find_element(By.NAME, "password").send_keys("guest")
        driver.find_element(By.CSS_SELECTOR, "input[type=submit]").click()
        WebDriverWait(driver, 15).until(lambda d: "Overview" in d.page_source)
        driver.get(f"http://127.0.0.1:15676/#/{section}")
        WebDriverWait(driver, 15).until(
            lambda d: "rabbit@rmq-dtc245200287" in d.page_source
        )
        if section == "queues" and len(sys.argv) > 3:
            expected = sys.argv[3]
            WebDriverWait(driver, 15).until(
                lambda d: any(
                    "edusubmit.grading.jobs" in row.text
                    and expected in row.text.split()
                    for row in d.find_elements(By.CSS_SELECTOR, "tr")
                )
            )
        output.parent.mkdir(parents=True, exist_ok=True)
        driver.save_screenshot(str(output))
        print(f"Captured {section}: {output.name}")
    finally:
        driver.quit()


if __name__ == "__main__":
    main()
