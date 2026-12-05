using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace JiraClone.Api.Data;
public sealed class WorkspaceDb(DbContextOptions<WorkspaceDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<WorkIssue> Issues => Set<WorkIssue>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<SprintIssue> SprintIssues => Set<SprintIssue>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<IssueActivity>().ToTable("IssueActivities");
        builder.Entity<IssueActivity>().HasOne<WorkIssue>().WithMany().HasForeignKey(a => new { a.ProjectId, a.IssueId }).HasPrincipalKey(i => new { i.ProjectId, i.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<IssueActivity>().HasIndex(a => new { a.ProjectId, a.IssueId, a.CreatedAt });
        builder.Entity<IssueActivity>().Property(a => a.Kind).HasMaxLength(40).IsRequired();
        builder.Entity<IssueComment>().ToTable("IssueComments");
        builder.Entity<IssueComment>().HasOne<WorkIssue>().WithMany().HasForeignKey(c => new { c.ProjectId, c.IssueId }).HasPrincipalKey(i => new { i.ProjectId, i.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<IssueComment>().HasOne<IdentityUser>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<IssueComment>().Property(c => c.Body).HasMaxLength(4000).IsRequired();
        builder.Entity<Sprint>().HasAlternateKey(s => new { s.ProjectId, s.Id });
        builder.Entity<Sprint>().HasOne<Project>().WithMany().HasForeignKey(s => s.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Sprint>().Property(s => s.Name).HasMaxLength(120).IsRequired();
        builder.Entity<Sprint>().Property(s => s.Goal).HasMaxLength(2000);
        builder.Entity<Sprint>().Property(s => s.State).HasConversion<string>();
        builder.Entity<Sprint>().HasIndex(s => new { s.ProjectId, s.State }).IsUnique().HasFilter("\"State\" = 'Active'");
        builder.Entity<SprintIssue>().HasKey(s => new { s.SprintId, s.IssueId });
        builder.Entity<SprintIssue>().HasOne<Sprint>().WithMany().HasForeignKey(s => new { s.ProjectId, s.SprintId }).HasPrincipalKey(s => new { s.ProjectId, s.Id }).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<SprintIssue>().HasOne<WorkIssue>().WithMany().HasForeignKey(s => new { s.ProjectId, s.IssueId }).HasPrincipalKey(i => new { i.ProjectId, i.Id }).OnDelete(DeleteBehavior.Cascade);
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

public enum SprintState { Planned, Active, Closed }
public sealed class Sprint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = "";
    public string Goal { get; set; } = "";
    public SprintState State { get; set; } = SprintState.Planned;
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
}
public sealed class SprintIssue
{
    public Guid ProjectId { get; set; }
    public Guid SprintId { get; set; }
    public Guid IssueId { get; set; }
}

public sealed class IssueComment {
 public Guid Id { get; set; } = Guid.NewGuid();
 public Guid ProjectId { get; set; }
 public Guid IssueId { get; set; }
 public string AuthorId { get; set; } = "";
 public string Body { get; set; } = "";
 public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class IssueActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public Guid IssueId { get; set; }
    public string ActorId { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? PreviousValue { get; set; }
    public string? CurrentValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
