using Microsoft.EntityFrameworkCore;
using JobsWebScraper.Models;

namespace JobsWebScraper.Data
{
    public class MyAPIContext : DbContext
    {

        public MyAPIContext(DbContextOptions<MyAPIContext> options) : base(options) { }

        public DbSet<Job> Job { get; set; }

        public DbSet<ScrapeRun> ScrapeRuns { get; set; }

        public DbSet<Website> Websites { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ScrapeRun>(run =>
            {
                run.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(20);
                run.HasIndex(r => new { r.Company, r.StartedAt });
            });

            modelBuilder.Entity<Website>(site =>
            {
                site.HasIndex(w => w.Company).IsUnique();
                // Defaults for rows added with SQL; EF always sends the value, so a false Enabled stays false.
                site.Property(w => w.Settings).HasDefaultValue("{}").ValueGeneratedNever();
                site.Property(w => w.Enabled).HasDefaultValue(true).ValueGeneratedNever();
            });
        }
    }
}
