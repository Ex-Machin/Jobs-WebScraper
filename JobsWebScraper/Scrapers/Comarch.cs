using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Reads the offers on https://kariera.comarch.pl/praca/. The page shows the first ten and loads the
    /// rest from its own address with "pageAction=getOffers", fifty at a time.
    /// </summary>
    class Comarch : IScraper
    {
        private const int PageSize = 50;

        public string CompanyName => "Comarch";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            int pages = 1, total = 0;

            for (int pageNumber = 1; pageNumber <= pages; pageNumber++)
            {
                using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync($"{url}?pageAction=getOffers&page={pageNumber}&limit={PageSize}"));
                pages = response.RootElement.GetProperty("totalPages").GetInt32();
                total = response.RootElement.GetProperty("totalResults").GetInt32();

                foreach (var offer in response.RootElement.GetProperty("results").EnumerateArray())
                {
                    jobsLink.Add(new Job
                    {
                        Title = Text(offer, "title"),
                        Department = Text(offer, "profile_label"),
                        City = string.Join(", ", offer.GetProperty("locations").EnumerateArray().Select(l => Text(l, "title"))),
                        Company = CompanyName,
                        Link = new Uri(site, Text(offer, "url_path")).ToString(),
                        DatePublished = DateTime.TryParse(Text(offer, "date_publish"), out var date) ? date : null,
                        WorkingType = "",
                    });
                }
            }

            if (jobsLink.Count < total)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count} of {total} offers");
            }

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
