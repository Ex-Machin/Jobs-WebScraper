using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Jobs in Poland from any company that recruits through SmartRecruiters.
    /// The url looks like https://careers.smartrecruiters.com/{companyId}.
    /// </summary>
    class SmartRecruiters(string companyName) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string companyId = new Uri(url).Segments[^1];
            int total;

            do
            {
                var page = await JobsHttp.Client.GetFromJsonAsync<Page>(
                    $"https://api.smartrecruiters.com/v1/companies/{companyId}/postings?country=pl&limit=100&offset={jobsLink.Count}")
                    ?? throw new InvalidOperationException("SmartRecruiters returned an empty response");
                total = page.TotalFound;

                if (page.Content.Count == 0 && jobsLink.Count < total)
                {
                    throw new InvalidOperationException($"Found only {jobsLink.Count} of {total} jobs");
                }

                jobsLink.AddRange(page.Content.Select(posting => new Job
                {
                    Title = posting.Name,
                    Department = posting.Department?.Label ?? "",
                    City = posting.Location.City ?? "",
                    Company = CompanyName,
                    Link = $"https://jobs.smartrecruiters.com/{companyId}/{posting.Id}",
                    DatePublished = posting.ReleasedDate,
                    WorkingType = posting.Location.Remote ? "Remote" : posting.Location.Hybrid ? "Hybrid" : "Onsite"
                }));
            }
            while (jobsLink.Count < total);

            return jobsLink;
        }

        private record Page(int TotalFound, List<Posting> Content);
        private record Posting(string Id, string Name, DateTime? ReleasedDate, Location Location, Department? Department);
        private record Location(string? City, bool Remote, bool Hybrid);
        private record Department(string? Label);
    }
}
