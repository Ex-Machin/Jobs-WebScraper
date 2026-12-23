using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose career site runs on softgarden. The page lists every offer in its
    /// structured data, so no browser is needed. The url is the career site, for example https://wakacjetomy.pl/
    /// </summary>
    class Softgarden(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var page = await JobsHttp.GetHtmlAsync(url);
            var scripts = page.DocumentNode.SelectNodes("//script[@type='application/ld+json']")
                ?? throw new InvalidOperationException("The page has no structured data");

            foreach (var script in scripts)
            {
                using var json = JsonDocument.Parse(script.InnerText);
                var list = FindItemList(json.RootElement);

                if (list == null)
                {
                    continue;
                }

                foreach (var item in list.Value.GetProperty("itemListElement").EnumerateArray())
                {
                    // https://wakacjetomy.pl/jobs/69510732/Head-of-Security/
                    string link = item.GetProperty("url").GetString()!;
                    string slug = link.TrimEnd('/').Split('/')[^1];

                    jobsLink.Add(new Job
                    {
                        Title = item.TryGetProperty("name", out var name) ? name.GetString()! : slug.Replace('-', ' '),
                        Department = "",
                        City = "",
                        Company = CompanyName,
                        Link = link,
                        DatePublished = null,
                        WorkingType = ""
                    });
                }

                return jobsLink;
            }

            throw new InvalidOperationException("The page has no list of jobs");
        }

        /// <summary>The list can be the whole script or sit inside an array or "@graph".</summary>
        private static JsonElement? FindItemList(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                return element.EnumerateArray().Select(FindItemList).FirstOrDefault(found => found != null);
            }

            if (element.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (element.TryGetProperty("@type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "ItemList")
            {
                return element;
            }

            return element.TryGetProperty("@graph", out var graph) ? FindItemList(graph) : null;
        }
    }
}
