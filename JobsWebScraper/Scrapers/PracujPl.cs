using System.Text.Json;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that publishes its offers on pracuj.pl. The url is the company's employer page,
    /// for example https://pracodawcy.pracuj.pl/company/20311616 or a https://pracodawcy.pracuj.pl/profile/... page.
    /// A "/company/" page lists all the offers itself. A "/profile/" page shows only a preview, so the
    /// offers come from a pracuj.pl search for the company's name, keeping those with its company id.
    /// </summary>
    class PracujPl(string companyName) : IScraper
    {
        private const int MaxPages = 20;
        private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1); // be gentle with the site

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            using var employerPage = await GetPageDataAsync(url);
            var data = employerPage.RootElement.GetProperty("props").GetProperty("pageProps").GetProperty("data");

            if (data.TryGetProperty("companyData", out var companyData))
            {
                var offers = companyData.GetProperty("groupedJobOffersResult");
                AddOffers(offers.GetProperty("groupedOffers"), companyId: null);
                return CheckCount(offers.GetProperty("offersTotalCount").GetInt32());
            }

            var preview = data.GetProperty("offersData").GetProperty("offers");
            int expected = preview.GetProperty("offersTotalCount").GetInt32();
            long? companyId = FindCompanyId(preview);

            if (expected == 0 || companyId == null)
            {
                return jobsLink;
            }

            string name = SearchName(data.GetProperty("profileData").GetProperty("shortName").GetString()!);

            for (int pageNumber = 1; pageNumber <= MaxPages; pageNumber++)
            {
                await Task.Delay(Pause);
                using var searchPage = await GetPageDataAsync($"https://www.pracuj.pl/praca/{Uri.EscapeDataString(name)};kw?pn={pageNumber}");
                var results = FindSearchResults(searchPage.RootElement)
                    ?? throw new InvalidOperationException("pracuj.pl search results were not found on the page");

                var groups = results.GetProperty("groupedOffers");
                AddOffers(groups, companyId);

                if (groups.GetArrayLength() == 0 || pageNumber * 50 >= results.GetProperty("groupedOffersTotalCount").GetInt32())
                {
                    break;
                }
            }

            return CheckCount(expected);
        }

        /// <summary>Adds a job for every location of every offer group, optionally only one company's.</summary>
        private void AddOffers(JsonElement groups, long? companyId)
        {
            foreach (var group in groups.EnumerateArray().Where(g => companyId == null || g.GetProperty("companyId").GetInt64() == companyId))
            {
                string workMode = group.TryGetProperty("workModes", out var modes) && modes.GetArrayLength() > 0 ? modes[0].GetString()! : "";
                DateTime? published = group.TryGetProperty("lastPublicated", out var date) && date.TryGetDateTime(out var parsed) ? parsed : null;

                // one group is one position, with an offer for each location
                foreach (var offer in group.GetProperty("offers").EnumerateArray())
                {
                    jobsLink.Add(new Job
                    {
                        Title = group.GetProperty("jobTitle").GetString()!,
                        Department = "",
                        City = offer.GetProperty("displayWorkplace").GetString() ?? "",
                        Company = CompanyName,
                        Link = offer.GetProperty("offerAbsoluteUri").GetString()!,
                        DatePublished = published,
                        WorkingType = workMode
                    });
                }
            }
        }

        /// <summary>Fails rather than saving a partial list when fewer offers were found than pracuj.pl reports.</summary>
        private List<Job> CheckCount(int expected)
        {
            if (jobsLink.Count < expected)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count} of {expected} offers");
            }

            return jobsLink;
        }

        /// <summary>"PAULA FISH SP.K." -> "paula fish": legal forms in the name make the search miss offers.</summary>
        private static string SearchName(string name)
        {
            string withoutForm = Regex.Replace(name.ToLowerInvariant(),
                @"\b(sp\.?\s*z\.?\s*o\.?\s*o\.?|sp\.?\s*k\.?|sp\.?\s*j\.?|s\.?\s*a\.?|spółka.*|oddział.*)(?=\s|$|[.,])", " ");
            return string.Join(' ', Regex.Replace(withoutForm, @"[^\p{L}\p{N}&]+", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>The page's data, which Next.js embeds as JSON in the "__NEXT_DATA__" script.</summary>
        private static async Task<JsonDocument> GetPageDataAsync(string url)
        {
            var page = await JobsHttp.GetHtmlAsync(url);
            var script = page.DocumentNode.SelectSingleNode("//script[@id='__NEXT_DATA__']")
                ?? throw new InvalidOperationException($"No page data on {url}");
            return JsonDocument.Parse(script.InnerText);
        }

        /// <summary>The company id from the profile's preview offers, or null if it shows none.</summary>
        private static long? FindCompanyId(JsonElement data)
        {
            var match = Regex.Match(data.GetRawText(), "\"companyId\":(\\d+)");
            return match.Success ? long.Parse(match.Groups[1].Value) : null;
        }

        /// <summary>The search page keeps its results in a cached query named "jobOffers".</summary>
        private static JsonElement? FindSearchResults(JsonElement root)
        {
            var queries = root.GetProperty("props").GetProperty("pageProps").GetProperty("dehydratedState").GetProperty("queries");

            foreach (var query in queries.EnumerateArray())
            {
                if (query.GetProperty("queryKey")[0].GetString() == "jobOffers")
                {
                    return query.GetProperty("state").GetProperty("data");
                }
            }

            return null;
        }
    }
}
