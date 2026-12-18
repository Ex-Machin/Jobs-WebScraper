using JobsWebScraper.Services;
using OpenQA.Selenium;
using System.Collections.ObjectModel;
using System.Globalization;
using JobsWebScraper.Models;

namespace JobsWebScraper.Scrapers
{
    class Marsh : IScraper
    {
        public List<Job> jobsLink { get; } = new List<Job>();
        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            int total = int.MaxValue;
            int emptyPages = 0;

            // Open each page by its address: clicking "next" reloads the page while it is being read.
            while (jobsLink.Count < total)
            {
                await scraper.Navigate($"{url}?from={jobsLink.Count}&s=1");

                ReadOnlyCollection<IWebElement> jobsList = await scraper.WaitForElementsAsync(By.XPath(".//li[contains(@class, 'jobs-list-item')]"));

                // the page sometimes doesn't render, so try it again before giving up
                if (jobsList.Count == 0)
                {
                    if (++emptyPages == 3)
                    {
                        throw new InvalidOperationException($"Stopped after {jobsLink.Count} jobs, the next page stayed empty");
                    }

                    continue;
                }

                foreach (IWebElement job in jobsList)
                {
                    var heading = job.FindElement(By.XPath(".//span[@role='heading']"));
                    string title = heading.FindElement(By.ClassName("au-target")).Text;
                    string department = job.FindElement(By.ClassName("job-category")).Text.Split('\n').Last();
                    var city = job.FindElement(By.ClassName("job-location")).Text.Split('\n').Last();
                    string link = heading.FindElement(By.TagName("a")).GetAttribute("href") ?? "";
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

                var totalElement = await scraper.WaitForElementAsync(By.ClassName("result-count"));
                total = int.Parse(totalElement.Text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
            }

            return jobsLink;
        }
    }
}