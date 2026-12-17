using JobsWebScraper.Services;
using OpenQA.Selenium;
using System.Collections.ObjectModel;
using JobsWebScraper.Models;
using System.Globalization;

namespace JobsWebScraper.Scrapers
{
    class Hiab : IScraper
    {
        public List<Job> jobsLink { get; } = new List<Job>();

        private async Task ScrapePage(SeleniumScraper scraper)
        {
            ReadOnlyCollection<IWebElement> jobsList = await scraper.WaitForElementsAsync(By.XPath(".//table[@id='searchresults']//tbody//tr"));

            foreach (IWebElement job in jobsList)
            {
                var heading = job.FindElement(By.ClassName("jobTitle-link"));
                string title = heading.Text;
                string department = job.FindElement(By.XPath(".//td[contains(@class, 'colFacility')]")).Text;
                // each row also holds a hidden copy for phones, so read the table column
                var city = job.FindElement(By.XPath(".//td[contains(@class, 'colLocation')]")).Text;
                string link = heading.GetAttribute("href") ?? "";
                // the date is only in the hidden copy, and Text is empty for hidden elements
                string dateText = job.FindElement(By.ClassName("jobDate")).GetAttribute("textContent")?.Trim() ?? "";
                DateTime? datePublished = null;
                if (DateTime.TryParseExact(dateText, "d MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                {
                    datePublished = parsedDate;
                }
                string workingType = "";

                Job newJob = new Job
                {
                    Title = title,
                    Department = department,
                    City = city,
                    Company = this.GetType().Name,
                    Link = link,
                    DatePublished = datePublished,
                    WorkingType = workingType
                };

                jobsLink.Add(newJob);
            }
        }

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            await scraper.GetHtmlAsync(url);

            // skip first active class and arrows elements
            var pagination = await scraper.WaitForElementsAsync(By.XPath(".//ul[@class='pagination']//li[not(class='active') and @class=' ']//a"));

            // after each click it updates the DOM, so we will cache the links
            var hrefs = pagination.Select(h => h.GetAttribute("href")).ToList();

            await ScrapePage(scraper);

            foreach (string href in hrefs)
            {
                await scraper.Navigate(href);

                await ScrapePage(scraper);
            }

            return jobsLink;
        }
    }
}