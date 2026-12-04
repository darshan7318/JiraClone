using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace JiraClone.Api.Data;
public sealed class WorkspaceDb(DbContextOptions<WorkspaceDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<WorkIssue> Issues => Set<WorkIssue>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<WorkIssue>().HasIndex(i => new { i.ProjectId, i.Number }).IsUnique();
        builder.Entity<WorkIssue>().HasAlternateKey(i => new { i.ProjectId, i.Id });
        builder.Entity<WorkIssue>().HasOne<Project>().WithMany().HasForeignKey(i => i.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<WorkIssue>().HasOne<WorkIssue>().WithMany().HasForeignKey(i => new { i.ProjectId, i.ParentId }).HasPrincipalKey(i => new { i.ProjectId, i.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WorkIssue>().HasOne<IdentityUser>().WithMany().HasForeignKey(i => i.ReporterId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WorkIssue>().HasOne<IdentityUser>().WithMany().HasForeignKey(i => i.AssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WorkIssue>().Property(i => i.Title).HasMaxLength(200).IsRequired();
        builder.Entity<WorkIssue>().Property(i => i.Description).HasMaxLength(10000);
        builder.Entity<WorkIssue>().Property(i => i.Type).HasConversion<string>();
        builder.Entity<WorkIssue>().Property(i => i.Status).HasConversion<string>();
        builder.Entity<WorkIssue>().Property(i => i.Priority).HasConversion<string>();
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

public enum IssueType { Epic, Story, Task, Bug, Subtask }
public enum IssueStatus { Todo, InProgress, Done }
public enum IssuePriority { Low, Medium, High, Critical }
public sealed class WorkIssue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public int Number { get; set; }
    public Guid? ParentId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public IssueType Type { get; set; } = IssueType.Task;
    public IssueStatus Status { get; set; } = IssueStatus.Todo;
    public IssuePriority Priority { get; set; } = IssuePriority.Medium;
    public string ReporterId { get; set; } = "";
    public string? AssigneeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
