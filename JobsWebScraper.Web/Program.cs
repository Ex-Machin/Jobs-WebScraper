using JobsWebScraper.Data;
using JobsWebScraper.Web.Components;
using JobsWebScraper.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not set. See the README.");

// A Blazor Server circuit is long-lived, so a scoped DbContext would live for the whole
// session and could be used concurrently by overlapping renders. Create one per operation.
builder.Services.AddDbContextFactory<MyAPIContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddBlazorBootstrap();

// Developers sign in with one shared password; the cookie keeps them signed in for 12 hours.
builder.Services.AddSingleton<DeveloperLogin>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.Cookie.Name = "JobsWebScraper.Developer";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddHttpClient<JobsApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["JobsApi:BaseUrl"]!);

    // Scraping needs the API key; both apps read it from the same user-secrets.
    if (builder.Configuration["Api:Key"] is { Length: > 0 } apiKey)
    {
        client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    }
    // Scraping every website, one after another and some in Chrome, takes well over an hour.
    client.Timeout = TimeSpan.FromHours(3);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

// The form in the top bar posts here; reading a form field makes ASP.NET Core check its antiforgery token.
app.MapPost("/account/logout", async (HttpContext context, [FromForm] string? returnUrl) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("~/");
});
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
