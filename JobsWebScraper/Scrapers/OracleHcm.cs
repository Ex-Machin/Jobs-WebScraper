using System.Text.Json;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that recruits through Oracle Recruiting Cloud. The url is the career site, for example
    /// https://ecyq.fa.em2.oraclecloud.com/hcmUI/CandidateExperience/en/sites/CX_1, whose last part is the site's number.
    /// The search's location filter only offers the biggest places, so this reads every job and keeps those
    /// with a location in the country, given as a two-letter code such as "PL".
    /// </summary>
    class OracleHcm(string companyName, string countryCode) : IScraper
    {
        private const int PageSize = 200;

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            var site = new Uri(url);
            string siteNumber = site.AbsolutePath.TrimEnd('/').Split('/')[^1];
            int offset = 0, total;

            do
            {
                string api = $"https://{site.Host}/hcmRestApi/resources/latest/recruitingCEJobRequisitions?onlyData=true"
                    + $"&expand=requisitionList.secondaryLocations&finder=findReqs;siteNumber={siteNumber},limit={PageSize},offset={offset},sortBy=POSTING_DATES_DESC";
                using var response = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(api));
                var result = response.RootElement.GetProperty("items")[0];
                var jobs = result.GetProperty("requisitionList").EnumerateArray().ToList();
                total = result.GetProperty("TotalJobsCount").GetInt32();
                offset += jobs.Count;

                foreach (var job in jobs)
                {
                    var places = job.TryGetProperty("secondaryLocations", out var others) && others.ValueKind == JsonValueKind.Array
                        ? others.EnumerateArray().Select(p => (Country: Text(p, "CountryCode"), Name: Text(p, "Name"))).ToList()
                        : [];
                    places.Insert(0, (Text(job, "PrimaryLocationCountry"), Text(job, "PrimaryLocation")));
                    var inCountry = places.Where(p => p.Country.Equals(countryCode, StringComparison.OrdinalIgnoreCase)).ToList();

                    if (inCountry.Count == 0)
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = Text(job, "Title"),
                        Department = Text(job, "Department"),
                        City = string.Join("; ", inCountry.Select(p => p.Name)),
                        Company = CompanyName,
                        Link = $"{url.TrimEnd('/')}/job/{Text(job, "Id")}",
                        DatePublished = DateTime.TryParse(Text(job, "PostedDate"), out var date) ? date : null,
                        WorkingType = Text(job, "WorkplaceType"),
                    });
                }

                if (jobs.Count == 0)
                {
                    break;
                }
            }
            while (offset < total);

            return jobsLink;
        }

        private static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }
}
