using Auction.Domain.Models;
using Microsoft.EntityFrameworkCore; 

namespace Auction.Infrastructure; 

public sealed class AuctionDbContext(DbContextOptions<AuctionDbContext> options) : DbContext(options)
{
    public DbSet<Lot> Lots => Set<Lot>();
    public DbSet<Bid> Bids => Set<Bid>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();

        modelBuilder.Entity<Lot>(b =>
        {
            b.Property(l => l.Version).IsRowVersion(); 
            b.HasIndex(l => l.Status);
            b.HasIndex(l => l.EndsAt);
        });

        modelBuilder.Entity<Bid>(b =>
        {
            b.HasIndex(x => x.LotId);
            b.HasIndex(x => x.UserId);
        });
    }
}