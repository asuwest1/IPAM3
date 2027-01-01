using Microsoft.EntityFrameworkCore;
using IPAM3.Models;

namespace IPAM3.Data;

public class IpamDbContext : DbContext
{
    public IpamDbContext(DbContextOptions<IpamDbContext> options) : base(options) { }

    public DbSet<Vlan> Vlans => Set<Vlan>();
    public DbSet<IpAddress> IpAddresses => Set<IpAddress>();
    public DbSet<VlanTag> VlanTags => Set<VlanTag>();
    public DbSet<ImportLog> ImportLogs => Set<ImportLog>();
    public DbSet<AccessGroup> AccessGroups => Set<AccessGroup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vlan>(entity =>
        {
            entity.HasIndex(e => e.Cidr).IsUnique();
            entity.HasMany(e => e.IpAddresses)
                .WithOne(e => e.Vlan)
                .HasForeignKey(e => e.VlanId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.VlanTags)
                .WithOne(e => e.Vlan)
                .HasForeignKey(e => e.VlanId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IpAddress>(entity =>
        {
            entity.HasIndex(e => e.Address).IsUnique();
            entity.HasIndex(e => new { e.VlanId, e.Status });
        });

        modelBuilder.Entity<VlanTag>(entity =>
        {
            entity.HasIndex(e => new { e.VlanId, e.Tag }).IsUnique();
        });

        modelBuilder.Entity<ImportLog>(entity =>
        {
            entity.HasIndex(e => e.Timestamp);
        });
    }
}
