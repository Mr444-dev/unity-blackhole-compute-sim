"""Manual cross-project smoke check of public portfolio deployments on macOS."""
import unittest
from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait

BASE = "https://portfolio.michaelrusinek.workers.dev/demos/"


class PublicDemos(unittest.TestCase):
    def test_safari(self):
        with webdriver.Safari() as browser:
            print(browser.capabilities["browserVersion"])
            browser.set_page_load_timeout(35)
            browser.implicitly_wait(5)
            wait = WebDriverWait(browser, 12)

            def get(selector):
                return browser.find_element(By.CSS_SELECTOR, selector)

            for demo in ("blackhole-simulation", "arcglass-engine", "omnitwin",
                         "procurescope", "blackbox/session.html", "lab"):
                with self.subTest(demo=demo):
                    browser.get("https://mr444-dev.github.io/QuantumBody/lab/" if demo == "lab"
                                else BASE + demo + ("" if demo.endswith(".html") else "/"))
                    if demo == "blackhole-simulation":
                        video = get("#volume video")
                        browser.execute_script("arguments[0].muted=true; arguments[0].play()", video)
                        wait.until(lambda _: video.get_property("currentTime") > 0)
                        get("#cloud input")
                    elif demo == "arcglass-engine":
                        get("#orbit").click()
                        self.assertTrue(get("#save").is_enabled())
                    elif demo == "omnitwin":
                        browser.execute_script(
                            "const c=arguments[0]; c.value='5'; "
                            "for(const e of ['input','change']) c.dispatchEvent(new Event(e,{bubbles:true}))",
                            get("#client"))
                        wait.until(lambda _: "833" in get("#a").text)
                    elif demo == "procurescope":
                        get("[data-panel=quality]").click()
                        wait.until(lambda _: get("#rule").is_displayed())
                    elif demo == "lab":
                        print("Impact viewer", get("#tip").get_property("textContent"))
                        wait.until(lambda _: "Click to fire" in get("#tip").get_property("textContent"))
                        get("#fire").click()
                        wait.until(lambda _: get("#time").get_property("value") not in ("", "0.000 s"))
                    else:
                        self.assertTrue(get("#open").is_enabled())
                    self.assertTrue(browser.execute_script(
                        "return document.documentElement.scrollWidth <= window.innerWidth"))
                    print("Checked", demo)


if __name__ == "__main__":
    unittest.main()

