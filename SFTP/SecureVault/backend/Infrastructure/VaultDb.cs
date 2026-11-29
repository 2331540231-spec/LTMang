using Microsoft.EntityFrameworkCore;
using SecureVault.Domain;
namespace SecureVault.Infrastructure;
public sealed class VaultDb(DbContextOptions<VaultDb> options):DbContext(options) {
    public DbSet<AppUser> Users=>Set<AppUser>();
    public DbSet<StoredFile> Files=>Set<StoredFile>();
    public DbSet<AuditEvent> AuditEvents=>Set<AuditEvent>();
    protected override void OnModelCreating(ModelBuilder b) {
        b.Entity<AppUser>().HasIndex(x=>x.NormalizedEmail).IsUnique();
        b.Entity<AppUser>().ToTable(t=>t.HasCheckConstraint("CK_Users_Role","[Role] IN ('Admin','Member','Auditor')"));
        b.Entity<StoredFile>().HasIndex(x=>x.RemotePath).IsUnique();
        b.Entity<StoredFile>().HasIndex(x=>new{x.OwnerId,x.State,x.UpdatedAt});
        b.Entity<StoredFile>().HasOne(x=>x.Owner).WithMany().HasForeignKey(x=>x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<StoredFile>().ToTable(t=>{t.HasCheckConstraint("CK_Files_Size","[SizeBytes] > 0");t.HasCheckConstraint("CK_Files_State","[State] IN ('Pending','Ready','Failed','Deleting','DeleteFailed','Deleted')");});
        b.Entity<AuditEvent>().HasIndex(x=>x.CreatedAt);
        b.Entity<AuditEvent>().HasIndex(x=>new{x.ActorId,x.CreatedAt});
        b.Entity<AuditEvent>().HasOne(x=>x.Actor).WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AuditEvent>().HasOne(x=>x.File).WithMany().HasForeignKey(x=>x.FileId).OnDelete(DeleteBehavior.Restrict);
    }
}
