using Microsoft.EntityFrameworkCore;
using JobsWebScraper.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not set. See the README.");

builder.Services.AddDbContext<MyAPIContext>(options => options.UseSqlServer(connectionString));
//builder.Services.AddScoped<IRepository, Repository>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowSpecificOrigin",
        policyBuilder => policyBuilder.WithOrigins("https://ex-machin.github.io/WebScraper-Frontend/"));
});

var app = builder.Build();

if (string.IsNullOrEmpty(app.Configuration[JobsWebScraper.Services.ApiKeyAttribute.Setting]))
{
    app.Logger.LogWarning("\"{Setting}\" is not set, so scraping and changing jobs are refused. See the README.",
        JobsWebScraper.Services.ApiKeyAttribute.Setting);
}

// Bring the database up to date, so pulling new code never needs a separate "dotnet ef database update".
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<MyAPIContext>().Database.Migrate();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseCors(builder => builder
        .AllowAnyOrigin()
        .AllowAnyMethod()
        .AllowAnyHeader());
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
