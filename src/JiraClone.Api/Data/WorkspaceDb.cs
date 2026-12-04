using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace JiraClone.Api.Data;
public sealed class WorkspaceDb(DbContextOptions<WorkspaceDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ProjectMember>().HasKey(m => new { m.ProjectId, m.UserId });
        builder.Entity<ProjectMember>().HasOne<Project>().WithMany().HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<ProjectMember>().HasOne<IdentityUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<ProjectMember>().HasIndex(m => m.UserId);
        builder.Entity<Project>().HasIndex(p => p.Key).IsUnique();
        builder.Entity<Project>().Property(p => p.Key).HasMaxLength(12).IsRequired();
        builder.Entity<Project>().Property(p => p.Name).HasMaxLength(120).IsRequired();
    }
}
public sealed class Project
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ProjectMember
{
    public Guid ProjectId { get; set; }
    public string UserId { get; set; } = "";
}
