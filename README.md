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

## Roadmap

The app is for finding jobs in Gdańsk, Sopot and Gdynia, at companies that mostly don't post on the big job boards. Some decisions are settled:

- Every run replaces a company's saved jobs with what its website shows now, so the list is always current. Old offers aren't kept as history.
- Jobs elsewhere in Poland stay in the list. A company with an office here may hire someone local for a remote role.
- A scraper that reads a page's HTML keeps the saved jobs when it finds nothing, because a redesign or a slow page also comes back empty. Seeing stale offers is better than losing real ones.
- The deployed app runs the `queue` branch. `master` is filled from the queue a few commits a day, to keep the GitHub profile active.

### Phase 1: browsing the jobs

- Done: filter jobs by remote, hybrid or on-site. Many scrapers leave the work type empty, so it is also worked out from the title and place ("Remote", "Zdalnie", "Hybrid", "Virtual"). Jobs that still don't say show under "Not stated".
- Done: write city names the same way everywhere ("Gdansk" becomes "Gdańsk", "Tricity" becomes "Trójmiasto", and the country, region and postal code are left out), so filtering by city works.

### Phase 2: more companies

- Finish the companies left over in the spreadsheet: EPAM, which needs its own scraper, then Siemens, Hitachi Energy, Yamaha, AMS and SoftServe. Retry Capgemini, Nethansa and DAC.digital, whose sites were down.
- Run the pracuj.pl companies from the dashboard once, and fix any that fail.
- Find more companies that don't post on the big job boards: Invest in Pomerania's investors, the Pomeranian special economic zone, tenants of office complexes such as Olivia, Alchemia and Garnizon, and suppliers of the shipyards and the port.
- Move the website list out of the code into a file or the database, so adding a company needs no rebuild.

### Phase 3: accounts

Signing in stays optional: anyone can browse and filter the jobs. An account adds features.

- **Users** mark offers as interesting, applied or hidden, and hidden offers drop out of their list. Marks are keyed by the offer's link, because every run saves the jobs anew, and a mark comes back if its offer reappears.
- **Admins** see the websites dashboard and run the scrapers. This replaces the shared developer password.
- People sign up with an email and password, or sign in with Google or GitHub. Email sign-up confirms the address, and a forgotten password is reset by email.
- Accounts use ASP.NET Core Identity in the web app, in the same database: hashed passwords, and a lockout per account rather than per address. The first admin is created from user-secrets, and so are the Google and GitHub app secrets.
- Users can delete their account, which deletes their marks too. A short privacy note says what is stored.

### Phase 4: deployment

- Deploy the `queue` branch behind a reverse proxy, over HTTPS.
- Make the app read each visitor's real address from the proxy, so logs and any limits by address see real visitors rather than the proxy.
- Give the database login only the rights it needs, and set up backups.
- Reach the websites that block the scraper. Try the company's job platform first, which is often unprotected, then a slower real browser. Leave alone sites that clearly refuse scraping.

### Phase 5: running on its own

- Scrape every website on a schedule, for example nightly. The API already runs one scrape at a time.
- Run the scrapers that make plain web requests in parallel, at most one or two requests per website at once. Keep the Chrome ones one at a time.
- Report websites that need a look, for example "Nothing found" several runs in a row, or a changed layout.
- Optionally, send a daily summary of jobs matching chosen keywords, by email or Telegram.

### Phase 6: tests

- Test each shared scraper against saved copies of real pages, and test the tricky logic: the eRecruiter and pracuj.pl completeness checks, and PageList's paging.
- Build and run the tests on GitHub for every push to `queue`.

### Code reviews

A cloud code review (`/code-review ultra` in Claude Code) checks the changes between a branch and its base. Two are planned:

1. After phases 1–2, the whole project. Run it through a pull request whose base is a branch at the first commit, so the review covers all the code.
2. After phases 3–4 (accounts and deployment), only the work since the first review. Run it through a pull request whose base is a branch at the last reviewed commit.

These pull requests are never merged. In between, `/code-review high` reviews each batch of work.
