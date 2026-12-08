using EorProvider.Api.Infrastructure.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Provider> Providers => Set<Provider>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Provider>(provider =>
        {
            provider.Property(p => p.Name).HasMaxLength(200);
            provider.Property(p => p.Website).HasMaxLength(500);
            provider.HasIndex(p => p.Name).IsUnique();
        });
    }
}
