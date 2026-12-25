# The API and the scrapers, with Chromium for the websites that need a browser.
# Built by compose.yaml from the repository's root folder.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY JobsWebScraper/JobsWebScraper.csproj JobsWebScraper/
COPY JobsWebScraper.Data/JobsWebScraper.Data.csproj JobsWebScraper.Data/
RUN dotnet restore JobsWebScraper/JobsWebScraper.csproj
COPY JobsWebScraper/ JobsWebScraper/
COPY JobsWebScraper.Data/ JobsWebScraper.Data/
RUN dotnet publish JobsWebScraper/JobsWebScraper.csproj -c Release --no-restore -o /app

# Alpine, because its Chromium is a real package; Ubuntu's only installs a snap, which doesn't run in a container.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
# ICU because the SQL Server client needs it, fonts so pages lay out as they do on a desktop.
RUN apk add --no-cache icu-libs icu-data-full tzdata chromium chromium-chromedriver font-noto
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    CHROME_BIN=/usr/bin/chromium \
    CHROMEDRIVER_PATH=/usr/bin/chromedriver \
    Scraper__Headless=true
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "JobsWebScraper.dll"]
