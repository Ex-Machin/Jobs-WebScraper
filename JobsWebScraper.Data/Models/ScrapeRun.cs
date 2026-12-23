using System.ComponentModel.DataAnnotations;

namespace JobsWebScraper.Models
{
    /// <summary>One scraper run for one website, kept so the dashboard can show how each site is doing.</summary>
    public class ScrapeRun
    {
        public int Id { get; set; }

        [MaxLength(200)]
        public string Company { get; set; } = null!;

        [MaxLength(500)]
        public string Url { get; set; } = null!;

        /// <summary>When the run started, in UTC.</summary>
        public DateTime StartedAt { get; set; }

        public double Seconds { get; set; }

        public ScrapeOutcome Outcome { get; set; }

        public int JobsFound { get; set; }

        /// <summary>What went wrong, when the run failed or was blocked.</summary>
        [MaxLength(1000)]
        public string? Error { get; set; }

        /// <summary>The HTTP status of the career page, or null when it could not be reached.</summary>
        public int? PageStatus { get; set; }

        /// <summary>A fingerprint of the page's layout: it changes when the site is redesigned, not when the jobs change.</summary>
        [MaxLength(64)]
        public string? PageSignature { get; set; }
    }

    public enum ScrapeOutcome
    {
        /// <summary>Jobs were found and saved.</summary>
        Success,

        /// <summary>The site really has no openings right now; the saved jobs were removed.</summary>
        NoOpenings,

        /// <summary>No jobs were found where some were expected; the saved jobs were kept.</summary>
        NothingFound,

        /// <summary>The scraper threw an error; the saved jobs were kept.</summary>
        Failed,

        /// <summary>The site refused the scraper; the saved jobs were kept.</summary>
        Blocked,
    }
}
