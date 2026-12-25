using System.ComponentModel.DataAnnotations;

namespace JobsWebScraper.Models
{
    /// <summary>
    /// A career page the scrapers read. <see cref="Scraper"/> names a class in JobsWebScraper/Scrapers and
    /// <see cref="Settings"/> holds its constructor's arguments as JSON, by parameter name, for example
    /// {"city": ".//span[@class='location']"}. The company name is passed to the scrapers that take one.
    /// </summary>
    public class Website
    {
        public int Id { get; set; }

        /// <summary>Saved on each job, so it is unique.</summary>
        [MaxLength(200)]
        public string Company { get; set; } = null!;

        [MaxLength(500)]
        public string Url { get; set; } = null!;

        [MaxLength(100)]
        public string Scraper { get; set; } = null!;

        public string Settings { get; set; } = "{}";

        /// <summary>False leaves the website out of "Run all websites"; it can still be run on its own.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>True for the websites listed in websites.json, which keeps them in step with the file.</summary>
        public bool FromFile { get; set; }
    }
}
