using System.Text.Json;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Reads https://www.lhsystems.pl/pl/career/offers. The offers come from eRecruiter and are
    /// embedded in the page's data as JSON objects that start with "uniqueId".
    /// </summary>
    class LufthansaSystems : IScraper
    {
        public string CompanyName => "Lufthansa Systems";
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            // the data sits inside JavaScript strings, so quotes arrive escaped
            string html = (await JobsHttp.Client.GetStringAsync(url)).Replace("\\\"", "\"");
            var seen = new HashSet<string>();

            foreach (Match match in Regex.Matches(html, "\\{\"uniqueId\":\"[^\"]+\""))
            {
                var offer = ReadObject(html, match.Index);
                if (offer == null || !seen.Add(offer.UniqueId))
                {
                    continue;
                }

                jobsLink.Add(new Job
                {
                    Title = offer.Title,
                    Department = offer.Departments ?? "",
                    City = offer.Location ?? "",
                    Company = CompanyName,
                    Link = offer.SkkUrlStyled ?? offer.SkkUrl,
                    DatePublished = offer.PublishDate,
                    WorkingType = ""
                });
            }

            return jobsLink;
        }

        /// <summary>Reads one JSON object starting at <paramref name="start"/>, or null if it doesn't parse.</summary>
        private static Offer? ReadObject(string text, int start)
        {
            var reader = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(text[start..Math.Min(text.Length, start + 20000)]),
                new JsonReaderOptions { AllowTrailingCommas = true });

            try
            {
                using var document = JsonDocument.ParseValue(ref reader);
                return document.RootElement.Deserialize<Offer>(JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private record Offer(string UniqueId, string Title, string SkkUrl, string? SkkUrlStyled, string? Location, string? Departments, DateTime? PublishDate);
    }
}
