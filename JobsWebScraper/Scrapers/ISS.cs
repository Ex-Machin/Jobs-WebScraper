using JobsWebScraper.Services;
using OpenQA.Selenium;
using System.Collections.ObjectModel;
using JobsWebScraper.Models;

namespace JobsWebScraper.Scrapers
{
    class ISS : IScraper
    {
        public List<Job> jobsLink { get; } = new List<Job>();
        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            await scraper.GetHtmlAsync(url);

            // remove parent of shadow DOM element to unblock the view
            if (await scraper.isPresentInDom(By.Id("usercentrics-cmp-ui"), 5))
            {
                await scraper.removeElementFromDOM(By.Id("usercentrics-cmp-ui"));
            }

            var lastPagerEl = await scraper.WaitForElementAsync(By.XPath(".//a[@class='skk_pager_last']"));
            int lastPagerCount = Int32.Parse(lastPagerEl.Text) - 1;

            ReadOnlyCollection<IWebElement> jobsList = await scraper.WaitForElementsAsync(By.XPath(".//tr[@class='skk_row_odd'] | .//tr[@class='skk_row_even']"));

            foreach (var job in jobsList)
            {
                var columns = job.FindElements(By.TagName("td"));
                string title = columns[0].GetAttribute("textContent");
                var department = columns[1].GetAttribute("textContent");
                var city = columns[3].GetAttribute("textContent");
                string link = ""; // to extract
                DateTime? datePublished = null;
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

            foreach (int _ in Enumerable.Range(1, lastPagerCount))
            {
                await scraper.ClickElementAsync(By.XPath(".//a[@class='skk_pager_next']"));
                jobsList = await scraper.WaitForElementsAsync(By.XPath(".//tr[@class='skk_row_odd'] | .//tr[@class='skk_row_even']"));

                foreach (var job in jobsList)
                {
                    var columns = job.FindElements(By.TagName("td"));
                    string title = columns[0].GetAttribute("textContent");
                    var department = columns[1].GetAttribute("textContent");
                    var city = columns[3].GetAttribute("textContent");
                    string link = ""; // to extract
                    DateTime? datePublished = null;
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

            return jobsLink;
        }
    }
}