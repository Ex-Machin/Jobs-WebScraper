namespace JobsWebScraper.Services
{
    /// <summary>HTTP client shared by scrapers that read a public JSON API instead of driving Chrome.</summary>
    static class JobsHttp
    {
        public static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };
    }
}
