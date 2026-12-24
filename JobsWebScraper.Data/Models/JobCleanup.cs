using System.Text.RegularExpressions;

namespace JobsWebScraper.Models
{
    /// <summary>
    /// Writes every job's work type and city the same way, whichever website it came from,
    /// so the jobs page can filter them.
    /// </summary>
    public static class JobCleanup
    {
        // what the job boards send: "home-office" and "full-office" (pracuj.pl), "fully" and "none" (Teamtailor),
        // "ORA_HYBRID" (Oracle), "OnSite", "unspecified", ...
        private static readonly Regex HybridText = new(@"hybr", RegexOptions.IgnoreCase);
        private static readonly Regex RemoteText = new(@"remote|zdaln|home[- ]?office|^fully$|telecommut|virtual|anywhere", RegexOptions.IgnoreCase);
        private static readonly Regex OnSiteText = new(@"on[-_ ]?site|office|stacjonar|^none$", RegexOptions.IgnoreCase);

        // in a title or a place, only plain words count: "Remote Sensing Engineer" is rare, "office manager" is not
        private static readonly Regex HybridWord = new(@"\bhybr(id|ydow|ydow[aey])\w*", RegexOptions.IgnoreCase);
        private static readonly Regex RemoteWord = new(@"\b(remote(ly)?|zdaln\w*|home office|virtual)\b", RegexOptions.IgnoreCase);
        private static readonly Regex OnSiteWord = new(@"\b(on-?site|stacjonarn\w*)\b", RegexOptions.IgnoreCase);

        /// <summary>English and unaccented spellings of Polish cities, and the names for the Tricity.</summary>
        private static readonly (Regex Spelling, string City)[] Cities =
        [
            (new(@"\bGdansk\b", RegexOptions.IgnoreCase), "Gdańsk"),
            (new(@"\b(Tri-?city|Trojmiasto|Trójmiasto)\b", RegexOptions.IgnoreCase), "Trójmiasto"),
            (new(@"\bWarsaw\b", RegexOptions.IgnoreCase), "Warszawa"),
            (new(@"\b(Krakow|Cracow)\b", RegexOptions.IgnoreCase), "Kraków"),
            (new(@"\bWroclaw\b", RegexOptions.IgnoreCase), "Wrocław"),
            (new(@"\bLodz\b", RegexOptions.IgnoreCase), "Łódź"),
            (new(@"\bPoznan\b", RegexOptions.IgnoreCase), "Poznań"),
            (new(@"\bBialystok\b", RegexOptions.IgnoreCase), "Białystok"),
            (new(@"\bRzeszow\b", RegexOptions.IgnoreCase), "Rzeszów"),
            (new(@"\bTorun\b", RegexOptions.IgnoreCase), "Toruń"),
            (new(@"\bCzestochowa\b", RegexOptions.IgnoreCase), "Częstochowa"),
        ];

        /// <summary>Parts of a place that say nothing a filter needs: the country, a region or a postal code.</summary>
        private static readonly Regex NoisePart = new(
            @"^(Poland|Polska|PL|POL|\d{2}-\d{3}|(Lesser|Greater) Poland|(\p{L}+ )*(Voivodeship|Province)|(województwo )?("
            + "dolnośląskie|dolnoslaskie|kujawsko-pomorskie|lubelskie|lubuskie|łódzkie|lodzkie|małopolskie|malopolskie|"
            + "mazowieckie|opolskie|podkarpackie|podlaskie|pomorskie|śląskie|slaskie|świętokrzyskie|swietokrzyskie|"
            + "warmińsko-mazurskie|warminsko-mazurskie|wielkopolskie|zachodniopomorskie))$",
            RegexOptions.IgnoreCase);

        // "Gdansk Poland" -> "Gdansk", but "Lesser Poland" and "Greater Poland" are regions, dropped whole below
        private static readonly Regex TrailingCountry = new(@"(?<!\b(Lesser|Greater))\s+(Poland|Polska)$", RegexOptions.IgnoreCase);
        private static readonly Regex PostalCode = new(@"\b\d{2}-\d{3}\b");

        public static void Tidy(Job job)
        {
            job.City = TidyCity(job.City ?? "");
            job.WorkingType = WorkType(job.WorkingType ?? "", job.Title ?? "", job.City);
        }

        /// <summary>Remote, Hybrid, On-site, or empty when the offer doesn't say.</summary>
        public static string WorkType(string stated, string title, string city)
        {
            stated = stated.Trim();

            if (stated.Length > 0)
            {
                // hybrid first: "hybrid (2 days in the office)"; remote before on-site: "home-office" has "office" in it
                if (HybridText.IsMatch(stated)) return WorkTypes.Hybrid;
                if (RemoteText.IsMatch(stated)) return WorkTypes.Remote;
                if (OnSiteText.IsMatch(stated)) return WorkTypes.OnSite;
            }

            string text = $"{title} {city}";
            if (HybridWord.IsMatch(text)) return WorkTypes.Hybrid;
            if (RemoteWord.IsMatch(text)) return WorkTypes.Remote;
            if (OnSiteWord.IsMatch(text)) return WorkTypes.OnSite;

            return "";
        }

        /// <summary>"Gdansk, Pomeranian Voivodeship, Poland" -> "Gdańsk"; "Warszawa, PL, 02-460" -> "Warszawa".</summary>
        public static string TidyCity(string city)
        {
            string tidy = city;
            foreach (var (spelling, name) in Cities)
            {
                tidy = spelling.Replace(tidy, name);
            }

            var parts = tidy.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(part => TrailingCountry.Replace(PostalCode.Replace(part, "").Trim(), ""))
                .Select(part => string.Join(' ', part.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
                .Where(part => part.Length > 0 && !NoisePart.IsMatch(part))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // keep a place that is only a country or region, such as "Poland", rather than leave it empty
            return parts.Count > 0 ? string.Join(", ", parts) : tidy.Trim();
        }
    }
}
