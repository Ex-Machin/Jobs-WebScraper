using System.Text.Json;
using System.Text.RegularExpressions;
using JobsWebScraper.Models;
using JobsWebScraper.Services;

namespace JobsWebScraper.Scrapers
{
    /// <summary>
    /// Any company that publishes its offers on pracuj.pl. The url is the company's employer page,
    /// for example https://pracodawcy.pracuj.pl/company/20311616 or a https://pracodawcy.pracuj.pl/profile/... page.
    /// A "/company/" page lists all the offers itself. A "/profile/" page can belong to a group of companies
    /// and shows only a preview, so unless the preview is complete the offers come from pracuj.pl searches
    /// for the group's company names, keeping those from the group's companies.
    /// </summary>
    class PracujPl(string companyName) : IScraper
    {
        private const int MaxPages = 20;
        private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1); // be gentle with the site

        public string CompanyName => companyName;
        public bool CanBeEmpty => true;
        public List<Job> jobsLink { get; } = new List<Job>();

        /// <summary>Offer links already added: searches for different names can return the same offer.</summary>
        private readonly HashSet<string> _seen = [];

        /// <summary>True when a search had more pages than MaxPages, so the count can't be reached.</summary>
        private bool _cutShort;

        public async Task<List<Job>> Scrape(string url, SeleniumScraper scraper)
        {
            using var employerPage = await GetPageDataAsync(url);
            var data = employerPage.RootElement.GetProperty("props").GetProperty("pageProps").GetProperty("data");

            if (data.TryGetProperty("companyData", out var companyData))
            {
                var offers = companyData.GetProperty("groupedJobOffersResult");
                AddOffers(offers.GetProperty("groupedOffers"), companyIds: null);
                return CheckCount(offers.GetProperty("offersTotalCount").GetInt32());
            }

            var preview = data.GetProperty("offersData").GetProperty("offers");
            var previewGroups = preview.GetProperty("groupedOffers");
            int expected = preview.GetProperty("offersTotalCount").GetInt32();

            if (previewGroups.GetArrayLength() >= preview.GetProperty("groupedOffersTotalCount").GetInt32())
            {
                AddOffers(previewGroups, companyIds: null);
                return CheckCount(expected);
            }

            var companies = RelatedCompanies(data);
            // without related companies, the preview's own offers say which company ids are the profile's
            var companyIds = companies.Any(c => c.Id != 0)
                ? companies.Select(c => c.Id).ToHashSet()
                : previewGroups.EnumerateArray().Select(g => g.GetProperty("companyId").GetInt64()).ToHashSet();

            foreach (string term in SearchTerms(companies))
            {
                await SearchAsync(term, companyIds);
            }

            return CheckCount(expected);
        }

        /// <summary>Goes through every page of a pracuj.pl keyword search, keeping the offers of the given companies.</summary>
        private async Task SearchAsync(string term, HashSet<long> companyIds)
        {
            for (int pageNumber = 1; pageNumber <= MaxPages; pageNumber++)
            {
                await Task.Delay(Pause);
                using var searchPage = await GetPageDataAsync($"https://www.pracuj.pl/praca/{Uri.EscapeDataString(term)};kw?pn={pageNumber}");
                var results = FindSearchResults(searchPage.RootElement)
                    ?? throw new InvalidOperationException("pracuj.pl search results were not found on the page");

                var groups = results.GetProperty("groupedOffers");
                AddOffers(groups, companyIds);

                if (groups.GetArrayLength() == 0 || pageNumber * 50 >= results.GetProperty("groupedOffersTotalCount").GetInt32())
                {
                    return;
                }
            }

            // a very common word finds more than MaxPages pages; what was read is the best this run can do
            _cutShort = true;
        }

        /// <summary>Adds a job for every location of every offer group, optionally only the given companies'.</summary>
        private void AddOffers(JsonElement groups, HashSet<long>? companyIds)
        {
            foreach (var group in groups.EnumerateArray().Where(g => companyIds == null || companyIds.Contains(g.GetProperty("companyId").GetInt64())))
            {
                string workMode = group.TryGetProperty("workModes", out var modes) && modes.GetArrayLength() > 0 ? modes[0].GetString()! : "";
                DateTime? published = group.TryGetProperty("lastPublicated", out var date) && date.TryGetDateTime(out var parsed) ? parsed : null;

                // one group is one position, with an offer for each location
                foreach (var offer in group.GetProperty("offers").EnumerateArray())
                {
                    string link = offer.GetProperty("offerAbsoluteUri").GetString()!;
                    if (!_seen.Add(link))
                    {
                        continue;
                    }

                    jobsLink.Add(new Job
                    {
                        Title = group.GetProperty("jobTitle").GetString()!,
                        Department = "",
                        City = offer.GetProperty("displayWorkplace").GetString() ?? "",
                        Company = CompanyName,
                        Link = link,
                        DatePublished = published,
                        WorkingType = workMode
                    });
                }
            }
        }

        /// <summary>
        /// Fails rather than saving a partial list when fewer offers were found than pracuj.pl reports,
        /// unless a search was too long to read whole, which would otherwise fail every run.
        /// </summary>
        private List<Job> CheckCount(int expected)
        {
            if (jobsLink.Count < expected && !_cutShort)
            {
                throw new InvalidOperationException($"Found only {jobsLink.Count} of {expected} offers");
            }

            return jobsLink;
        }

        /// <summary>The companies behind a profile, for example every company of a group, with the profile's own name as a fallback.</summary>
        private static List<(long Id, string Name)> RelatedCompanies(JsonElement data)
        {
            var profile = data.GetProperty("profileData");
            var companies = profile.TryGetProperty("relatedCompanies", out var related) && related.ValueKind == JsonValueKind.Array
                ? related.EnumerateArray().Select(c => (c.GetProperty("id").GetInt64(), c.GetProperty("name").GetString() ?? "")).ToList()
                : [];

            return companies.Count > 0 ? companies : [(0, profile.GetProperty("shortName").GetString() ?? "")];
        }

        /// <summary>
        /// One company is searched by its whole name. A group gets one search per distinct first word of its
        /// companies' names: "ENERGA - OBRÓT S.A." and "ENERGA S.A." both give "energa", "Enspirion Sp. z o.o."
        /// gives "enspirion". The company ids then pick out the right offers.
        /// </summary>
        private static IEnumerable<string> SearchTerms(List<(long Id, string Name)> companies)
            => companies.Count == 1
                ? [SearchName(companies[0].Name)]
                : companies.Select(c => SearchName(c.Name).Split(' ')[0])
                    .Where(word => word.Length > 1)
                    .Distinct();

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
