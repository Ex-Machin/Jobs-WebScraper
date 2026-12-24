using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using JobsWebScraper.Services;
using JobsWebScraper.Scrapers;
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

        /// <summary>Every website the scrapers cover. Add a new one here.</summary>
        private static List<(string Url, IScraper Scraper)> Sites() => new()
        {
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
            ("https://jobs.lever.co/pibenchmark", new Lever("Predictx")),
            ("https://bayer.wd103.myworkdayjobs.com/Bayer_External_Career_Site", new Workday("Bayer", "country")),
            ("https://www.orlen.pl/pl/kariera/oferty-pracy", new ERecruiter("ORLEN")),
            ("https://one-house.pl/kariera-w-oh/", new OneHouse()),
            ("https://polishagro.pl/kariera/oferty-pracy", new HrManager("Polish Agro", "danishagro_tr", 18998)),
            ("https://pracodawcy.pracuj.pl/company/1074110530", new PracujPl("HORPOL-TECH")),
            ("https://pracodawcy.pracuj.pl/profile/grupa-energa,ycqd0h7,pl", new PracujPl("Grupa Energa")),
            ("https://pracodawcy.pracuj.pl/company/20019100", new PracujPl("MIK Food")),
            ("https://pracodawcy.pracuj.pl/company/18800306", new PracujPl("Masterlease")),
            ("https://pracodawcy.pracuj.pl/profile/acxiom-gsc-polska,2zoaojp,pl", new PracujPl("Acxiom")),
            ("https://careers.macgregor.com/search", new Macgregor()),
            ("https://www.aliorbank.pl/dodatkowe-informacje/kariera/aktualne-oferty-pracy.html", new Alior()),
            ("https://www.pl.issworld.com/kariera/oferty-pracy", new ERecruiter("ISS")),
            ("https://tfbank.teamtailor.com/", new Teamtailor("Tfbank")),
            ("https://klinikabocian.pl/klinika/kariera", new KlinikaBocian()),
            ("https://recrewhr.pl/oferty-pracy", new ReCrewHR()),
            ("https://careers.marsh.com/eu/en/poland-warsaw-opportunities", new Phenom("Marsh")),
            ("https://www.pse.pl/kariera/oferty-pracy", new ERecruiter("PSE")),
            ("https://wenet.pl/kariera/oferty-pracy", new ERecruiter("WeNet")),
            ("https://spojrznapraceinaczej.pl/oferty-pracy/", new ERecruiter("BEST")),
            ("https://impuls-leasing.pl/dolacz-do-impuls-leasing-polska/", new ERecruiter("Impuls Leasing")),
            ("https://lgensol.pl/en/career/job-offers/", new ERecruiter("LG Energy Solution")),
            ("https://schindler.pracujunas.pl/", new ERecruiter("Schindler")),
            ("https://www.luxmed.pl/kariera/oferty-pracy", new ERecruiter("LUX MED")),
            ("https://www.bgk.pl/kariera-w-bgk/oferty-pracy-i-praktyk/", new ERecruiter("BGK")),
            ("https://www.geminipolska.com.pl/kariera/oferty-pracy", new PageList("Apteka Gemini", "//div[@class='card-article']", ".//h3", city: ".//h5", link: ".//a[contains(@class,'card-button')]", nextPages: "https://www.geminipolska.com.pl/kariera/oferty-pracy?page={0}")),
            ("https://adar.pl/kariera/oferty-pracy/", new PageList("Adar", "//article[contains(@class,'career-post')]", ".//h2", city: ".//p[contains(@class,'pro-job-location')]")),
            ("https://damen.wd3.myworkdayjobs.com/Damen_Careers", new Workday("Damen")),
            ("https://wk.wd3.myworkdayjobs.com/External", new Workday("Wolters Kluwer")),
            ("https://ppg.wd5.myworkdayjobs.com/PPG_CAREERS", new Workday("PPG")),
            ("https://citi.wd5.myworkdayjobs.com/2", new Workday("Citi Handlowy", "Country_and_Jurisdiction")),
            ("https://arrow.wd1.myworkdayjobs.com/AC", new Workday("Arrow", "Location_Country")),
            ("https://statestreet.wd1.myworkdayjobs.com/Global", new Workday("State Street", "Location_Country")),
            ("https://erstebp.wd502.myworkdayjobs.com/Kariera", new Workday("Erste", "")),
            ("https://grupaprogres.traffit.com/career/", new Traffit("Grupa Progres")),
            ("https://jit.traffit.com/career/", new Traffit("Just In Time")),
            ("https://roedl.elevato.net/", new Elevato("Rödl & Partner")),
            ("https://careers.abax.com/", new Teamtailor("ABAX", "Poland")),
            ("https://career.greencarrier.com/", new Teamtailor("Greencarrier", "Poland")),
            ("https://jobs.lever.co/cargo-partner", new Lever("cargo-partner")),
            ("https://famobra.com/career", new HrManager("Famobra", "fleggaard", 18969)),
            ("https://mowi.com/pl/kariera/oferty-pracy/", new HrManager("Mowi", "marineharvest", 21715)),
            ("https://logisteed.elevato.net/", new Elevato("LOGISTEED")),
            ("https://jobs.leo-pharma.com/search/?q=&locationsearch=Poland", new SuccessFactors("LEO Pharma")),
            ("https://karieranabank.pl/search/?q=", new SuccessFactors("Bank Pekao")),
            ("https://jobs.bunge.com/search/?q=&locationsearch=Poland", new SuccessFactors("Bunge")),
            ("https://jobs.scania.com/search/?q=&locationsearch=Poland", new SuccessFactors("Scania")),
            ("https://careers.wartsila.com/search/?q=&locationsearch=Poland", new SuccessFactors("Wärtsilä")),
            ("https://inbank.pl/kariera-w-inbank", new Greenhouse("Inbank", "inbank", "Poland")),
            ("https://emploi.armatis.com/pl/", new Recruitee("Armatis", "PL")),
            ("https://jobs.ashbyhq.com/telus-digital", new Ashby("TELUS Digital", "Poland")),
            ("https://bluestonepim.bamboohr.com/careers", new BambooHr("Bluestone PIM", "Poland")),
            ("https://ecyq.fa.em2.oraclecloud.com/hcmUI/CandidateExperience/en/sites/CX_1", new OracleHcm("DNV", "PL")),
            ("https://jobs.bechtel.com/us/en/search-results", new Phenom("Bechtel")),
            ("https://careers.dhl.com/eu/pl/search-results", new Phenom("DHL")),
            ("https://careersatricoh.com/gb/en/search-results", new Phenom("Ricoh")),
            ("https://www.sonypicturesjobs.com/location/gdynia-jobs/22978/798544-3337496-3099424/4", new Radancy("Sony Pictures")),
            ("https://develocraft.recruitify.ai/jobs", new PageList("Develocraft", "//a[contains(@href,'/job/')][h3]", ".//h3", rendered: true)),
            ("https://jobs.50skills.com/eimskip/en", new PageList("Eimskip", "//a[contains(@href,'/eimskip/en/')]", ".", only: "Pol(and|ska)|Gdańsk|Gdynia", rendered: true)),
            ("https://www.sunzinet.com/en/vacancies", new PageList("SUNZINET", "//li[contains(@class,'vacancy')][not(@data-category='Initiative application')]", ".//span[contains(@class,'title')]", city: ".//span[contains(@class,'location')]")),
            ("https://bwsglobal.career.emply.com/en/career", new PageList("Blue Water Shipping", "//div[contains(@class,'css_jobsCell')]", ".//h5", city: ".//h6[contains(.,'Location')]", link: ".//a[@class='boxlink']", only: "Poland", rendered: true)),
            ("https://kariera.comarch.pl/praca/", new Comarch()),
            ("https://kariera.pkobp.pl/search/?q=", new SuccessFactors("PKO Bank Polski")),
            ("https://www.akersolutions.com/careers/job-search/?country=Poland", new PageList("Aker Solutions", "//a[contains(@class,'job-item')]", ".//div[contains(@class,'job-item__title')]", city: ".//div[contains(@class,'job-item__location')]")),
            ("https://www.adampolsa.com.pl/en/jobs/", new PageList("Adampol", "//a[contains(@class,'uk-tile-muted')]", ".//h3", city: ".//div[contains(@class,'el-content')]")),
            ("https://natek.eu/jobs", new PageList("NATEK", "//table//tr[td/a[contains(@class,'extra-bold')]]", ".//td[1]/a", city: ".//td[3]", department: ".//td[2]", link: ".//td[1]/a", nextPages: "https://natek.eu/jobs?page={0}", rendered: true)),
            ("https://pbs.pl/kariera/", new PageList("PBS", "//div[contains(@class,'tabs__content-item')][a[contains(.,'ofert')]]", ".//h4")),
            ("https://sii.pl/oferty-pracy/", new PageList("Sii", "//a[contains(@href,'/oferty-pracy/id/')]", ".")),
            ("https://grupa.energa.pl/kariera/oferty-pracy", new PageList("Energa", "//a[contains(@class,'job-list__item-container')]", ".//h5", city: ".//p[contains(.,'Miejsce pracy')]/strong", department: ".//p[contains(.,'Pracodawca')]/strong", nextPages: "https://grupa.energa.pl/kariera/oferty-pracy?offset={1}")),
            ("https://www.manpower.pl/pl/all-jobs", new PageList("Manpower", "//a[contains(@href,'/pl/job/')]", ".")),
            ("https://www.dsv.com/pl-pl/kariera/wyszukiwanie-ofert-pracy?query=&location=", new PageList("DSV", "//article[@class='result']", ".//h2", city: ".//p[contains(@class,'result__info')]", link: ".//a[contains(@class,'result__read-more-link')]", nextPages: "https://www.dsv.com/pl-pl/kariera/wyszukiwanie-ofert-pracy?query=&location=&page={0}")),
            ("https://careers.colliers.com/jobs?options=659&page=1", new PageList("Colliers", "//a[contains(@class,'attrax-vacancy-tile__title')]", ".", nextPages: "https://careers.colliers.com/jobs?options=659&page={0}")),
            ("https://www.ahk.pl/pl/doradztwo-rynkowe/hr/oferty-pracy", new PageList("AHK Polska", "//article[contains(@class,'teaser-card')][.//a[contains(@href,'/oferty-pracy/')]]", ".//h3", link: ".//a[contains(@href,'/oferty-pracy/')]")),
            ("https://www.hossa.gda.pl/kariera/", new PageList("Grupa Hossa", "//a[contains(@class,'career-offers__accordion-trigger')]", ".")),
            ("https://thinkingzone.pl/kariera/oferty-pracy/", new PageList("Thinking Zone", "//div[contains(@class,'linp-post-list')]//h3/a", ".")),
            ("https://esoaudit.pl/news/praca/", new PageList("ESO Audit", "//article[contains(@class,'category-praca')]", ".//h2")),
            ("https://www.mbank.pl/kariera/wyszukiwarka-ofert/", new ERecruiter("mBank", "0B23D21DC7B54DFAA0900C44FD8CA54D")),
            ("https://careers.smartrecruiters.com/TurnerTownsend", new SmartRecruiters("Turner & Townsend")),
            ("https://careers.rina.org/search/?q=&locationsearch=Poland", new SuccessFactors("RINA")),
            ("https://www.dynatrace.com/careers/jobs/?office_locations=Gdańsk", new PageList("Dynatrace", "//div[@data-slot='job-list']//a[@data-slot='card']", ".//h2", city: ".//div[@data-slot='card-footer']/div[@data-slot='flex']", department: ".//p[@data-slot='card-eyebrow']", rendered: true)),
            ("https://www.imaginationtech.com/careers/vacancies/", new PageList("Imagination Technologies", "//li[contains(@class,'jobs-item')]", ".//h3/a", city: ".//span[contains(@class,'job-list-meta')]", link: ".//h3/a", only: "Poland", rendered: true)),
            ("https://www.graphcore.ai/gdansk-office", new Greenhouse("Graphcore", "graphcore", "Poland")),
            ("https://apply.workable.com/airhelp", new Workable("AirHelp")),
            ("https://team.speednet.pl/praca", new PageList("Speednet", "//a[contains(@class,'tile-offer')]", ".//span[contains(@class,'tile-offer__title')]", department: "ancestor::div[contains(@class,'offer-group')]/h3")),
            ("https://www.aitoncaldwell.pl/kariera/", new PageList("Aiton Caldwell", "//select[@name='Oferta_pracy']/option[@value!=''][not(contains(@value,'ogólna'))]", ".")),
            ("https://dge.com.pl/kariera/", new PageList("DGE", "//li[contains(@class,'kb-query-item')][contains(@class,'category-oferty-pracy')]", ".//a[contains(@class,'kb-advanced-heading-link')]", link: ".//a[contains(@class,'kb-advanced-heading-link')]")),
            ("https://complextsl.pl/kariera/", new PageList("Complex TSL", "//article[contains(@class,'category-kariera')]", ".//h3")),
            ("https://schibsted-vend.pl/career/", new PageList("Schibsted Vend Polska", "//a[contains(@class,'job-card')]", ".//h3", city: ".//address", rendered: true)),
            ("https://db.wd3.myworkdayjobs.com/DBWebsite", new Workday("Deutsche Bank", "Country")),
            ("https://careers.cbre.com/pl_PL/careers/SearchJobs/?9577=%5B17219%5D&9577_format=10224&listFilterMode=1&jobRecordsPerPage=25", new PageList("CBRE", "//article[contains(@class,'article--result')]", ".//h3/a", link: ".//h3/a", nextPages: "https://careers.cbre.com/pl_PL/careers/SearchJobs/?9577=%5B17219%5D&9577_format=10224&listFilterMode=1&jobRecordsPerPage=25&jobOffset={1}", rendered: true)),
            ("https://careers.nordea.com/search/?q=&locationsearch=Poland", new SuccessFactors("Nordea")),
            ("https://www.nowystyl.com/pl/kariera/oferty-pracy/biuro/", new PageList("Nowy Styl", "//a[contains(@class,'m-JobOffers__item')][@href]", ".//p[contains(@class,'item-title')]", city: ".//p[contains(@class,'item-location')]", department: ".//p[contains(@class,'item-type')]", rendered: true)),
            ("https://www.griddynamics.com/careers/discover-openings", new PageList("Grid Dynamics", "//a[contains(@class,'job-row')]", ".//div[@class='job-title']", city: ".//div[@class='job-location']", only: "Poland")),
            ("https://www.amazon.jobs/pl/location/gdansk-poland", new Amazon()),
            ("https://ag.wd3.myworkdayjobs.com/Airbus", new Workday("Airbus")),
            ("https://pracodawcy.pracuj.pl/company/20004698", new PracujPl("VTS")),
            ("https://pracodawcy.pracuj.pl/profile/ipg-mediabrands,yzwmxdz,pl", new PracujPl("IPG Mediabrands")),
            ("https://pracodawcy.pracuj.pl/company/20060880", new PracujPl("Air BP Aramco Poland")),
            ("https://pracodawcy.pracuj.pl/company/20204315", new PracujPl("Broadridge Poland")),
            ("https://pracodawcy.pracuj.pl/profile/omida-vls,nc4rbu0,pl", new PracujPl("Omida VLS")),
            ("https://pracodawcy.pracuj.pl/company/1074030713", new PracujPl("Solveo")),
            ("https://pracodawcy.pracuj.pl/company/18798844", new PracujPl("Grupa RMF")),
            ("https://pracodawcy.pracuj.pl/company/18803533", new PracujPl("Aspire Systems Poland")),
            ("https://pracodawcy.pracuj.pl/company/1074126356", new PracujPl("Skills Group")),
            ("https://pracodawcy.pracuj.pl/company/18799189", new PracujPl("Louis Dreyfus Company Polska")),
            ("https://pracodawcy.pracuj.pl/profile/eis,09mudgd,pl", new PracujPl("EIS")),
            ("https://pracodawcy.pracuj.pl/company/20009397", new PracujPl("Invest in Pomerania")),
            ("https://pracodawcy.pracuj.pl/company/20190575", new PracujPl("Navblue")),
            ("https://pracodawcy.pracuj.pl/company/18797570", new PracujPl("Weco-Travel")),
            ("https://pracodawcy.pracuj.pl/profile/hays-poland,o2fxunb,pl", new PracujPl("Hays Poland")),
            ("https://pracodawcy.pracuj.pl/profile/lyreco,zilzy0m,pl", new PracujPl("Lyreco")),
            ("https://pracodawcy.pracuj.pl/company/1074067005", new PracujPl("iTechArt")),
            ("https://pracodawcy.pracuj.pl/profile/electrum-holding-sp-z-o-o,fg9pawb,pl", new PracujPl("Electrum")),
            ("https://pracodawcy.pracuj.pl/company/20396982", new PracujPl("SeaLand")),
            ("https://pracodawcy.pracuj.pl/company/1074147712", new PracujPl("Investika")),
            ("https://pracodawcy.pracuj.pl/company/1074107351", new PracujPl("Salt Ship Design")),
            ("https://pracodawcy.pracuj.pl/company/1074197187", new PracujPl("Sanipor")),
            ("https://pracodawcy.pracuj.pl/company/20180649", new PracujPl("Lamilux")),
            ("https://pracodawcy.pracuj.pl/company/1074241027", new PracujPl("Savage Marketing")),
            ("https://efl.pl/pl/kariera/oferty-pracy", new PageList("EFL", "//div[contains(@class,'jobs-offer-list__item')]", ".//a[contains(@class,'single-job-link')]", city: "./div[2]", link: ".//a[contains(@class,'single-job-link')]")),
            ("https://nexler.com/kariera", new PageList("Nexler", "//li[contains(concat(' ',@class,' '),' www-job-off__con__ul__li ')]", ".//*[contains(@class,'www-job-off__con__ul__li--h')]", city: ".//*[contains(@class,'www-job-off__con__ul__li__loc')]", link: ".//a[contains(@class,'www-job-off__con__ul__li__apl')]")),
            ("https://pracodawcy.pracuj.pl/company/5011569", new PracujPl("thyssenkrupp Materials Polska")),
            ("https://careers.epam.com/en/jobs/poland", new Epam()),
            ("https://jobs.siemens.com/en_US/externaljobs/SearchJobs/?42386=%5B812023%5D&listFilterMode=1&folderRecordsPerPage=6&folderOffset=0", new PageList("Siemens", "//article[contains(@class,'article--result')]", ".//h3/a", city: ".//span[@class='list-item-location']", department: ".//span[@class='list-item-family']", link: ".//h3/a", nextPages: "https://jobs.siemens.com/en_US/externaljobs/SearchJobs/?42386=%5B812023%5D&listFilterMode=1&folderRecordsPerPage=6&folderOffset={1}")),
            ("https://www.hitachienergy.com/pl/pl/careers/open-jobs", new HitachiEnergy()),
            ("https://dac.digital/open-positions/", new PageList("DAC.digital", "//a[contains(@class,'block-jobs__item')]", ".//h4", city: ".//div[contains(@class,'fz-tag--filled')]", rendered: true)),
        };

        [HttpGet("sites")]
        public ActionResult<List<SiteInfo>> GetSites()
            => Sites().Select(site => new SiteInfo(site.Scraper.CompanyName, site.Url)).ToList();

        [HttpPost("all")]
        public async Task<ActionResult<List<ScrapeResult>>> Post()
        {
            if (!RunLock.Wait(0))
            {
                return Conflict("A scrape is already running");
            }

            try
            {
                return Ok(await ScrapeSites(Sites()));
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
            var sites = Sites().Where(site => site.Scraper.CompanyName == company).ToList();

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

        private async Task<List<ScrapeResult>> ScrapeSites(List<(string Url, IScraper Scraper)> sites)
        {
            using var browser = new SeleniumScraper(_configuration.GetValue<bool>("Scraper:Headless"));
            var results = new List<ScrapeResult>();

            foreach (var (url, scraper) in sites)
            {
                results.Add(await ScrapeSite(url, scraper, browser));
            }

            return results;
        }

        /// <summary>Scrapes one website, saves its jobs and records how the run went.</summary>
        private async Task<ScrapeResult> ScrapeSite(string url, IScraper scraper, SeleniumScraper browser)
        {
            string company = scraper.CompanyName;
            var run = new ScrapeRun { Company = company, Url = url, StartedAt = DateTime.UtcNow };
            var timer = Stopwatch.StartNew();
            ScrapeResult result;

            var page = await PageCheck.RunAsync(url);
            run.PageStatus = page.Status;
            run.PageSignature = page.Signature;

            try
            {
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
