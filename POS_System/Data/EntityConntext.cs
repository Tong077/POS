using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.VisualStudio.Web.CodeGenerators.Mvc.Templates.General;
using POS_System.Models;
using static Dapper.SqlMapper;

namespace POS_System.Data
{
    public class EntityConntext : IdentityDbContext<IdentityUser, IdentityRole, string>
    {
        public EntityConntext(DbContextOptions<EntityConntext> options) : base(options)
        { }
      
        public DbSet<Category> categories { get; set; }
        public DbSet<Customer> customers { get; set; }
        public DbSet<Inventory> inventories { get; set; }
        public DbSet<Product> products { get; set; }
        public DbSet<ProductImage> ProductImages { get; set; }
        public DbSet<Supplier> suppliers { get; set; }
        public DbSet<SaleDetail> saleDetails { get; set; }
        public DbSet<Sale> sales { get; set; }
        public DbSet<Currency> currencies { get; set; }
        public DbSet<ApplicationRole> ApplicationRoles { get; set; }

        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<StockMovement> StockMovements { get; set; }
        public DbSet<CashShift> CashShifts { get; set; }
        public DbSet<Setting> Settings { get; set; }
        public DbSet<ActivityLog> ActivityLogs { get; set; }
        public DbSet<SaleRefund> SaleRefunds { get; set; }
        public DbSet<CustomerPayment> CustomerPayments { get; set; }
        public DbSet<Expense> Expenses { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure ApplicationRole
            modelBuilder.Entity<ApplicationRole>(entity =>
            {
                entity.ToTable("ApplicationRoles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.Property(e => e.RoleName).IsRequired().HasMaxLength(256);
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.IsActive).HasDefaultValue(false);
                entity.HasIndex(e => e.RoleName).IsUnique(false);
            });

            // Configure IdentityRole
            modelBuilder.Entity<IdentityRole>(entity =>
            {
                entity.ToTable("AspNetRoles");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(128);
                entity.Property(e => e.Name).IsRequired().HasMaxLength(256);
                entity.Property(e => e.NormalizedName).IsRequired().HasMaxLength(256);
                entity.HasIndex(e => e.NormalizedName).IsUnique();
            });

            // Configure ApplicationUser
            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.ToTable("AspNetUsers");
                entity.Property(e => e.ImagePath).HasMaxLength(255);
                entity.Property(e => e.DisplayUsername).HasMaxLength(256);
                entity.HasIndex(e => e.NormalizedUserName).IsUnique(false);
                entity.HasIndex(e => e.NormalizedEmail).IsUnique(false);
            });

            modelBuilder.Entity<Product>(entity =>
            {
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.HasIndex(e => e.Barcode).IsUnique();
                entity.HasMany(e => e.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Sale>(entity =>
            {
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.Property(e => e.PaymentMethod).HasDefaultValue("Cash");
                entity.Property(e => e.Status).HasDefaultValue(SaleStatus.Completed);
                entity.HasIndex(e => e.SaleDate);
            });

            modelBuilder.Entity<SaleDetail>(entity =>
            {
                entity.Property(e => e.Price).HasPrecision(18, 4);
                entity.Property(e => e.CostPrice).HasPrecision(18, 4);
            });

            modelBuilder.Entity<Inventory>().Property(e => e.CostPrice).HasPrecision(18, 4);
            modelBuilder.Entity<Currency>().Property(e => e.ExchangeRate).HasPrecision(18, 6);

            modelBuilder.Entity<StockMovement>().HasIndex(e => new { e.ProductId, e.CreatedAt });

            modelBuilder.Entity<SaleRefund>(entity =>
            {
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.HasIndex(e => e.CreatedAt);
                entity.HasIndex(e => e.CashShiftId);
                entity.HasOne(e => e.Sale).WithMany().HasForeignKey(e => e.SaleId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<CustomerPayment>(entity =>
            {
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.HasIndex(e => e.CreatedAt);
                entity.HasIndex(e => e.CashShiftId);
                entity.HasOne(e => e.Customer).WithMany().HasForeignKey(e => e.CustomerId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<Expense>(entity =>
            {
                entity.Property(e => e.ExchangeRate).HasPrecision(18, 6);
                entity.HasIndex(e => e.Date);
                entity.HasIndex(e => e.CashShiftId);
            });

            modelBuilder.Entity<ActivityLog>().HasIndex(e => e.CreatedAt);

            // A cashier can have only one open shift
            modelBuilder.Entity<CashShift>().HasIndex(e => e.UserId).IsUnique().HasFilter("[ClosedAt] IS NULL");

            
        }

    }
}
