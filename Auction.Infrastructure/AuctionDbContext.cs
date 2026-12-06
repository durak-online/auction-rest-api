using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore;
using MassTransit;

namespace Auction.Infrastructure; 

public sealed class AuctionDbContext(DbContextOptions<AuctionDbContext> options) : DbContext(options)
{
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletReport> WalletReports => Set<WalletReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(b => 
        {
            b.HasIndex(u => u.Username).IsUnique();
            b.Property(u => u.Role).HasConversion<string>(); 
        });

        modelBuilder.Entity<Lot>(b =>
        {
            b.Property(l => l.Version).IsRowVersion(); 
            b.HasIndex(l => l.Status);
            b.HasIndex(l => l.EndsAt);
            b.HasIndex(l => new { l.Status, l.EndsAt }); // составной для оптимизации
            
            b.HasOne(l => l.LeaderUser)
                .WithMany()
                .HasForeignKey(l => l.LeaderUserId)
                .OnDelete(DeleteBehavior.SetNull); 
            
            b.HasOne(l => l.CreatorUser)
                .WithMany()
                .HasForeignKey(l => l.CreatorUserId)
                .OnDelete(DeleteBehavior.Restrict); 
        });

        modelBuilder.Entity<Bid>(b =>
        {
            b.HasIndex(x => x.LotId);
            b.HasIndex(x => x.UserId);
            b.HasIndex(x => new { x.UserId, x.PlacedAt });

            b.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Wallet>(b =>
        {
            b.HasKey(w => w.UserId);

            b.HasOne<User>()
                .WithOne()
                .HasForeignKey<Wallet>(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            b.Property(w => w.AvailableBalance).HasColumnType("numeric(18,2)");
            b.Property(w => w.ReservedBalance).HasColumnType("numeric(18,2)");

            b.ToTable(t => {
                t.HasCheckConstraint("CK_Wallet_Available_Positive", "\"AvailableBalance\" >= 0");
                t.HasCheckConstraint("CK_Wallet_Reserved_Positive", "\"ReservedBalance\" >= 0");
            });
        });

        modelBuilder.Entity<WalletReport>(b =>
        {
            b.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}