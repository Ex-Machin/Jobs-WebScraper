using System.Globalization;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the JSON list behind https://kariera.ergohestia.pl/oferty-pracy/</summary>
    class ErgoHestia : IScraper
    {
        public string CompanyName => "ERGO Hestia";
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            int pages = 1;

            for (int pageNumber = 1; pageNumber <= pages; pageNumber++)
            {
                var page = await JobsHttp.Client.GetFromJsonAsync<Page>($"{url}?page={pageNumber}")
                    ?? throw new InvalidOperationException("ERGO Hestia returned an empty response");
                pages = page.NumPages;

                jobsLink.AddRange(page.OffersData.Select(offer => new Job
                {
                    Title = offer.Title,
                    Department = offer.Region?.Name ?? "",
                    City = offer.Location ?? "",
                    Company = CompanyName,
                    Link = offer.UrlWithLayout ?? offer.Url,
                    DatePublished = DateTime.TryParseExact(offer.PublishDate, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) ? published : null,
                    WorkingType = ""
                }));
            }

            return jobsLink;
        }

        private record Page(
            [property: System.Text.Json.Serialization.JsonPropertyName("num_pages")] int NumPages,
            [property: System.Text.Json.Serialization.JsonPropertyName("offers_data")] List<Offer> OffersData);
        private record Offer(string Title, string Url, string? UrlWithLayout, string? Location, string? PublishDate, Region? Region);
        private record Region(string? Name);
    }
}
