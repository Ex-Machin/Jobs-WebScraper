using System.Text.Json.Serialization;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Jobs in Poland from any company that recruits through Workable.
    /// The url looks like https://apply.workable.com/{account}.
    /// </summary>
    class Workable(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string account = new Uri(url).Segments[^1];

            // returns every job at once
            var response = await JobsHttp.Client.GetFromJsonAsync<Account>(
                $"https://apply.workable.com/api/v1/widget/accounts/{account}")
                ?? throw new InvalidOperationException("Workable returned an empty response");

            jobsLink.AddRange(response.Jobs.Where(posting => posting.Country == "Poland").Select(posting => new Job
            {
                Title = posting.Title,
                Department = posting.Department ?? "",
                City = posting.City ?? "",
                Company = CompanyName,
                Link = posting.Url,
                DatePublished = posting.PublishedOn,
                WorkingType = posting.Telecommuting ? "Remote" : ""
            }));

            return jobsLink;
        }

        private record Account(List<Posting> Jobs);
        private record Posting(string Title, string Url, string? Department, string? City, string? Country, bool Telecommuting,
            [property: JsonPropertyName("published_on")] DateTime? PublishedOn);
    }
}
