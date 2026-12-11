using InventoryManager.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<InventoryItem> Inventory => Set<InventoryItem>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();

        b.Entity<InventoryItem>(e =>
        {
            e.Property(i => i.Sku).IsRequired();
            e.HasIndex(i => i.Sku).IsUnique();
            e.HasIndex(i => i.Barcode).IsUnique();
            e.HasOne(i => i.Category).WithMany().HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Supplier).WithMany().HasForeignKey(i => i.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<InventoryMovement>(e =>
        {
            e.HasKey(x => new { x.ItemsId, x.MovementId });
            e.HasOne(x => x.Item).WithMany(i => i.Movements).HasForeignKey(x => x.ItemsId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Movement).WithMany(m => m.Lines).HasForeignKey(x => x.MovementId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
