using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using AbhiPay.Models;

namespace AbhiPay.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<UserProfile> UserProfiles { get; set; }
        public DbSet<BankAccount> BankAccounts { get; set; }
        public DbSet<Transaction> Transactions { get; set; }
        public DbSet<Wallet> Wallets { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Configure UserProfile
            builder.Entity<UserProfile>(entity =>
            {
                entity.HasIndex(e => e.UserId).IsUnique();
                entity.HasIndex(e => e.MobileNumber).IsUnique();
                entity.Property(e => e.DateOfBirth).HasColumnType("date");
            });

            // Configure BankAccount
            builder.Entity<BankAccount>(entity =>
            {
                entity.HasIndex(e => new { e.UserProfileId, e.AccountNumber }).IsUnique();
                entity.HasOne(e => e.UserProfile)
                      .WithMany(e => e.BankAccounts)
                      .HasForeignKey(e => e.UserProfileId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure Transaction
            builder.Entity<Transaction>(entity =>
            {
                entity.HasIndex(e => e.TransactionId).IsUnique();
                entity.HasOne(e => e.UserProfile)
                      .WithMany(e => e.Transactions)
                      .HasForeignKey(e => e.UserProfileId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure Wallet
            builder.Entity<Wallet>(entity =>
            {
                entity.HasIndex(e => e.UserProfileId).IsUnique();
                entity.HasOne(e => e.UserProfile)
                      .WithOne(e => e.Wallet)
                      .HasForeignKey<Wallet>(e => e.UserProfileId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Configure Notification
            builder.Entity<Notification>(entity =>
            {
                entity.HasIndex(e => new { e.UserId, e.CreatedAt });
                entity.HasIndex(e => new { e.UserId, e.IsRead });
            });
        }
    }
}
