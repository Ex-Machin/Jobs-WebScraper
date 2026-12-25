using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;
using OpenQA.Selenium.Support.UI;
using System.Collections.ObjectModel;

namespace JobsWebScraper.Services
{
    public sealed class SeleniumScraper : IDisposable
    {
        // Chrome starts on first use, because some scrapers don't need it
        private readonly Lazy<IWebDriver> _lazyDriver;
        private IWebDriver _driver => _lazyDriver.Value;
        private Actions _actions => new Actions(_driver);
        private IJavaScriptExecutor _ex => (IJavaScriptExecutor)_driver;
        private readonly Random _rnd;

        public SeleniumScraper(bool headless = false)
        {
            var options = new ChromeOptions();

            if (headless)
            {
                options.AddArgument("--headless=new");
                // The headless default is small enough to trigger mobile layouts.
                options.AddArgument("--window-size=1600,1200");
            }

            // In a container (see compose.yaml) Chrome and its driver come from the system's packages,
            // and the container is the sandbox: Chrome's own needs rights a container doesn't give.
            if (Environment.GetEnvironmentVariable("CHROME_BIN") is { Length: > 0 } chrome)
            {
                options.BinaryLocation = chrome;
            }

            if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true")
            {
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
            }

            string? driver = Environment.GetEnvironmentVariable("CHROMEDRIVER_PATH");

            _lazyDriver = new Lazy<IWebDriver>(() => string.IsNullOrEmpty(driver)
                ? new ChromeDriver(options)
                : new ChromeDriver(ChromeDriverService.CreateDefaultService(Path.GetDirectoryName(driver)!, Path.GetFileName(driver)), options));
            _rnd = new Random();
        }

        public string findElementWithPossibleNull(By by, IWebElement el)
        {
            try
            {
                return el.FindElement(by).Text;
            }
            catch
            {
                return "";
            }
        }

        public async Task Navigate(string url)
        {
            await Task.Run(() => _driver.Navigate().GoToUrl(url));
        }

        public async Task<string> GetHtmlAsync(string url)
        {
            await Task.Run(() => _driver.Navigate().GoToUrl(url));
            return _driver.PageSource;
        }

        /// <summary>The page as it is now, after its scripts have run.</summary>
        public string PageSource => _driver.PageSource;

        public void Dispose()
        {
            if (_lazyDriver.IsValueCreated)
            {
                _driver.Quit();
                _driver.Dispose();
            }
        }

        /// <summary>Waits until at least one element matches. Returns an empty list if none appears in time.</summary>
        public async Task<ReadOnlyCollection<IWebElement>> WaitForElementsAsync(By by, int timeoutSeconds = 10)
        {
            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                return await Task.Run(() => wait.Until(d =>
                {
                    var elements = d.FindElements(by);
                    return elements.Count > 0 ? elements : null;
                })) ?? ReadOnlyCollection<IWebElement>.Empty;
            }
            catch (WebDriverTimeoutException)
            {
                return ReadOnlyCollection<IWebElement>.Empty;
            }
        }

        public async Task<IWebElement> WaitForElementAsync(By by, int timeoutSeconds = 10)
        {
            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(timeoutSeconds));
            var el = await Task.Run(() => wait.Until(d => d.FindElement(by)));
            return el;
        }

        public async Task ClickElementAsync(By by, int timeoutSeconds = 10)
        {
            var element = await WaitForElementAsync(by, timeoutSeconds);
            if (element == null)
            {
                throw new Exception($"Element by {by} was not found");
            }
            _ex.ExecuteScript("arguments[0].click();", element);
            _actions.MoveToElement(element).Click();
            int randomSleepTime = _rnd.Next(1, 3) * 1000; // from 1 to 3 seconds
            Thread.Sleep(randomSleepTime);
        }

        public async Task ClickElementAsync(IWebElement element, int timeoutSeconds = 10)
        {
            _ex.ExecuteScript("arguments[0].click();", element);
            _actions.MoveToElement(element).Click();
            int randomSleepTime = _rnd.Next(1, 3) * 1000; // from 1 to 3 seconds
            Thread.Sleep(randomSleepTime);
        }

        public async Task SendKeysAsync(By by, string text)
        {
            var element = await WaitForElementAsync(by);
            await Task.Run(() => element.SendKeys(text));
        }

        public async Task<bool> isPresentInDom(By by, int timeoutSeconds = 10)
        {
            try
            {
                var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(timeoutSeconds));
                await Task.Run(() => wait.Until(d => d.FindElement(by)));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task removeElementFromDOM(By by, int timeoutSeconds = 10)
        {
            var element = await WaitForElementAsync(by, timeoutSeconds);
            _ex.ExecuteScript("arguments[0].remove();", element);
        }

    }
}
