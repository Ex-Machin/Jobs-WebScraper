using System.Globalization;
using System.Net;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through Elevato, for example https://qloc.elevato.net/
    /// The next page is a form post that has to carry the previous page's hidden fields.
    /// </summary>
    class Elevato(string companyName) : IScraper
    {
        private const string Pager = "ctl00$ContentPlaceHolder1$JobOffersList1$CollectionPager1";
        private const int MaxPages = 100;

        public bool CanBeEmpty => true;

        public string CompanyName => companyName;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            using var client = JobsHttp.CreateClient(new CookieContainer());
            var page = await JobsHttp.GetHtmlAsync(url, client);

            for (int pageNumber = 2; ; pageNumber++)
            {
                foreach (var row in page.DocumentNode.SelectNodes("//tr[@class='GvFEListRow']") ?? Enumerable.Empty<HtmlNode>())
                {
                    var title = row.SelectSingleNode(".//h2/a");

                    jobsLink.Add(new Job
                    {
                        Title = JobsHttp.CleanText(title),
                        Department = "",
                        City = JobsHttp.CleanText(row.SelectSingleNode(".//span[contains(@id, 'LbJobOfferLocation')]")),
                        Company = CompanyName,
                        Link = title.GetAttributeValue("href", ""),
                        DatePublished = DateTime.TryParseExact(JobsHttp.CleanText(row.SelectSingleNode(".//span[@class='Date']")), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) ? published : null,
                        WorkingType = ""
                    });
                }

                bool hasNextPage = page.DocumentNode.InnerHtml.Contains($"{Pager}','{pageNumber}'") ||
                                   page.DocumentNode.InnerHtml.Contains($"{Pager}&#39;,&#39;{pageNumber}&#39;");
                if (!hasNextPage || pageNumber > MaxPages)
                {
                    return jobsLink;
                }

                var form = page.DocumentNode.SelectNodes("//input[@type='hidden' and @name]")!
                    .ToDictionary(input => input.GetAttributeValue("name", ""), input => HtmlEntity.DeEntitize(input.GetAttributeValue("value", "")));
                form["__EVENTTARGET"] = Pager;
                form["__EVENTARGUMENT"] = pageNumber.ToString();

                var response = await client.PostAsync(url, new FormUrlEncodedContent(form));
                response.EnsureSuccessStatusCode();
                page = new HtmlDocument();
                page.LoadHtml(await response.Content.ReadAsStringAsync());
            }
        }
    }
}
