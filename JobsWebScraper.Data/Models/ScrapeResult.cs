namespace JobsWebScraper.Models
{
    /// <summary>Outcome of one scraper run. <see cref="Error"/> is null when the jobs were saved.</summary>
    public record ScrapeResult(string Company, int JobsSaved, string? Error);
}
