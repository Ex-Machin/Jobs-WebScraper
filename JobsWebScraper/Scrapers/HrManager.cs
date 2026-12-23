using System.Text.Json;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company whose jobs are in HR-Manager (Talentech). The customer is the name in its job links
    /// ("customer=..."); a group that shares one account can be narrowed to one company's department id
    /// ("DepartmentId=..." in the links). The url is the company's own career page.
    /// </summary>
    class HrManager(string companyName, string customer, int? departmentId = null) : IScraper
    {
        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            string api = $"https://api.hr-manager.net/JobPortal.svc/{customer}/PositionList/json/?incads=false"
                + (departmentId is int id ? $"&depid={id}" : "");
            using var list = JsonDocument.Parse(await JobsHttp.Client.GetStringAsync(api));

            var status = list.RootElement.GetProperty("TransactionStatus");
            if (status.GetProperty("StatusCode").GetInt32() != 0)
            {
                throw new InvalidOperationException($"HR-Manager: {status.GetProperty("Description").GetString()}");
            }

            foreach (var position in list.RootElement.GetProperty("Items").EnumerateArray())
            {
                jobsLink.Add(new Job
                {
                    Title = JobsHttp.CleanText(position.GetProperty("Name").GetString()),
                    Department = "",
                    City = JobsHttp.CleanText(position.GetProperty("WorkPlace").GetString()),
                    Company = CompanyName,
                    Link = position.GetProperty("AdvertisementUrl").GetString() ?? "",
                    DatePublished = ParseDate(position.GetProperty("Published").GetString()),
                    WorkingType = "",
                });
            }

            return jobsLink;
        }

        /// <summary>Dates look like "/Date(1773231022000+0100)/": milliseconds since 1970, in UTC.</summary>
        private static DateTime? ParseDate(string? value)
            => value is not null && Regex.Match(value, @"\((-?\d+)") is { Success: true } match
                ? DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(match.Groups[1].Value)).UtcDateTime
                : null;
    }
}
