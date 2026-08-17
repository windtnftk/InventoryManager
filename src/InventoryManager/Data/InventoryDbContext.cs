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
    public DbSet<InventoryCheck> InventoryChecks => Set<InventoryCheck>();
    public DbSet<InventoryCheckItem> InventoryCheckItems => Set<InventoryCheckItem>();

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
            entity.Property(item => item.SpCode).HasMaxLength(64);
            entity.Property(item => item.Name).HasMaxLength(200).IsRequired();
            entity.Property(item => item.Specification).HasMaxLength(500);
            entity.Property(item => item.Unit).HasMaxLength(32).IsRequired();
            entity.Property(item => item.TargetQuantity).HasColumnType("INTEGER");
            entity.Property(item => item.Category).HasMaxLength(100);
            entity.Property(item => item.Note).HasMaxLength(1000);
            entity.Property(item => item.IsCritical).HasDefaultValue(false);
            entity.Property(item => item.IsActive).HasDefaultValue(true);
            entity.Property(item => item.CreatedAt).IsRequired();
            entity.Property(item => item.UpdatedAt).IsRequired();
            entity.HasIndex(item => item.PartCode);
            entity.HasIndex(item => item.SpCode);
        });

        modelBuilder.Entity<InventoryCheck>(entity =>
        {
            entity.HasKey(check => check.Id);
            entity.Property(check => check.CheckDate).IsRequired();
            entity.Property(check => check.Note).HasMaxLength(1000);
            entity.Property(check => check.CreatedAt).IsRequired();
            entity.HasMany(check => check.Items)
                .WithOne(item => item.InventoryCheck)
                .HasForeignKey(item => item.InventoryCheckId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(check => check.CheckDate);
        });

        modelBuilder.Entity<InventoryCheckItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.SpCodeSnapshot).HasMaxLength(64);
            entity.Property(item => item.NameSnapshot).HasMaxLength(200).IsRequired();
            entity.Property(item => item.SpecificationSnapshot).HasMaxLength(500);
            entity.Property(item => item.UnitSnapshot).HasMaxLength(32).IsRequired();
            entity.Property(item => item.CategorySnapshot).HasMaxLength(100);
            entity.Property(item => item.TargetQuantitySnapshot).HasColumnType("INTEGER");
            entity.Property(item => item.StockQuantity).HasColumnType("INTEGER");
            entity.Property(item => item.PurchaseQuantity).HasColumnType("INTEGER");
            entity.HasOne(item => item.Item)
                .WithMany()
                .HasForeignKey(item => item.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(item => item.InventoryCheckId);
            entity.HasIndex(item => item.ItemId);
        });
    }
}
