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
    /// skk.erecruiter.pl, or links to its offers there; this reads the whole list straight from
    /// eRecruiter, page by page.
    /// </summary>
    /// <remarks>Pass the list's id when the page only names it from a script, so it can't be found in the page.</remarks>
    class ERecruiter(string companyName, string? list = null) : IScraper
    {
        private const string Site = "https://skk.erecruiter.pl";

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string page = await JobsHttp.Client.GetStringAsync(url);

            // one id per list; a page can show more than one, for example jobs and internships.
            // Pages name the list in the script that loads it, in a placeholder for that script,
            // or only in the links of offers they list themselves.
            var lists = Regex.Matches(page, @"(?:Code\.ashx\?cfg=|skk_cfg_id=[""']|skk\.erecruiter\.pl/Offer\.aspx\?oid=\d+&(?:amp;)?cfg=)([0-9a-fA-F-]{32,36})")
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (list is not null && !lists.Contains(list, StringComparer.OrdinalIgnoreCase))
            {
                lists.Add(list);
            }

            // eRecruiter's career sites (such as schindler.pracujunas.pl) read every offer from one feed;
            // some pages write its slashes as "_~s~"
            var feed = Regex.Match(page, @"offers\.erecruiter\.pl(?:/|\\/|_~s~)skk(?:/|\\/|_~s~)company(?:/|\\/|_~s~)(\d+)(?:/|\\/|_~s~)offers\.json\?hash=([0-9A-Fa-f]+)");

            if (lists.Count == 0 && !feed.Success)
            {
                throw new InvalidOperationException("No eRecruiter offer list on the page");
            }

            var seen = new HashSet<string>();

            if (feed.Success)
            {
                await ReadFeedAsync($"https://offers.erecruiter.pl/skk/company/{feed.Groups[1].Value}/offers.json?hash={feed.Groups[2].Value}", seen);
            }

            foreach (string list in lists)
            {
                await ReadListAsync(list, seen);
            }

            AddLinkedOffers(page, seen);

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

            // rows are counted even when their offer was already read, from the feed or another list
            int rows = AddRows(firstPage, columns, list, seen);

            for (int pageNumber = 2; pageNumber <= pages; pageNumber++)
            {
                rows += AddRows(await GetPageAsync(list, $"grid=rows&pn={pageNumber}"), columns, list, seen);
            }

            if (rows < offers)
            {
                throw new InvalidOperationException($"Found only {rows} of {offers} offers");
            }
        }

        /// <returns>How many offer rows the page had, including offers already read.</returns>
        private int AddRows(HtmlDocument page, List<string> columns, string list, HashSet<string> seen)
        {
            int rows = 0;

            foreach (var row in page.DocumentNode.SelectNodes("//tr[@skkresult='offer']") ?? Enumerable.Empty<HtmlNode>())
            {
                rows++;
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

            return rows;
        }

        private async Task ReadFeedAsync(string feedUrl, HashSet<string> seen)
        {
            using var feed = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(feedUrl));

            foreach (var offer in feed.RootElement.GetProperty("jobs").EnumerateArray())
            {
                string link = Text(offer, "urlWithLayout") is { Length: > 0 } withLayout ? withLayout : Text(offer, "url");
                string offerId = Regex.Match(link, @"[?&]oid=(\d+)").Groups[1].Value;

                if (!seen.Add(offerId.Length > 0 ? offerId : link))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = Text(offer, "title"),
                    Department = offer.TryGetProperty("departments", out var departments) && departments.ValueKind == JsonValueKind.Array
                        ? string.Join(", ", departments.EnumerateArray().Select(d => d.ValueKind == JsonValueKind.Object ? Text(d, "name") : d.ToString()))
                        : "",
                    City = Text(offer, "location"),
                    Company = CompanyName,
                    Link = link,
                    DatePublished = DateTime.TryParse(Text(offer, "publishDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null,
                    WorkingType = "",
                });
            }
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

        /// <summary>
        /// Some pages list offers themselves and link straight to them, and their eRecruiter list
        /// leaves some of those out. Those offers are added with the link's text as the title.
        /// </summary>
        private void AddLinkedOffers(string page, HashSet<string> seen)
        {
            var document = new HtmlDocument();
            document.LoadHtml(page);

            foreach (var link in document.DocumentNode.SelectNodes("//a[contains(@href,'skk.erecruiter.pl/Offer.aspx')]") ?? Enumerable.Empty<HtmlNode>())
            {
                string href = HtmlEntity.DeEntitize(link.GetAttributeValue("href", ""));
                string offerId = Regex.Match(href, @"[?&]oid=(\d+)").Groups[1].Value;
                string title = JobsHttp.CleanText(link);

                if (offerId.Length == 0 || title.Length == 0 || !seen.Add(offerId))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = title,
                    Department = "",
                    City = "",
                    Company = CompanyName,
                    Link = href,
                    DatePublished = null,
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
