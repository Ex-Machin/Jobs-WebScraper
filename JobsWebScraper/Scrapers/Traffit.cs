using System.Text.Json;
using System.Text.Json.Serialization;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through Traffit, read from its public API.
    /// The url is the career page, for example https://clickmeeting.traffit.com/career/
    /// </summary>
    class Traffit(string companyName) : IScraper
    {
        private const int PageSize = 50;

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string api = new Uri(new Uri(url), "/public/job_posts/published").ToString();

            for (int pageNumber = 1; ; pageNumber++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, api);
                request.Headers.Add("X-Request-Page-Size", PageSize.ToString());
                request.Headers.Add("X-Request-Current-Page", pageNumber.ToString());

                using var response = await JobsHttp.Client.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var posts = await response.Content.ReadFromJsonAsync<List<Post>>() ?? [];

                jobsLink.AddRange(posts.Select(post => new Job
                {
                    Title = post.Advert.Name,
                    Department = "",
                    City = post.Advert.Locations?.FirstOrDefault()?.Locality ?? "",
                    Company = CompanyName,
                    Link = post.Url,
                    DatePublished = DateTime.TryParse(post.ValidStart, out var published) ? published : null,
                    WorkingType = ""
                }));

                if (posts.Count < PageSize)
                {
                    return jobsLink;
                }
            }
        }

        private record Post(string Url, [property: JsonPropertyName("valid_start")] string? ValidStart, Advert Advert);
        private record Advert(string Name, List<Location>? Locations);
        private record Location(string? Locality);
    }
}
