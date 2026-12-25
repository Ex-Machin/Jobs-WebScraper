using System.Reflection;
using System.Text.Json;
using JobsWebScraper.Models;

namespace JobsWebScraper.Services
{
    /// <summary>Makes the scraper a <see cref="Website"/> row describes, and keeps the table in step with websites.json.</summary>
    static class WebsiteScrapers
    {
        private static readonly Dictionary<string, Type> Types = typeof(IScraper).Assembly.GetTypes()
            .Where(t => typeof(IScraper).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Builds the scraper from its constructor's parameters: "companyName" comes from <see cref="Website.Company"/>,
        /// the others from <see cref="Website.Settings"/> or their defaults.
        /// </summary>
        /// <exception cref="WebsiteSettingsException">The row names no scraper, or its settings don't fit it.</exception>
        public static IScraper Create(Website site)
        {
            if (!Types.TryGetValue(site.Scraper, out var type))
            {
                throw new WebsiteSettingsException($"There is no scraper called \"{site.Scraper}\"");
            }

            Dictionary<string, JsonElement> settings;
            try
            {
                settings = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                    string.IsNullOrWhiteSpace(site.Settings) ? "{}" : site.Settings) ?? [];
            }
            catch (JsonException ex)
            {
                throw new WebsiteSettingsException($"The settings aren't a JSON object: {ex.Message}");
            }

            var constructor = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            var parameters = constructor.GetParameters();

            var unknown = settings.Keys.Where(k => !parameters.Any(p => Same(p.Name, k)) || Same(k, "companyName")).ToList();
            if (unknown.Count > 0)
            {
                throw new WebsiteSettingsException($"{type.Name} has no setting {string.Join(", ", unknown.Select(k => $"\"{k}\""))}; "
                    + $"it takes {string.Join(", ", parameters.Where(p => !Same(p.Name, "companyName")).Select(p => $"\"{p.Name}\"").DefaultIfEmpty("none"))}");
            }

            var arguments = parameters.Select(p => Argument(p, site, settings)).ToArray();
            var scraper = (IScraper)constructor.Invoke(arguments);

            if (scraper.CompanyName != site.Company)
            {
                throw new WebsiteSettingsException($"{type.Name} always saves its jobs as \"{scraper.CompanyName}\", so the company must be that");
            }

            return scraper;
        }

        private static object? Argument(ParameterInfo parameter, Website site, Dictionary<string, JsonElement> settings)
        {
            if (Same(parameter.Name, "companyName"))
            {
                return site.Company;
            }

            var value = settings.FirstOrDefault(s => Same(s.Key, parameter.Name)).Value;
            if (value.ValueKind == JsonValueKind.Undefined)
            {
                return parameter.HasDefaultValue
                    ? parameter.DefaultValue
                    : throw new WebsiteSettingsException($"{parameter.Member.DeclaringType!.Name} needs the setting \"{parameter.Name}\"");
            }

            try
            {
                return value.Deserialize(parameter.ParameterType);
            }
            catch (JsonException)
            {
                throw new WebsiteSettingsException($"The setting \"{parameter.Name}\" must be {Describe(parameter.ParameterType)}, not {value}");
            }
        }

        private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static string Describe(Type type) => (Nullable.GetUnderlyingType(type) ?? type) switch
        {
            var t when t == typeof(string) => "text",
            var t when t == typeof(bool) => "true or false",
            var t when t == typeof(int) || t == typeof(long) => "a whole number",
            var t => t.Name,
        };

        /// <summary>An entry of websites.json.</summary>
        public record FileEntry(string Company, string Url, string Scraper, JsonElement? Settings);

        /// <summary>
        /// Adds the websites in the file that the table lacks, updates the address, scraper and settings of those it has,
        /// and removes the ones that came from the file but are no longer in it. <see cref="Website.Enabled"/> and
        /// the websites added straight to the table are left alone.
        /// </summary>
        public static void Sync(Data.MyAPIContext context, string path, ILogger logger)
        {
            var entries = JsonSerializer.Deserialize<List<FileEntry>>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

            var repeated = entries.GroupBy(e => e.Company, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repeated.Count > 0)
            {
                throw new InvalidOperationException($"{Path.GetFileName(path)} lists these companies more than once: {string.Join(", ", repeated)}");
            }

            var saved = context.Websites.ToList();
            var byCompany = saved.ToDictionary(w => w.Company, StringComparer.OrdinalIgnoreCase);

            foreach (var entry in entries)
            {
                string settings = entry.Settings is { ValueKind: JsonValueKind.Object } s ? s.GetRawText() : "{}";

                if (!byCompany.TryGetValue(entry.Company, out var site))
                {
                    site = new Website { Company = entry.Company };
                    context.Websites.Add(site);
                }
                else if (!site.FromFile)
                {
                    // Added by hand before it reached the file: the file takes it over from now on.
                    logger.LogInformation("{Company}: now kept in step with {File}", entry.Company, Path.GetFileName(path));
                }

                site.Company = entry.Company;
                site.Url = entry.Url;
                site.Scraper = entry.Scraper;
                site.Settings = settings;
                site.FromFile = true;
            }

            var listed = entries.Select(e => e.Company).ToHashSet(StringComparer.OrdinalIgnoreCase);
            context.Websites.RemoveRange(saved.Where(w => w.FromFile && !listed.Contains(w.Company)));
            context.SaveChanges();

            foreach (var site in context.Websites.AsEnumerable())
            {
                try
                {
                    Create(site);
                }
                catch (WebsiteSettingsException ex)
                {
                    logger.LogWarning("{Company}: {Problem}", site.Company, ex.Message);
                }
            }
        }
    }

    /// <summary>A <see cref="Website"/> row that doesn't describe a scraper that can be made.</summary>
    class WebsiteSettingsException(string message) : Exception(message);
}
