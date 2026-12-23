using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace JobsWebScraper.Web.Services
{
    /// <summary>
    /// Checks the shared developer password ("Developer:Password") and slows down guessing:
    /// after five wrong passwords from one address, that address has to wait 15 minutes.
    /// </summary>
    public class DeveloperLogin(IConfiguration configuration)
    {
        public const string Role = "Developer";
        public const string Setting = "Developer:Password";

        private const int MaxFailures = 5;
        private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

        private readonly ConcurrentDictionary<string, (int Count, DateTime Since)> _failures = new();

        public bool IsSetUp => !string.IsNullOrEmpty(configuration[Setting]);

        public bool IsLockedOut(string client)
            => _failures.TryGetValue(client, out var failures)
               && failures.Count >= MaxFailures
               && DateTime.UtcNow - failures.Since < LockoutTime;

        public bool Check(string client, string password)
        {
            string? expected = configuration[Setting];

            if (string.IsNullOrEmpty(expected) || IsLockedOut(client))
            {
                return false;
            }

            // compared in constant time, so the response time gives nothing away about the password
            bool correct = CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(password)),
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)));

            if (correct)
            {
                _failures.TryRemove(client, out _);
            }
            else
            {
                _failures.AddOrUpdate(client,
                    _ => (1, DateTime.UtcNow),
                    (_, old) => DateTime.UtcNow - old.Since < LockoutTime ? (old.Count + 1, old.Since) : (1, DateTime.UtcNow));
            }

            return correct;
        }
    }
}
