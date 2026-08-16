using InventoryManager.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Data;

public sealed class InventoryDbContext : DbContext
{
    private readonly string? _databasePath;

    public InventoryDbContext()
    {
    }

    public InventoryDbContext(string databasePath)
    {
        _databasePath = databasePath;
    }

    public InventoryDbContext(DbContextOptions<InventoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<Item> Items => Set<Item>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite($"Data Source={_databasePath ?? DatabasePathProvider.GetDatabasePath()}");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Item>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.PartCode).HasMaxLength(64).IsRequired();
            entity.Property(item => item.SpCode).HasMaxLength(64).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Specification).HasMaxLength(500);
            entity.Property(item => item.Unit).HasMaxLength(32).IsRequired();
            entity.Property(item => item.TargetQuantity).HasColumnType("TEXT");
            entity.Property(item => item.Category).HasMaxLength(100);
            entity.Property(item => item.Note).HasMaxLength(1000);
            entity.Property(item => item.IsActive).HasDefaultValue(true);
            entity.Property(item => item.CreatedAt).IsRequired();
            entity.Property(item => item.UpdatedAt).IsRequired();
            entity.HasIndex(item => item.PartCode);
            entity.HasIndex(item => item.SpCode);
        });
    }
}
