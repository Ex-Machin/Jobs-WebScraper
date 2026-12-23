# Jobs WebScraper

Collects job offers from company career pages, with a focus on employers in Gdańsk, Sopot and Gdynia, and shows them in one searchable table.

| Project | What it does |
|---|---|
| `JobsWebScraper` | Web API and the scrapers |
| `JobsWebScraper.Web` | Blazor Server UI |
| `JobsWebScraper.Data` | Database model and migrations |

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server
- Google Chrome

## Setup

1. Start SQL Server. With Docker:

   ```bash
   docker run -d --name jobs-sql -p 1433:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<password>' mcr.microsoft.com/mssql/server:2022-latest
   ```

2. Save the connection string. It stays on your computer, outside the repository, and both apps use it:

   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=JobsWebScraper;User Id=sa;Password=<password>;TrustServerCertificate=True;" --project JobsWebScraper
   ```

   Outside development, set the `ConnectionStrings__DefaultConnection` environment variable instead.

3. Save an API key and a developer password the same way. The API key protects scraping and changing jobs; the web app sends it for you. The developer password is what you type to sign in to the web app. Use a long random key, for example from `openssl rand -base64 32`:

   ```bash
   dotnet user-secrets set "Api:Key" "<long random key>" --project JobsWebScraper
   dotnet user-secrets set "Developer:Password" "<password for developers>" --project JobsWebScraper
   ```

   Outside development, set `Api__Key` and `Developer__Password` instead. Without them, scraping is refused and sign-in is off.

4. The API creates the database and brings it up to date each time it starts. To do it without starting the API:

   ```bash
   cd JobsWebScraper
   dotnet tool restore --tool-manifest dotnet-tools.json
   dotnet ef database update --project ../JobsWebScraper.Data
   cd ..
   ```

## Run

Start the API and the UI in two terminals:

```bash
dotnet run --project JobsWebScraper
dotnet run --project JobsWebScraper.Web
```

Open http://localhost:5094 to see the jobs; everyone can read them. To scrape, click **Sign in** in the top-right corner, enter the developer password, and use **Run all websites** or a website's **Run** on the websites dashboard. Set `Scraper:Headless` to `true` in `JobsWebScraper/appsettings.json` to run Chrome without a window.

## Websites dashboard

Developers open http://localhost:5094/websites (after signing in; the page isn't linked from the menu) to see every website the scrapers cover:

- its status on the last run: working, no openings, nothing found, failed or blocked, with the error when there was one
- how many jobs are saved, when it was last scraped and when it last worked
- its last 10 runs as coloured dots; hover over one for details
- whether the page's layout changed: each run saves a fingerprint of the page's structure, leaving out its text, so a change usually means the site was redesigned and its scraper may need a look

Click a number at the top to show only those websites, or **Run** to scrape one website again.

## Who can do what

| | Everyone | Developers (signed in) | API with `X-Api-Key` |
|---|---|---|---|
| Read jobs (`GET api/jobs`) | yes | yes | yes |
| Websites dashboard | | yes | |
| Run scrapers | | yes | `POST api/automation/all`, `POST api/automation/site?company=...` |
| Add, change and delete jobs | | | `POST`, `PUT`, `DELETE api/jobs` |

Sign-in uses one shared password. After five wrong passwords from one address, that address waits 15 minutes. Signing in lasts 12 hours.

> Keep the API key and the password out of the repository, and use HTTPS if you put the apps on the internet.

## Adding a company

Add a class that implements `IScraper` in `JobsWebScraper/Scrapers`, then add it to `Sites()` in `AutomationController`. Many sites run on a shared job board, so check the existing scrapers first: `Workday`, `SmartRecruiters`, `Workable`, `Lever`, `Greenhouse`, `Ashby`, `Recruitee`, `Teamtailor`, `BambooHr`, `SuccessFactors`, `OracleHcm`, `Phenom`, `Traffit`, `Elevato`, `Softgarden`, `Radancy`, `ERecruiter`, `HrManager`, `WpJobOpenings` and `PracujPl` each take the company name and work for any company on that platform, for example:

```csharp
("https://pracodawcy.pracuj.pl/company/20311616", new PracujPl("Odyssey Logistics")),
```

When a company lists its offers on its own page, `PageList` reads them with XPath, without a new class: one expression finds each offer, and the others, relative to it, find the title, city, department and link. It can follow numbered pages, keep only offers that mention a place, and load the page in Chrome first when JavaScript builds the list:

```csharp
("https://www.griddynamics.com/careers/discover-openings", new PageList("Grid Dynamics", "//a[contains(@class,'job-row')]", ".//div[@class='job-title']",
    city: ".//div[@class='job-location']", only: "Poland")),
```
