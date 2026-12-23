using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>Reads GlobalLogic's jobs in Poland from https://www.globallogic.com/pl/career-search-page/</summary>
    class GlobalLogic : IScraper
    {
        private const int MaxPages = 100;

        public string CompanyName => "GlobalLogic";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            int total = int.MaxValue;

            for (int pageNumber = 1; pageNumber <= MaxPages && jobsLink.Count < total; pageNumber++)
            {
                string address = pageNumber == 1 ? url : $"{url}page/{pageNumber}/";
                var page = await JobsHttp.GetHtmlAsync($"{address}?keywords=&location=poland");

                // "93 Otwarte stanowiska"
                var count = Regex.Match(JobsHttp.CleanText(page.DocumentNode.SelectSingleNode("//div[@class='career_open_roles_tag']")), @"\d+");
                total = count.Success ? int.Parse(count.Value) : 0;

                var boxes = page.DocumentNode.SelectNodes("//div[contains(@class, 'career_filter_result')]/a[@class='job_box']");
                if (boxes == null)
                {
                    break;
                }

                foreach (var box in boxes)
                {
                    var locations = box.SelectNodes(".//span[@class='job_location']")?.Select(JobsHttp.CleanText).ToList() ?? [];

                    jobsLink.Add(new Job
                    {
                        // "DevOps Engineer (IRC308439) IRC308439": drop the repeated reference number
                        Title = Regex.Replace(JobsHttp.CleanText(box.SelectSingleNode(".//h4")), @"\s+IRC\d+$", ""),
                        Department = "",
                        City = string.Join(", ", locations.Where(location => location != "Poland").DefaultIfEmpty("Poland")),
                        Company = CompanyName,
                        Link = box.GetAttributeValue("href", ""),
                        DatePublished = null,
                        WorkingType = JobsHttp.CleanText(box.SelectSingleNode(".//span[@class='job_tag']"))
                    });
                }
            }

            if (jobsLink.Count < total && total != int.MaxValue)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count} of {total} jobs");
            }

            return jobsLink;
        }
    }
}
