using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career page shows an eRecruiter offer list, for example
    /// https://www.orlen.pl/pl/kariera/oferty-pracy. The page loads the list with a script from
    /// skk.erecruiter.pl; this reads the same list straight from eRecruiter, page by page.
    /// </summary>
    class ERecruiter(string companyName) : IScraper
    {
        private const string Site = "https://skk.erecruiter.pl";

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string page = await JobsHttp.Client.GetStringAsync(url);

            // one id per list; a page can show more than one, for example jobs and internships
            var lists = Regex.Matches(page, @"skk\.erecruiter\.pl/Code\.ashx\?cfg=([0-9a-fA-F-]{32,36})")
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (lists.Count == 0)
            {
                throw new InvalidOperationException("No eRecruiter offer list on the page");
            }

            var seen = new HashSet<string>();

            foreach (string list in lists)
            {
                await ReadListAsync(list, seen);
            }

            return jobsLink;
        }

        private async Task ReadListAsync(string list, HashSet<string> seen)
        {
            // the first page comes with the column headers and a hidden row with the totals
            var firstPage = await GetPageAsync(list, "grid=all");
            var columns = firstPage.DocumentNode.SelectNodes("//th")?.Select(th => th.GetAttributeValue("name", "")).ToList()
                ?? throw new InvalidOperationException("The eRecruiter list has no columns");
            var totals = firstPage.DocumentNode.SelectSingleNode("//tr[@tp]")
                ?? throw new InvalidOperationException("The eRecruiter list has no totals");
            int pages = totals.GetAttributeValue("tp", 1);
            int offers = totals.GetAttributeValue("tr", 0);
            int before = jobsLink.Count;

            AddRows(firstPage, columns, list, seen);

            for (int pageNumber = 2; pageNumber <= pages; pageNumber++)
            {
                AddRows(await GetPageAsync(list, $"grid=rows&pn={pageNumber}"), columns, list, seen);
            }

            if (jobsLink.Count - before < offers)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count - before} of {offers} offers");
            }
        }

        private void AddRows(HtmlDocument page, List<string> columns, string list, HashSet<string> seen)
        {
            foreach (var row in page.DocumentNode.SelectNodes("//tr[@skkresult='offer']") ?? Enumerable.Empty<HtmlNode>())
            {
                string offerId = row.GetAttributeValue("offerid", "");
                if (!seen.Add(offerId))
                {
                    continue;
                }

                var cells = row.SelectNodes("td")!.Select(td => JobsHttp.CleanText(td)).ToList();
                string Cell(string name) => columns.IndexOf(name) is int i and >= 0 && i < cells.Count ? cells[i] : "";
                string AnyCell(string prefix) => columns.Select((name, i) => (name, i))
                    .Where(c => c.name.StartsWith(prefix) && c.i < cells.Count).Select(c => cells[c.i]).FirstOrDefault() ?? "";

                jobsLink.Add(new Job
                {
                    Title = Cell("skk_col_job_title"),
                    Department = Cell("skk_col_department") is { Length: > 0 } department ? department : AnyCell("skk_col_additional_field"),
                    City = Cell("skk_col_work_place") is { Length: > 0 } place ? place : Cell("skk_col_region"),
                    Company = CompanyName,
                    // the offer page needs all of the row's ids, or it says the offer has expired
                    Link = $"{Site}/Offer.aspx?oid={offerId}&cfg={list}"
                        + $"&ejoId={row.GetAttributeValue("externaljobofferid", "")}"
                        + $"&ejorId={row.GetAttributeValue("externaljobofferregionid", "")}"
                        + $"&comId={row.GetAttributeValue("comid", "")}",
                    DatePublished = DateTime.TryParseExact(Cell("skk_col_publish_date"), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                        ? date
                        : null,
                    WorkingType = "",
                });
            }
        }

        /// <summary>eRecruiter answers with JSONP: ({"htm":"..."}), where htm holds table rows.</summary>
        private static async Task<HtmlDocument> GetPageAsync(string list, string arguments)
        {
            string response = (await JobsHttp.Client.GetStringAsync($"{Site}/GetHtml.ashx?cfg={list}&{arguments}")).Trim();
            using var json = JsonDocument.Parse(response.TrimStart('(').TrimEnd(')', ';'));

            var page = new HtmlDocument();
            // rows on their own need a table around them to be read as rows
            string html = json.RootElement.GetProperty("htm").GetString() ?? "";
            page.LoadHtml(html.TrimStart().StartsWith("<tr", StringComparison.OrdinalIgnoreCase) ? $"<table><tbody>{html}</tbody></table>" : html);
            return page;
        }
    }
}
