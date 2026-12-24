using JobsWebScraper.Models;

namespace JobsWebScraper.Web.Services
{
    /// <summary>
    /// Talks to the JobsWebScraper API. The pages read the database directly, so this exists
    /// only for what lives in the backend: the list of websites and running the scrapers.
    /// </summary>
    public class JobsApiClient
    {
        private readonly HttpClient _http;

        public JobsApiClient(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<ScrapeResult>> TriggerScrapeAsync(CancellationToken cancellationToken = default)
        {
            var response = await _http.PostAsync("api/automation/all", null, cancellationToken);
            ThrowIfAlreadyRunning(response);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<List<ScrapeResult>>(cancellationToken) ?? [];
        }

        public async Task<List<SiteInfo>> GetSitesAsync(CancellationToken cancellationToken = default)
            => await _http.GetFromJsonAsync<List<SiteInfo>>("api/automation/sites", cancellationToken) ?? [];

        public async Task<ScrapeResult> TriggerSiteAsync(string company, CancellationToken cancellationToken = default)
        {
            var response = await _http.PostAsync($"api/automation/site?company={Uri.EscapeDataString(company)}", null, cancellationToken);
            ThrowIfAlreadyRunning(response);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<ScrapeResult>(cancellationToken)
                ?? throw new InvalidOperationException("The API returned no result");
        }

        /// <summary>The API runs one scrape at a time, for example one started from another browser.</summary>
        private static void ThrowIfAlreadyRunning(HttpResponseMessage response)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                throw new InvalidOperationException("A scrape is already running. Try again when it has finished.");
            }
        }
    }
}
