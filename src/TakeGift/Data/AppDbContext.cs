using Microsoft.EntityFrameworkCore;
using TakeGift.Models;

namespace TakeGift.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<GiftList> GiftLists => Set<GiftList>();
    public DbSet<GiftItem> GiftItems => Set<GiftItem>();
    public DbSet<Claim> Claims => Set<Claim>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GiftList>(entity =>
        {
            entity.ToTable("gift_lists");
            entity.HasIndex(x => x.PublicToken).IsUnique();
            entity.HasIndex(x => x.ManageToken).IsUnique();
            entity.Property(x => x.PublicToken).HasMaxLength(64);
            entity.Property(x => x.ManageToken).HasMaxLength(64);
            entity.Property(x => x.Title).HasMaxLength(120);
            entity.Property(x => x.Occasion).HasMaxLength(80);
            entity.Property(x => x.OwnerName).HasMaxLength(80);
            entity.Property(x => x.Note).HasMaxLength(500);

            entity.HasMany(x => x.Items)
                  .WithOne(x => x.GiftList!)
                  .HasForeignKey(x => x.GiftListId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GiftItem>(entity =>
        {
            entity.ToTable("gift_items");
            entity.Property(x => x.Title).HasMaxLength(120);
            entity.Property(x => x.Url).HasMaxLength(500);
            entity.Property(x => x.Note).HasMaxLength(500);
            entity.Property(x => x.Kind)
                  .HasConversion<string>()
                  .HasMaxLength(16);

            entity.HasOne(x => x.Claim)
                  .WithOne(x => x.GiftItem!)
                  .HasForeignKey<Claim>(x => x.GiftItemId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Claim>(entity =>
        {
            entity.ToTable("claims");
            entity.HasIndex(x => x.GiftItemId).IsUnique();
            entity.Property(x => x.ClaimerName).HasMaxLength(80);
            entity.Property(x => x.NameVisibility)
                  .HasConversion<string>()
                  .HasMaxLength(16);
            entity.Property(x => x.ClaimerToken).HasMaxLength(64);
        });
    }
}
