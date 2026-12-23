using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Reads every page of https://www.aliorbank.pl/dodatkowe-informacje/kariera/aktualne-oferty-pracy.html
    /// The list is plain HTML, ten offers a page, at ?page=N. The site's order is not stable between pages
    /// (many offers share a date), so an offer can show up twice and another can be missed in one run.
    /// </summary>
    class Alior : IScraper
    {
        // the site stops answering for a while when asked for many pages too quickly
        private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            var seen = new HashSet<string>();
            int pages = 1;

            for (int pageNumber = 1; pageNumber <= pages; pageNumber++)
            {
                if (pageNumber > 1)
                {
                    await Task.Delay(Pause);
                }

                var page = await JobsHttp.GetHtmlAsync($"{url}?page={pageNumber}");

                // the pager says "strona 2 z 23" (page 2 of 23)
                pages = Regex.Matches(page.DocumentNode.InnerHtml, @"z (\d+)</span>")
                    .Select(m => int.Parse(m.Groups[1].Value))
                    .DefaultIfEmpty(1)
                    .Max();

                foreach (var row in page.DocumentNode.SelectNodes("//tbody/tr[.//a[contains(@class, 'job-link')]]") ?? Enumerable.Empty<HtmlNode>())
                {
                    var link = row.SelectSingleNode(".//a[contains(@class, 'job-link')]")!;
                    string href = new Uri(site, link.GetAttributeValue("href", "")).ToString();

                    if (!seen.Add(href))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = JobsHttp.CleanText(link),
                        Department = JobsHttp.CleanText(row.SelectSingleNode(".//td[contains(@class, 'job-category')]")),
                        City = JobsHttp.CleanText(row.SelectSingleNode(".//td[contains(@class, 'job-location')]")),
                        Company = CompanyName,
                        Link = href,
                        DatePublished = DateTime.TryParseExact(JobsHttp.CleanText(row.SelectSingleNode(".//td[contains(@class, 'job-date')]")),
                            "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                        WorkingType = "",
                    });
                }
            }

            return jobsLink;
        }

        public string CompanyName => "Alior";
    }
}
