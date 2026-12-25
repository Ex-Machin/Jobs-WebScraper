using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using JobsWebScraper.Services;
using JobsWebScraper.Models;
using JobsWebScraper.Data;
using Microsoft.EntityFrameworkCore;

namespace JobsWebScraper.Controllers
{
    [ApiController]
    [ApiKey]
    [Route("api/[controller]")]
    public class AutomationController : ControllerBase
    {
        /// <summary>One scrape at a time: two would share the tables, double the requests and start a second Chrome.</summary>
        private static readonly SemaphoreSlim RunLock = new(1, 1);

        private readonly MyAPIContext _context;
        private readonly ILogger<AutomationController> _logger;
        private readonly IConfiguration _configuration;

        public AutomationController(MyAPIContext context, ILogger<AutomationController> logger, IConfiguration configuration)
        {
            _configuration = configuration;
            _context = context;
            _logger = logger;
        }


        [HttpGet("sites")]
        public async Task<ActionResult<List<SiteInfo>>> GetSites()
            => await _context.Websites.AsNoTracking().OrderBy(w => w.Id).Select(w => new SiteInfo(w.Company, w.Url)).ToListAsync();

        [HttpPost("all")]
        public async Task<ActionResult<List<ScrapeResult>>> Post()
        {
            if (!RunLock.Wait(0))
            {
                return Conflict("A scrape is already running");
            }

            try
            {
                var sites = await _context.Websites.AsNoTracking().Where(w => w.Enabled).OrderBy(w => w.Id).ToListAsync();
                return Ok(await ScrapeSites(sites));
            }
            finally
            {
                RunLock.Release();
            }
        }

        /// <summary>Scrapes one website, named by its company, for example POST api/automation/site?company=Hiab</summary>
        [HttpPost("site")]
        public async Task<ActionResult<ScrapeResult>> PostOne([FromQuery] string company)
        {
            var sites = await _context.Websites.AsNoTracking().Where(w => w.Company == company).ToListAsync();

            if (sites.Count == 0)
            {
                return NotFound($"No website for \"{company}\"");
            }

            if (!RunLock.Wait(0))
            {
                return Conflict("A scrape is already running");
            }

            try
            {
                return Ok((await ScrapeSites(sites)).Single());
            }
            finally
            {
                RunLock.Release();
            }
        }

        private async Task<List<ScrapeResult>> ScrapeSites(List<Website> sites)
        {
            using var browser = new SeleniumScraper(_configuration.GetValue<bool>("Scraper:Headless"));
            var results = new List<ScrapeResult>();

            foreach (var site in sites)
            {
                results.Add(await ScrapeSite(site, browser));
            }

            return results;
        }

        /// <summary>Scrapes one website, saves its jobs and records how the run went.</summary>
        private async Task<ScrapeResult> ScrapeSite(Website site, SeleniumScraper browser)
        {
            string company = site.Company, url = site.Url;
            var run = new ScrapeRun { Company = company, Url = url, StartedAt = DateTime.UtcNow };
            var timer = Stopwatch.StartNew();
            ScrapeResult result;

            var page = await PageCheck.RunAsync(url);
            run.PageStatus = page.Status;
            run.PageSignature = page.Signature;

            try
            {
                IScraper scraper = WebsiteScrapers.Create(site);
                List<Job> jobs = await scraper.Scrape(url, browser);
                jobs.ForEach(JobCleanup.Tidy);
                run.JobsFound = jobs.Count;

                // A bot check or a slow or changed page is more likely than a company with no openings,
                // so the saved jobs stay. Scrapers that can be empty are trusted unless the page says otherwise:
                // a bot check, or a layout unlike last time, which is how a redesign that hides the offers shows.
                if (jobs.Count == 0 && (!scraper.CanBeEmpty || page.LooksBlocked || await LayoutChanged(company, page)))
                {
                    _logger.LogWarning("{Company}: no jobs found, keeping the saved ones", company);
                    run.Outcome = page.LooksBlocked ? ScrapeOutcome.Blocked : ScrapeOutcome.NothingFound;
                    result = new ScrapeResult(company, 0, "No jobs found, kept the saved ones");
                }
                else
                {
                    await ReplaceJobs(company, jobs);
                    run.Outcome = jobs.Count == 0 ? ScrapeOutcome.NoOpenings : ScrapeOutcome.Success;
                    result = new ScrapeResult(company, jobs.Count, null);
                }
            }
            catch (Exception ex)
            {
                // One broken website must not stop the others.
                _logger.LogError(ex, "{Company}: scraping failed", company);
                _context.ChangeTracker.Clear();

                run.Outcome = IsRefusal(ex) || page.LooksBlocked ? ScrapeOutcome.Blocked : ScrapeOutcome.Failed;
                run.Error = Shorten(ex.Message);
                result = new ScrapeResult(company, 0, run.Outcome == ScrapeOutcome.Blocked
                    ? "The website blocked the scraper, kept the saved jobs"
                    : ex is WebsiteSettingsException
                        ? $"The website's settings are wrong: {ex.Message}"
                        : "Scraping failed, see the API log");
            }

            run.Seconds = timer.Elapsed.TotalSeconds;
            await SaveRun(run);

            return result;
        }

        /// <summary>True when the page's layout differs from the one recorded on the company's last run that had one.</summary>
        private async Task<bool> LayoutChanged(string company, PageCheck page)
        {
            if (page.Signature is null)
            {
                return false;
            }

            string? previous = await _context.ScrapeRuns
                .Where(r => r.Company == company && r.PageSignature != null)
                .OrderByDescending(r => r.StartedAt)
                .Select(r => r.PageSignature)
                .FirstOrDefaultAsync();

            return previous is not null && previous != page.Signature;
        }

        /// <summary>
        /// True when the site turned the request away: "not allowed", "too many requests", or a redirect
        /// it never stopped sending (HttpClient gives up and hands back the last redirect).
        /// </summary>
        private static bool IsRefusal(Exception ex)
            => ex is HttpRequestException { StatusCode: { } status }
               && (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
                   || (int)status is >= 300 and < 400);

        private static string Shorten(string message)
        {
            string firstLine = message.Split('\n', 2)[0].Trim();
            return firstLine.Length <= 1000 ? firstLine : firstLine[..997] + "...";
        }

        /// <summary>Keeps the run for the dashboard; a failure here must not stop the scraping.</summary>
        private async Task SaveRun(ScrapeRun run)
        {
            try
            {
                _context.ScrapeRuns.Add(run);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Company}: could not save the run", run.Company);
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
        }

        /// <summary>Replaces the company's jobs in one transaction, so a failed insert keeps the old ones.</summary>
        private async Task ReplaceJobs(string company, List<Job> jobs)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            await _context.Job.Where(j => j.Company == company).ExecuteDeleteAsync();
            _context.Job.AddRange(jobs);
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
        }
    }
}
