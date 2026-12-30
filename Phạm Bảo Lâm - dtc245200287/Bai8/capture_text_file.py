"""Screenshot an actual command-output text file in headless Chrome.

Usage: python capture_text_file.py input.txt output.png
"""

import sys
from pathlib import Path

from selenium import webdriver
from selenium.webdriver.chrome.options import Options


def main() -> None:
    source = Path(sys.argv[1]).resolve()
    output = Path(sys.argv[2]).resolve()
    options = Options()
    options.binary_location = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
    options.add_argument("--headless=new")
    options.add_argument("--no-first-run")
    options.add_argument("--disable-extensions")
    driver = webdriver.Chrome(options=options)
    try:
        driver.set_window_size(1440, int(sys.argv[3]) if len(sys.argv) > 3 else 900)
        driver.get(source.as_uri())
        driver.save_screenshot(str(output))
        print(f"Captured {source.name} -> {output.name}")
    finally:
        driver.quit()


if __name__ == "__main__":
    main()
