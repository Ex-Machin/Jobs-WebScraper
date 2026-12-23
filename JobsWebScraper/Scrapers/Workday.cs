using System.Net;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Jobs in Poland from any company that recruits through Workday.
    /// The url looks like https://{tenant}.wd3.myworkdayjobs.com/{site}.
    /// Most sites call the country filter "locationCountry"; pass the name if a site uses another one,
    /// or "" for a site that only has jobs in Poland and so no country filter.
    /// </summary>
    class Workday(string companyName, string countryFilter = "locationCountry") : IScraper
    {
        private const string PolandId = "131d5ac7e3ee4d7b962bdc96e498e412"; // the same for every company
        private const int PageSize = 20; // the most Workday allows
        private const int Retries = 3;

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            string tenant = site.Host.Split('.')[0];
            string api = $"https://{site.Host}/wday/cxs/{tenant}{site.AbsolutePath}/jobs";
            int total = 0;

            do
            {
                var response = await PostAsync(api, new
                {
                    appliedFacets = countryFilter.Length > 0
                        ? new Dictionary<string, string[]> { [countryFilter] = [PolandId] }
                        : new Dictionary<string, string[]>(),
                    limit = PageSize,
                    offset = jobsLink.Count,
                    searchText = ""
                });

                var page = await response.Content.ReadFromJsonAsync<Page>()
                    ?? throw new InvalidOperationException("Workday returned an empty response");
                // Workday gives the total on the first page only; later pages say 0
                if (page.Total > 0)
                {
                    total = page.Total;
                }

                if (page.JobPostings.Count == 0 && jobsLink.Count < total)
                {
                    throw new InvalidOperationException($"Found only {jobsLink.Count} of {total} jobs");
                }

                jobsLink.AddRange(page.JobPostings.Select(posting => new Job
                {
                    Title = posting.Title,
                    Department = "",
                    // some sites leave the location out of the list; the job's address starts with it, e.g. "/job/Poland-Gdansk/..."
                    City = posting.LocationsText ?? posting.ExternalPath.Split('/', StringSplitOptions.RemoveEmptyEntries)[1].Replace('-', ' '),
                    Company = CompanyName,
                    Link = url + posting.ExternalPath,
                    DatePublished = ParsePostedOn(posting.PostedOn),
                    WorkingType = ""
                }));
            }
            while (jobsLink.Count < total);

            return jobsLink;
        }

        /// <summary>Workday answers "429 Too Many Requests" when asked often; waiting a few seconds is enough.</summary>
        private static async Task<HttpResponseMessage> PostAsync(string api, object request)
        {
            for (int attempt = 1; ; attempt++)
            {
                var response = await JobsHttp.Client.PostAsJsonAsync(api, request);

                if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt > Retries)
                {
                    response.EnsureSuccessStatusCode();
                    return response;
                }

                await Task.Delay(TimeSpan.FromSeconds(5 * attempt));
            }
        }

        /// <summary>Reads "Posted Today", "Posted Yesterday" and "Posted 5 Days Ago". "30+ Days" has no exact date.</summary>
        private static DateTime? ParsePostedOn(string? postedOn)
        {
            if (postedOn == "Posted Today") return DateTime.Today;
            if (postedOn == "Posted Yesterday") return DateTime.Today.AddDays(-1);

            var match = Regex.Match(postedOn ?? "", @"^Posted (\d+) Days Ago$");
            return match.Success ? DateTime.Today.AddDays(-int.Parse(match.Groups[1].Value)) : null;
        }

        private record Page(int Total, List<Posting> JobPostings);
        private record Posting(string Title, string ExternalPath, string? LocationsText, string? PostedOn);
    }
}
