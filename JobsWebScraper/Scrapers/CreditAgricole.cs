using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the offers table on https://www.credit-agricole.pl/kariera, page by page.</summary>
    class CreditAgricole : IScraper
    {
        private const int MaxPages = 100;

        public string CompanyName => "Credit Agricole";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var seen = new HashSet<string>();

            for (int pageNumber = 1; pageNumber <= MaxPages; pageNumber++)
            {
                var page = await JobsHttp.GetHtmlAsync($"{url}?page={pageNumber}");
                var rows = page.DocumentNode.SelectNodes("//tr[contains(@class, 'cacareer-offers__row')]");

                if (rows == null)
                {
                    break;
                }

                int before = jobsLink.Count;

                foreach (var row in rows)
                {
                    var link = row.SelectSingleNode(".//td[contains(@class, 'job')]/a");
                    // the link also holds the department and city, so take only its own text
                    string title = JobsHttp.CleanText(string.Concat(link.ChildNodes.Where(n => n.NodeType == HtmlAgilityPack.HtmlNodeType.Text).Select(n => n.InnerText)));

                    string href = HtmlAgilityPack.HtmlEntity.DeEntitize(link.GetAttributeValue("href", ""));
                    if (!seen.Add(href))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = title,
                        Department = JobsHttp.CleanText(link.SelectSingleNode(".//span[contains(@class, 'job__dept')]")),
                        City = JobsHttp.CleanText(link.SelectSingleNode(".//span[contains(@class, 'job__city')]")),
                        Company = CompanyName,
                        Link = href,
                        DatePublished = null,
                        WorkingType = ""
                    });
                }

                // past the last page the site repeats the last one
                if (jobsLink.Count == before)
                {
                    break;
                }
            }

            return jobsLink;
        }
    }
}
