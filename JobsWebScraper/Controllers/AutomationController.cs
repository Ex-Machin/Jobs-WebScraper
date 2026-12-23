using Microsoft.AspNetCore.Mvc;
using JobsWebScraper.Services;
using JobsWebScraper.Scrapers;
using JobsWebScraper.Models;
using JobsWebScraper.Data;
using Microsoft.EntityFrameworkCore;

namespace JobsWebScraper.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AutomationController : ControllerBase
    {
        private readonly MyAPIContext _context;
        private readonly ILogger<AutomationController> _logger;
        private readonly IConfiguration _configuration;

        public AutomationController(MyAPIContext context, ILogger<AutomationController> logger, IConfiguration configuration)
        {
            _configuration = configuration;
            _context = context;
            _logger = logger;
        }

        [HttpPost("all")]
        public async Task<ActionResult<List<ScrapeResult>>> Post()
        {
            using var scraperInstance = new SeleniumScraper(_configuration.GetValue<bool>("Scraper:Headless"));

            var scrapers = new List<(string Url, IScraper Scraper)>
            {
                // ("https://careers.macgregor.com/search", new Macgregor()),
                // ("https://www.aliorbank.pl/dodatkowe-informacje/kariera/aktualne-oferty-pracy.html", new Alior()),
                // ("https://www.pl.issworld.com/kariera/oferty-pracy#skk-container", new ISS()),
                // ("https://tfbank.teamtailor.com/jobs", new Tfbank()),
                // ("https://klinikabocian.pl/klinika/kariera", new KlinikaBocian()),
                // ("https://recrewhr.pl/oferty-pracy", new ReCrewHR()),
                // ("https://careers.marsh.com/eu/en/poland-warsaw-opportunities", new Marsh()),
                ("https://careers.hiab.com/go/Job-Listing/9554501/", new Hiab()),
                ("https://nngroup.wd3.myworkdayjobs.com/WDExternal", new Workday("Nationale-Nederlanden")),
                ("https://wilhelmsen.wd3.myworkdayjobs.com/Wilhelmsen", new Workday("Wilhelmsen")),
                ("https://fujifilm.wd3.myworkdayjobs.com/Regional_External_Career", new Workday("Fujifilm")),
                ("https://careers.smartrecruiters.com/WNSGlobalServices144", new SmartRecruiters("WNS")),
                ("https://careers.smartrecruiters.com/Coface", new SmartRecruiters("Coface")),
                ("https://apply.workable.com/getresponse", new Workable("GetResponse")),
                ("https://apply.workable.com/acoustic-3", new Workable("Acoustic")),
                ("https://careers.kemira.com/search/?q=&locationsearch=Poland", new SuccessFactors("Kemira")),
                ("https://clickmeeting.traffit.com/career/", new Traffit("ClickMeeting")),
                ("https://wakacjetomy.pl/", new Softgarden("Wakacje.pl")),
                ("https://kariera.ergohestia.pl/job-offers/list/", new ErgoHestia()),
                ("https://collabmgmt.pl/career-page/", new CollabManagement()),
                ("https://www.credit-agricole.pl/kariera", new CreditAgricole()),
                ("https://career.luxoft.com/jobs/poland-jobs", new Luxoft()),
                ("https://qloc.elevato.net/", new Elevato("QLOC")),
                ("https://www.globallogic.com/pl/career-search-page/", new GlobalLogic()),
                ("https://www.lhsystems.pl/pl/career/offers", new LufthansaSystems()),
                ("https://thomsonreuters.wd5.myworkdayjobs.com/External_Career_Site", new Workday("Thomson Reuters", "Location_Country")),
                ("https://careers.ing.com/en/search-jobs/Poland/3121/2/798544/52/19/50/2", new Radancy("ING")),
                ("https://www.sygnity.pl/kariera/oferty-pracy/", new Sygnity()),
                ("https://www.vorwerk.com/pl/pl/c/strona-glowna/wspolpracuj-z-nami/vorwerk.html", new Vorwerk()),
                ("https://ars-traffic.com/careers/", new WpJobOpenings("ARS T&TT")),
                ("https://pracodawcy.pracuj.pl/company/20053996", new PracujPl("Funk International Polska")),
                ("https://pracodawcy.pracuj.pl/company/20311616", new PracujPl("Odyssey Logistics")),
                ("https://pracodawcy.pracuj.pl/profile/paula-fish-sp-k,bc0vmza,pl", new PracujPl("Paula Fish")),
                ("https://pracodawcy.pracuj.pl/company/1074191572", new PracujPl("Into the Unknown")),
                ("https://pracodawcy.pracuj.pl/company/20073322", new PracujPl("Torus")),
            };

            var results = new List<ScrapeResult>();

            foreach (var (url, scraper) in scrapers)
            {
                string company = scraper.CompanyName;

                try
                {
                    List<Job> jobs = await scraper.Scrape(url, scraperInstance);

                    if (jobs.Count == 0 && !scraper.CanBeEmpty)
                    {
                        // More likely a slow or changed page than a company with no openings.
                        _logger.LogWarning("{Company}: no jobs found, keeping the saved ones", company);
                        results.Add(new ScrapeResult(company, 0, "No jobs found, kept the saved ones"));
                        continue;
                    }

                    await ReplaceJobs(company, jobs);
                    results.Add(new ScrapeResult(company, jobs.Count, null));
                }
                catch (Exception ex)
                {
                    // One broken website must not stop the others.
                    _logger.LogError(ex, "{Company}: scraping failed", company);
                    _context.ChangeTracker.Clear();
                    results.Add(new ScrapeResult(company, 0, "Scraping failed, see the API log"));
                }
            }

            return Ok(results);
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
