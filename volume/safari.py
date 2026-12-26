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
                        def status():
                            return browser.execute_script("""
                                const el=id=>document.getElementById(id);
                                return [el('tip').textContent, el('time').value,
                                        !!document.querySelector('#stage canvas'),
                                        document.visibilityState,
                                        performance.getEntriesByType('resource')
                                         .filter(x=>x.name.includes('.wasm')).map(x=>x.duration)];
                            """)
                        try:
                            result = browser.execute_async_script("""
                                const done=arguments[0];
                                import(document.querySelector('script[type=module]').src)
                                  .then(()=>done('initialized'), e=>done(String(e)+' '+e.stack));
                            """)
                            print("Module status",result)
                            self.assertEqual(result,"initialized")
                            WebDriverWait(browser, 15).until(lambda _: "Click to fire" in status()[0])
                            get("#fire").click()
                            wait.until(lambda _: status()[1] not in ("", "0.000 s"))
                        finally:
                            print("Impact viewer", status())
                    else:
                        self.assertTrue(get("#open").is_enabled())
                    self.assertTrue(browser.execute_script(
                        "return document.documentElement.scrollWidth <= window.innerWidth"))
                    print("Checked", demo)


if __name__ == "__main__":
    unittest.main()

