using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads the job offers of https://collabmgmt.pl/career-page/ from its WordPress API.</summary>
    class CollabManagement : IScraper
    {
        public string CompanyName => "Collab Management";
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string api = new Uri(new Uri(url), "/wp-json/wp/v2/job-offer?per_page=100").ToString();
            var offers = await JobsHttp.Client.GetFromJsonAsync<List<Offer>>(api) ?? [];

            jobsLink.AddRange(offers.Select(offer => new Job
            {
                Title = JobsHttp.CleanText(offer.Title.Rendered),
                Department = "",
                City = "",
                Company = CompanyName,
                Link = offer.Link,
                DatePublished = offer.Date,
                WorkingType = ""
            }));

            return jobsLink;
        }

        private record Offer(string Link, DateTime? Date, RenderedText Title);
        private record RenderedText(string Rendered);
    }
}
