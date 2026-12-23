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

3. The API creates the database and brings it up to date each time it starts. To do it without starting the API:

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

Open http://localhost:5094 and click **Run scrapers**. Set `Scraper:Headless` to `true` in `JobsWebScraper/appsettings.json` to run Chrome without a window.

## Websites dashboard

http://localhost:5094/websites shows every website the scrapers cover:

- its status on the last run: working, no openings, nothing found, failed or blocked, with the error when there was one
- how many jobs are saved, when it was last scraped and when it last worked
- its last 10 runs as coloured dots; hover over one for details
- whether the page's layout changed: each run saves a fingerprint of the page's structure, leaving out its text, so a change usually means the site was redesigned and its scraper may need a look

Click a number at the top to show only those websites, or **Run** to scrape one website again.

> The API has no login. Anyone who can reach it can start scrapers and delete jobs, so don't expose it to the internet.

## Adding a company

Add a class that implements `IScraper` in `JobsWebScraper/Scrapers`, then add it to `Sites()` in `AutomationController`. Many sites run on a shared job board, so check the existing scrapers first: `Workday`, `SmartRecruiters`, `Workable`, `SuccessFactors`, `Traffit`, `Softgarden`, `Radancy`, `WpJobOpenings` and `PracujPl` each take the company name and work for any company on that platform, for example:

```csharp
("https://pracodawcy.pracuj.pl/company/20311616", new PracujPl("Odyssey Logistics")),
```
