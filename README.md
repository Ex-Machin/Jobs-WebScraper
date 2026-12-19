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

3. Create the database:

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

> The API has no login. Anyone who can reach it can start scrapers and delete jobs, so don't expose it to the internet.

## Adding a company

Add a class that implements `IScraper` in `JobsWebScraper/Scrapers`, then add it to the list in `AutomationController`.
