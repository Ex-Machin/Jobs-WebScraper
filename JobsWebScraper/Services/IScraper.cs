using JobsWebScraper.Models;

namespace JobsWebScraper.Services
{
    interface IScraper
    {
        Task<List<Job>> Scrape(string url, SeleniumScraper scraper);
        List<Job> jobsLink {get;}

        /// <summary>Saved in <see cref="Job.Company"/>.</summary>
        string CompanyName => GetType().Name;

        /// <summary>True when an empty result really means there are no openings, so the saved jobs can be removed.</summary>
        bool CanBeEmpty => false;
    }
}