using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JobsWebScraper.Services
{
    /// <summary>
    /// Lets a request through only when its "X-Api-Key" header matches the "Api:Key" setting.
    /// Put it on endpoints that scrape or change jobs; reading jobs stays open to everyone.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class ApiKeyAttribute : Attribute, IAuthorizationFilter
    {
        public const string Header = "X-Api-Key";
        public const string Setting = "Api:Key";

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            string? expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()[Setting];

            if (string.IsNullOrEmpty(expected))
            {
                // without a key every protected request is refused, so a missing setting never opens the API
                context.Result = new ObjectResult($"The API key is not set up. Set \"{Setting}\", see the README.")
                {
                    StatusCode = StatusCodes.Status503ServiceUnavailable,
                };
                return;
            }

            string given = context.HttpContext.Request.Headers[Header].ToString();

            if (!SameText(given, expected))
            {
                context.Result = new UnauthorizedObjectResult($"Send the API key in the \"{Header}\" header.");
            }
        }

        /// <summary>Compares in constant time, so the response time gives nothing away about the key.</summary>
        private static bool SameText(string a, string b)
            => CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
    }
}
