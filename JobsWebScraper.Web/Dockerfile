# The Blazor web app. Built by compose.yaml from the repository's root folder.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY JobsWebScraper.Web/JobsWebScraper.Web.csproj JobsWebScraper.Web/
COPY JobsWebScraper.Data/JobsWebScraper.Data.csproj JobsWebScraper.Data/
RUN dotnet restore JobsWebScraper.Web/JobsWebScraper.Web.csproj
COPY JobsWebScraper.Web/ JobsWebScraper.Web/
COPY JobsWebScraper.Data/ JobsWebScraper.Data/
RUN dotnet publish JobsWebScraper.Web/JobsWebScraper.Web.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
# ICU because the SQL Server client needs it.
RUN apk add --no-cache icu-libs icu-data-full tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
# The keys that sign the sign-in cookie, kept in a volume so a new container doesn't sign everyone out.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R $APP_UID /home/app
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "JobsWebScraper.Web.dll"]
