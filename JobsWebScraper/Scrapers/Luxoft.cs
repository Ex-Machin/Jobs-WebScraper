using System.Text.Json;
using HtmlAgilityPack;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads Luxoft's jobs in Poland from https://career.luxoft.com/jobs/poland-jobs, page by page.</summary>
    class Luxoft : IScraper
    {
        private const int MaxPages = 100;

        public string CompanyName => "Luxoft";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            var seen = new HashSet<string>();

            for (int pageNumber = 1; pageNumber <= MaxPages; pageNumber++)
            {
                var response = await JobsHttp.Client.GetAsync($"{url}?page={pageNumber}");

                // past the last page the site answers "not found"
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound && pageNumber > 1)
                {
                    break;
                }

                response.EnsureSuccessStatusCode();
                var page = new HtmlDocument();
                page.LoadHtml(await response.Content.ReadAsStringAsync());
                // every job carries its details as JSON in a "data-job" attribute, twice
                var buttons = page.DocumentNode.SelectNodes("//*[@data-job]");
                int before = jobsLink.Count;

                foreach (var button in buttons ?? Enumerable.Empty<HtmlNode>())
                {
                    var job = JsonSerializer.Deserialize<LuxoftJob>(HtmlEntity.DeEntitize(button.GetAttributeValue("data-job", "")), JsonSerializerOptions.Web)!;

                    if (!seen.Add(job.Url))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = job.Title,
                        Department = job.Subtitle ?? "",
                        City = job.City ?? "",
                        Company = CompanyName,
                        Link = new Uri(site, job.Url).ToString(),
                        DatePublished = null,
                        WorkingType = ""
                    });
                }

                // stop as well if a page brings nothing new
                if (jobsLink.Count == before)
                {
                    break;
                }
            }

            return jobsLink;
        }

        private record LuxoftJob(string Title, string? Subtitle, string? City, string Url);
    }
}
