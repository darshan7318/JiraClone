using JiraClone.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Threading.RateLimiting;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<WorkspaceDb>(options => options.UseSqlite(builder.Configuration.GetConnectionString("Workspace") ?? "Data Source=workspace.db"));
builder.Services.AddIdentityCore<IdentityUser>(options => {
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = true;
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<WorkspaceDb>().AddSignInManager();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options => {
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAntiforgery(options => {
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options => {
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddAuthorization();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WorkspaceDb>();
    await db.Database.EnsureCreatedAsync();
    // Compatibility upgrade for preview databases created before project membership.
    await using (var transaction = await db.Database.BeginTransactionAsync())
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "ProjectMembers" (
                "ProjectId" TEXT NOT NULL,
                "UserId" TEXT NOT NULL,
                CONSTRAINT "PK_ProjectMembers" PRIMARY KEY ("ProjectId", "UserId"),
                CONSTRAINT "FK_ProjectMembers_Projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_ProjectMembers_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_ProjectMembers_UserId" ON "ProjectMembers" ("UserId");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "Issues" (
                "Id" TEXT NOT NULL PRIMARY KEY,
                "ProjectId" TEXT NOT NULL,
                "Number" INTEGER NOT NULL,
                "ParentId" TEXT NULL,
                "Title" TEXT NOT NULL,
                "Description" TEXT NOT NULL,
                "Type" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "Priority" TEXT NOT NULL,
                "ReporterId" TEXT NOT NULL,
                "AssigneeId" TEXT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NOT NULL,
                UNIQUE ("ProjectId", "Id"),
                FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE,
                FOREIGN KEY ("ProjectId", "ParentId") REFERENCES "Issues" ("ProjectId", "Id") ON DELETE RESTRICT,
                FOREIGN KEY ("ReporterId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT,
                FOREIGN KEY ("AssigneeId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE UNIQUE INDEX IF NOT EXISTS "IX_Issues_ProjectId_Number" ON "Issues" ("ProjectId", "Number");""");
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_Issues_ProjectId_ParentId" ON "Issues" ("ProjectId", "ParentId");""");
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_Issues_ReporterId" ON "Issues" ("ReporterId");""");
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_Issues_AssigneeId" ON "Issues" ("AssigneeId");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "Sprints" (
                "Id" TEXT NOT NULL PRIMARY KEY, "ProjectId" TEXT NOT NULL,
                "Name" TEXT NOT NULL, "Goal" TEXT NOT NULL, "State" TEXT NOT NULL,
                "StartsAt" TEXT NULL, "EndsAt" TEXT NULL,
                UNIQUE ("ProjectId", "Id"),
                FOREIGN KEY ("ProjectId") REFERENCES "Projects" ("Id") ON DELETE CASCADE
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE UNIQUE INDEX IF NOT EXISTS "IX_Sprints_ProjectId_State" ON "Sprints" ("ProjectId", "State") WHERE "State" = 'Active';""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "SprintIssues" (
                "ProjectId" TEXT NOT NULL, "SprintId" TEXT NOT NULL, "IssueId" TEXT NOT NULL,
                PRIMARY KEY ("SprintId", "IssueId"),
                FOREIGN KEY ("ProjectId", "SprintId") REFERENCES "Sprints" ("ProjectId", "Id") ON DELETE CASCADE,
                FOREIGN KEY ("ProjectId", "IssueId") REFERENCES "Issues" ("ProjectId", "Id") ON DELETE CASCADE
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_SprintIssues_ProjectId_IssueId" ON "SprintIssues" ("ProjectId", "IssueId");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "IssueComments" (
                "Id" TEXT NOT NULL PRIMARY KEY, "ProjectId" TEXT NOT NULL, "IssueId" TEXT NOT NULL,
                "AuthorId" TEXT NOT NULL, "Body" TEXT NOT NULL, "CreatedAt" TEXT NOT NULL,
                FOREIGN KEY ("ProjectId", "IssueId") REFERENCES "Issues" ("ProjectId", "Id") ON DELETE CASCADE,
                FOREIGN KEY ("AuthorId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_IssueComments_ProjectId_IssueId" ON "IssueComments" ("ProjectId", "IssueId");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "IssueActivities" (
                "Id" TEXT NOT NULL PRIMARY KEY, "ProjectId" TEXT NOT NULL, "IssueId" TEXT NOT NULL,
                "ActorId" TEXT NOT NULL, "Kind" TEXT NOT NULL, "PreviousValue" TEXT NULL,
                "CurrentValue" TEXT NULL, "CreatedAt" TEXT NOT NULL,
                FOREIGN KEY ("ProjectId", "IssueId") REFERENCES "Issues" ("ProjectId", "Id") ON DELETE CASCADE
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_IssueActivities_ProjectId_IssueId_CreatedAt" ON "IssueActivities" ("ProjectId", "IssueId", "CreatedAt");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "IssueAttachments" (
                "Id" TEXT NOT NULL PRIMARY KEY, "ProjectId" TEXT NOT NULL, "IssueId" TEXT NOT NULL,
                "Name" TEXT NOT NULL, "Content" BLOB NOT NULL, "Size" INTEGER NOT NULL,
                "UploaderId" TEXT NOT NULL, "CreatedAt" TEXT NOT NULL,
                CHECK ("Size" BETWEEN 1 AND 5242880 AND length("Content") = "Size"),
                FOREIGN KEY ("ProjectId", "IssueId") REFERENCES "Issues" ("ProjectId", "Id") ON DELETE CASCADE
            );
            """);
        await db.Database.ExecuteSqlRawAsync("""CREATE INDEX IF NOT EXISTS "IX_IssueAttachments_ProjectId_IssueId" ON "IssueAttachments" ("ProjectId", "IssueId");""");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER IF NOT EXISTS "IssueAttachments_Quota" BEFORE INSERT ON "IssueAttachments"
            WHEN (SELECT COALESCE(SUM("Size"), 0) FROM "IssueAttachments" WHERE "ProjectId" = NEW."ProjectId") + NEW."Size" > 52428800
            OR (SELECT COUNT(*) FROM "IssueAttachments" WHERE "ProjectId" = NEW."ProjectId" AND "IssueId" = NEW."IssueId") >= 50
            BEGIN SELECT RAISE(ABORT, 'Attachment quota exceeded'); END;
            """);
        await transaction.CommitAsync();
    }
    var email = builder.Configuration["Bootstrap:Email"];
    var password = builder.Configuration["Bootstrap:Password"];
    if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password))
    {
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await users.Users.AnyAsync())
        {
            if (!await roles.RoleExistsAsync("Administrator"))
            {
                var roleResult = await roles.CreateAsync(new IdentityRole("Administrator"));
                if (!roleResult.Succeeded) throw new InvalidOperationException("Administrator role provisioning failed.");
            }
            var user = new IdentityUser { UserName = email, Email = email, LockoutEnabled = true };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded) throw new InvalidOperationException("Administrator provisioning failed.");
            var assigned = await users.AddToRoleAsync(user, "Administrator");
            if (!assigned.Succeeded) { await users.DeleteAsync(user); throw new InvalidOperationException("Administrator role assignment failed."); }
        }
    }
}
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", service = "JiraClone" }));
app.MapGet("/api/auth/csrf", (HttpContext context, IAntiforgery antiforgery) => {
    context.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken });
});
app.MapPost("/api/auth/login", async (LoginRequest request, HttpContext context, IAntiforgery antiforgery, SignInManager<IdentityUser> signIn) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password)) return Results.BadRequest();
    var result = await signIn.PasswordSignInAsync(request.Email, request.Password, false, true);
    return result.Succeeded ? Results.Ok() : Results.Unauthorized();
}).RequireRateLimiting("login");
app.MapPost("/api/auth/logout", async (HttpContext context, IAntiforgery antiforgery, SignInManager<IdentityUser> signIn) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await signIn.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();
app.MapGet("/api/auth/me", (HttpContext context, UserManager<IdentityUser> users) => Results.Ok(new { id = users.GetUserId(context.User), name = context.User.Identity?.Name, administrator = context.User.IsInRole("Administrator") })).RequireAuthorization();
app.MapGet("/api/projects", async (WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    var userId = users.GetUserId(context.User);
    var query = db.Projects.AsNoTracking();
    if (!context.User.IsInRole("Administrator")) query = query.Where(p => db.ProjectMembers.Any(m => m.ProjectId == p.Id && m.UserId == userId));
    return Results.Ok(await query.OrderBy(p => p.Key).ToListAsync());
}).RequireAuthorization();
app.MapPost("/api/projects", async (ProjectRequest request, WorkspaceDb db, HttpContext context, IAntiforgery antiforgery) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var key = request.Key?.Trim().ToUpperInvariant() ?? "";
    var name = request.Name?.Trim() ?? "";
    if (!System.Text.RegularExpressions.Regex.IsMatch(key, "^[A-Z][A-Z0-9]{1,11}$") || name.Length is < 1 or > 120)
        return Results.BadRequest(new { error = "Invalid project key or name." });
    if (await db.Projects.AnyAsync(p => p.Key == key)) return Results.Conflict();
    var project = new Project { Key = key, Name = name };
    db.Projects.Add(project);
    try { await db.SaveChangesAsync(); }
    catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException sqlite && sqlite.SqliteExtendedErrorCode == 2067) { return Results.Conflict(); }
    return Results.Created($"/api/projects/{project.Id}", project);
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapGet("/api/projects/{id:guid}", async (Guid id, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    var userId = users.GetUserId(context.User);
    var admin = context.User.IsInRole("Administrator");
    var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && (admin || db.ProjectMembers.Any(m => m.ProjectId == p.Id && m.UserId == userId)));
    return project is null ? Results.NotFound() : Results.Ok(project);
}).RequireAuthorization();
app.MapPut("/api/projects/{id:guid}", async (Guid id, RenameProjectRequest request, WorkspaceDb db, HttpContext context, IAntiforgery antiforgery) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var name = request.Name?.Trim() ?? "";
    if (name.Length is < 1 or > 120) return Results.BadRequest();
    var project = await db.Projects.FindAsync(id);
    if (project is null) return Results.NotFound();
    project.Name = name;
    await db.SaveChangesAsync();
    return Results.Ok(project);
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapGet("/api/users", async (UserManager<IdentityUser> users) => Results.Ok(await users.Users.AsNoTracking().OrderBy(u => u.UserName).Select(u => new { u.Id, u.Email }).ToListAsync())).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapPost("/api/users", async (CreateMemberRequest request, UserManager<IdentityUser> users, HttpContext context, IAntiforgery antiforgery) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var email = request.Email?.Trim() ?? "";
    if (email.Length > 254 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) || string.IsNullOrEmpty(request.Password) || request.Password.Length > 128) return Results.BadRequest();
    var user = new IdentityUser { UserName = email, Email = email, LockoutEnabled = true };
    var result = await users.CreateAsync(user, request.Password);
    if (!result.Succeeded) {
        if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail")) return Results.Conflict();
        return Results.BadRequest(new { errors = result.Errors.Select(e => e.Code) });
    }
    return Results.Created("/api/users", new { user.Id, user.Email });
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapGet("/api/projects/{id:guid}/members", async (Guid id, WorkspaceDb db) => {
    if (!await db.Projects.AnyAsync(p => p.Id == id)) return Results.NotFound();
    return Results.Ok(await (from m in db.ProjectMembers join u in db.Users on m.UserId equals u.Id where m.ProjectId == id select new { u.Id, u.Email }).ToListAsync());
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapPut("/api/projects/{id:guid}/members/{userId}", async (Guid id, string userId, WorkspaceDb db, HttpContext context, IAntiforgery antiforgery) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    if (!await db.Projects.AnyAsync(p => p.Id == id) || !await db.Users.AnyAsync(u => u.Id == userId)) return Results.NotFound();
    if (!await db.ProjectMembers.AnyAsync(m => m.ProjectId == id && m.UserId == userId)) {
        db.ProjectMembers.Add(new ProjectMember { ProjectId = id, UserId = userId });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException sqlite && sqlite.SqliteExtendedErrorCode is 1555 or 2067) { }
    }
    return Results.NoContent();
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
app.MapDelete("/api/projects/{id:guid}/members/{userId}", async (Guid id, string userId, WorkspaceDb db, HttpContext context, IAntiforgery antiforgery) => {
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await db.ProjectMembers.Where(m => m.ProjectId == id && m.UserId == userId).ExecuteDeleteAsync();
    return Results.NoContent();
}).RequireAuthorization(policy => policy.RequireRole("Administrator"));
var issues = app.MapGroup("/api/projects/{projectId:guid}/issues").RequireAuthorization();
issues.MapGet("", async (Guid projectId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    return Results.Ok(await db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId).OrderBy(i => i.Number).ToListAsync());
});
// Sprint 07: bounded, project-scoped search; existing issue directory remains compatible.
issues.MapGet("/search", async (Guid projectId, string? q, string? status, string? priority, string? type, int? page, int? pageSize, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    var index = page ?? 0;
    var size = pageSize ?? 25;
    var term = q?.Trim() ?? "";
    if (index < 0 || index > 10000 || size < 1 || size > 100 || term.Length > 200) return Results.BadRequest();
    var query = db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId);
    if (term.Length > 0) query = query.Where(i => i.Title.Contains(term) || i.Description.Contains(term));
    if (status is not null) {
        if (!Enum.TryParse<IssueStatus>(status, true, out var value) || !Enum.IsDefined(value) || !string.Equals(value.ToString(), status, StringComparison.OrdinalIgnoreCase)) return Results.BadRequest();
        query = query.Where(i => i.Status == value);
    }
    if (priority is not null) {
        if (!Enum.TryParse<IssuePriority>(priority, true, out var value) || !Enum.IsDefined(value) || !string.Equals(value.ToString(), priority, StringComparison.OrdinalIgnoreCase)) return Results.BadRequest();
        query = query.Where(i => i.Priority == value);
    }
    if (type is not null) {
        if (!Enum.TryParse<IssueType>(type, true, out var value) || !Enum.IsDefined(value) || !string.Equals(value.ToString(), type, StringComparison.OrdinalIgnoreCase)) return Results.BadRequest();
        query = query.Where(i => i.Type == value);
    }
    var rows = await query.OrderByDescending(i => i.Number).Skip(index * size).Take(size + 1).ToListAsync(context.RequestAborted);
    context.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { items = rows.Take(size), page = index, pageSize = size, hasMore = rows.Count > size });
});
issues.MapGet("/{id:guid}", async (Guid projectId, Guid id, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    var issue = await db.Issues.AsNoTracking().FirstOrDefaultAsync(i => i.ProjectId == projectId && i.Id == id);
    return issue is null ? Results.NotFound() : Results.Ok(issue);
});
issues.MapPost("", async (Guid projectId, CreateIssueRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var title = request.Title?.Trim() ?? "";
    var description = request.Description ?? "";
    if (title.Length is < 1 or > 200 || description.Length > 10000 || !Enum.TryParse<IssueType>(request.Type, true, out var type) || !Enum.IsDefined(type) || !Enum.TryParse<IssuePriority>(request.Priority, true, out var priority) || !Enum.IsDefined(priority)) return Results.BadRequest();
    if (type == IssueType.Subtask && request.ParentId is null) return Results.BadRequest();
    if (request.ParentId is Guid parentId && !await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == parentId && i.Type != IssueType.Subtask)) return Results.BadRequest();
    if (request.AssigneeId is not null && !await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == request.AssigneeId)) return Results.BadRequest();
    await using var tx = await db.Database.BeginTransactionAsync();
    var number = (await db.Issues.Where(i => i.ProjectId == projectId).MaxAsync(i => (int?)i.Number) ?? 0) + 1;
    var issue = new WorkIssue { ProjectId = projectId, Number = number, Title = title, Description = description, Type = type, Priority = priority, ParentId = request.ParentId, ReporterId = users.GetUserId(context.User)!, AssigneeId = request.AssigneeId };
    db.Issues.Add(issue);
    db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = issue.Id, ActorId = issue.ReporterId, Kind = "Created" });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Created($"/api/projects/{projectId}/issues/{issue.Id}", issue);
});
issues.MapPut("/{id:guid}", async (Guid projectId, Guid id, UpdateIssueRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var issue = await db.Issues.FirstOrDefaultAsync(i => i.ProjectId == projectId && i.Id == id);
    if (issue is null) return Results.NotFound();
    var title = request.Title?.Trim() ?? "";
    var description = request.Description ?? "";
    if (title.Length is < 1 or > 200 || description.Length > 10000 || !Enum.TryParse<IssuePriority>(request.Priority, true, out var priority) || !Enum.IsDefined(priority)) return Results.BadRequest();
    if (request.AssigneeId is not null && !await db.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == request.AssigneeId)) return Results.BadRequest();
    void RecordChange(string kind, string? before, string? after) {
        if (before != after)
            db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = id, ActorId = users.GetUserId(context.User)!, Kind = kind, PreviousValue = before, CurrentValue = after });
    }
    RecordChange("TitleChanged", issue.Title, title);
    if (issue.Description != description)
        db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = id, ActorId = users.GetUserId(context.User)!, Kind = "DescriptionChanged" });
    RecordChange("PriorityChanged", issue.Priority.ToString(), priority.ToString());
    RecordChange("AssigneeChanged", issue.AssigneeId, request.AssigneeId);
    issue.Title = title;
    issue.Description = description;
    issue.Priority = priority;
    issue.AssigneeId = request.AssigneeId;
    issue.UpdatedAt = DateTimeOffset.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(issue);
});
issues.MapPatch("/{id:guid}/status", async (Guid projectId, Guid id, ChangeIssueStatusRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    if (!Enum.TryParse<IssueStatus>(request.Status, true, out var status) || !Enum.IsDefined(status)) return Results.BadRequest();
    var issue = await db.Issues.FirstOrDefaultAsync(i => i.ProjectId == projectId && i.Id == id);
    if (issue is null) return Results.NotFound();
    if (issue.Status != status)
        db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = id, ActorId = users.GetUserId(context.User)!, Kind = "StatusChanged", PreviousValue = issue.Status.ToString(), CurrentValue = status.ToString() });
    issue.Status = status;
    issue.UpdatedAt = DateTimeOffset.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(issue);
});
var sprints = app.MapGroup("/api/projects/{projectId:guid}/sprints").RequireAuthorization();
sprints.MapGet("", async (Guid projectId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    return Results.Ok(await db.Sprints.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.Name).ToListAsync());
});
sprints.MapPost("", async (Guid projectId, CreateSprintRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var name = request.Name?.Trim() ?? "";
    var goal = request.Goal?.Trim() ?? "";
    if (name.Length is < 1 or > 120 || goal.Length > 2000 || (request.StartsAt.HasValue && request.EndsAt.HasValue && request.EndsAt.Value <= request.StartsAt.Value)) return Results.BadRequest();
    var sprint = new Sprint { ProjectId = projectId, Name = name, Goal = goal, StartsAt = request.StartsAt, EndsAt = request.EndsAt };
    db.Sprints.Add(sprint);
    await db.SaveChangesAsync();
    return Results.Created($"/api/projects/{projectId}/sprints/{sprint.Id}", sprint);
});
sprints.MapGet("/{id:guid}", async (Guid projectId, Guid id, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    var sprint = await db.Sprints.AsNoTracking().FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id);
    return sprint is null ? Results.NotFound() : Results.Ok(sprint);
});
sprints.MapPatch("/{id:guid}/state", async (Guid projectId, Guid id, SprintStateRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await using var tx = await db.Database.BeginTransactionAsync();
    var sprint = await db.Sprints.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id);
    if (sprint is null) return Results.NotFound();
    if (request.State == "Active" && sprint.State == SprintState.Planned) {
        if (await db.Sprints.AnyAsync(s => s.ProjectId == projectId && s.State == SprintState.Active)) return Results.Conflict();
        sprint.State = SprintState.Active;
        sprint.StartsAt ??= DateTimeOffset.UtcNow;
    } else if (request.State == "Closed" && sprint.State == SprintState.Active) {
        sprint.State = SprintState.Closed;
        sprint.EndsAt = DateTimeOffset.UtcNow;
    } else return Results.BadRequest();
    await db.SaveChangesAsync();
    await tx.CommitAsync();
    return Results.Ok(sprint);
});
sprints.MapGet("/{id:guid}/issues", async (Guid projectId, Guid id, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await db.Sprints.AnyAsync(s => s.ProjectId == projectId && s.Id == id)) return Results.NotFound();
    return Results.Ok(await db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId && db.SprintIssues.Any(si => si.ProjectId == projectId && si.SprintId == id && si.IssueId == i.Id)).OrderBy(i => i.Number).ToListAsync());
});
sprints.MapPut("/{id:guid}/issues/{issueId:guid}", async (Guid projectId, Guid id, Guid issueId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await using var tx = await db.Database.BeginTransactionAsync();
    var sprint = await db.Sprints.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id);
    if (sprint is null || !await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == issueId)) return Results.NotFound();
    if (sprint.State == SprintState.Closed) return Results.Conflict();
    if (!await db.SprintIssues.AnyAsync(si => si.SprintId == id && si.IssueId == issueId)) {
        if (await db.SprintIssues.AnyAsync(si => si.ProjectId == projectId && si.IssueId == issueId && db.Sprints.Any(s => s.Id == si.SprintId && s.State != SprintState.Closed))) return Results.Conflict();
        db.SprintIssues.Add(new SprintIssue { ProjectId = projectId, SprintId = id, IssueId = issueId });
        await db.SaveChangesAsync();
    }
    await tx.CommitAsync();
    return Results.NoContent();
});
app.MapGet("/api/projects/{projectId:guid}/backlog", async (Guid projectId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    return Results.Ok(await db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId && i.Status != IssueStatus.Done &&
        !db.SprintIssues.Any(si => si.ProjectId == projectId && si.IssueId == i.Id &&
            db.Sprints.Any(s => s.Id == si.SprintId && s.State != SprintState.Closed)))
        .OrderBy(i => i.Number).ToListAsync());
}).RequireAuthorization();
sprints.MapDelete("/{id:guid}/issues/{issueId:guid}", async (Guid projectId, Guid id, Guid issueId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    await using var tx = await db.Database.BeginTransactionAsync();
    var sprint = await db.Sprints.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id);
    if (sprint is null || !await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == issueId)) return Results.NotFound();
    if (sprint.State == SprintState.Closed) return Results.Conflict();
    await db.SprintIssues.Where(si => si.ProjectId == projectId && si.SprintId == id && si.IssueId == issueId).ExecuteDeleteAsync();
    await tx.CommitAsync();
    return Results.NoContent();
});
app.MapGet("/api/projects/{projectId:guid}/summary", async (Guid projectId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    var counts = await db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId).GroupBy(i => i.Status).Select(g => new { status = g.Key, count = g.Count() }).ToListAsync();
    var active = await db.Sprints.AsNoTracking().FirstOrDefaultAsync(s => s.ProjectId == projectId && s.State == SprintState.Active);
    var sprintCounts = active is null ? counts.Take(0).ToList() : await db.Issues.AsNoTracking().Where(i => i.ProjectId == projectId && db.SprintIssues.Any(si => si.ProjectId == projectId && si.SprintId == active.Id && si.IssueId == i.Id)).GroupBy(i => i.Status).Select(g => new { status = g.Key, count = g.Count() }).ToListAsync();
    return Results.Ok(new { total = counts.Sum(c => c.count), done = counts.Where(c => c.status == IssueStatus.Done).Sum(c => c.count), counts, activeSprint = active, sprintCounts });
}).RequireAuthorization();
issues.MapGet("/{id:guid}/comments", async (Guid projectId, Guid id, int? page, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == id)) return Results.NotFound();
    var offset = Math.Clamp(page ?? 0, 0, 10000) * 50;
    // SQLite stores DateTimeOffset as text; all application-generated comment timestamps are UTC.
    // Explicit SQL ordering avoids EF Core SQLite's unsupported DateTimeOffset OrderBy translation.
    var comments = await db.Set<IssueComment>().FromSqlInterpolated($"""
        SELECT * FROM "IssueComments"
        WHERE "ProjectId" = {projectId} AND "IssueId" = {id}
        ORDER BY "CreatedAt" DESC, "Id" DESC LIMIT 50 OFFSET {offset}
        """).AsNoTracking().ToListAsync();
    // Resolve only authors of the authorized page, without exposing Identity records.
    var authorIds = comments.Select(c => c.AuthorId).Distinct().ToArray();
    var authors = await users.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id))
        .Select(u => new { u.Id, u.UserName }).ToDictionaryAsync(u => u.Id, u => u.UserName);
    return Results.Ok(comments.Select(c => new {
        c.Id, c.ProjectId, c.IssueId, c.AuthorId, c.Body, c.CreatedAt,
        AuthorName = authors.GetValueOrDefault(c.AuthorId) ?? "Former user"
    }));
});
issues.MapPost("/{id:guid}/comments", async (Guid projectId, Guid id, CommentRequest request, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    if (!await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == id)) return Results.NotFound();
    var body = request.Body?.Trim() ?? "";
    if (body.Length is < 1 or > 4000) return Results.BadRequest();
    var comment = new IssueComment { ProjectId = projectId, IssueId = id, AuthorId = users.GetUserId(context.User)!, Body = body };
    db.Set<IssueComment>().Add(comment);
    await db.SaveChangesAsync();
    return Results.Ok(comment);
});
issues.MapGet("/{id:guid}/activity", async (Guid projectId, Guid id, int? page, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == id)) return Results.NotFound();
    var index = page ?? 0;
    if (index < 0 || index > 10000) return Results.BadRequest();
    var entries = await db.Set<IssueActivity>().AsNoTracking().Where(a => a.ProjectId == projectId && a.IssueId == id).OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Skip(index * 50).Take(50).ToListAsync();
    var actorIds = entries.Select(a => a.ActorId).Distinct().ToArray();
    var actors = await users.Users.AsNoTracking().Where(u => actorIds.Contains(u.Id)).Select(u => new { u.Id, u.UserName }).ToDictionaryAsync(u => u.Id, u => u.UserName);
    return Results.Ok(entries.Select(a => new { a.Id, a.ProjectId, a.IssueId, a.ActorId, a.Kind, a.PreviousValue, a.CurrentValue, a.CreatedAt, ActorName = actors.GetValueOrDefault(a.ActorId) ?? "Former user" }));
});
issues.MapPost("/{id:guid}/attachments", async (Guid projectId, Guid id, string name, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    if (!await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == id)) return Results.NotFound();
    if (name.Length is < 1 or > 120 || name is "." or ".." || name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ' ')) || string.IsNullOrWhiteSpace(name)) return Results.BadRequest();
    const int maxBytes = 5 * 1024 * 1024;
    if (context.Request.ContentLength > maxBytes) return Results.StatusCode(413);
    using var buffer = new MemoryStream();
    var chunk = new byte[8192];
    int read;
    while ((read = await context.Request.Body.ReadAsync(chunk.AsMemory(), context.RequestAborted)) != 0) {
        if (buffer.Length + read > maxBytes) return Results.StatusCode(413);
        await buffer.WriteAsync(chunk.AsMemory(0, read), context.RequestAborted);
    }
    if (buffer.Length == 0) return Results.BadRequest();
    var attachmentId = Guid.NewGuid();
    var content = buffer.ToArray();
    var uploader = users.GetUserId(context.User)!;
    var created = DateTime.UtcNow.ToString("O");
    try {
        await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "IssueAttachments" ("Id", "ProjectId", "IssueId", "Name", "Content", "Size", "UploaderId", "CreatedAt")
            VALUES ({attachmentId}, {projectId}, {id}, {name}, {content}, {content.Length}, {uploader}, {created})
            """, context.RequestAborted);
        db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = id, ActorId = uploader, Kind = "AttachmentAdded" });
        await db.SaveChangesAsync(context.RequestAborted);
        await transaction.CommitAsync(context.RequestAborted);
    } catch (Microsoft.Data.Sqlite.SqliteException ex) when (ex.SqliteExtendedErrorCode == 1811) {
        return Results.Conflict(new { error = "Attachment quota exceeded." });
    }
    return Results.Created($"/api/projects/{projectId}/issues/{id}/attachments/{attachmentId}", new { Id = attachmentId, Name = name, Size = content.Length });
});
issues.MapGet("/{id:guid}/attachments/{attachmentId:guid}", async (Guid projectId, Guid id, Guid attachmentId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    var rows = await db.Database.SqlQuery<AttachmentDownload>($"""
        SELECT "Name", "Content" FROM "IssueAttachments"
        WHERE "ProjectId" = {projectId} AND "IssueId" = {id} AND "Id" = {attachmentId}
        """).ToListAsync(context.RequestAborted);
    var file = rows.SingleOrDefault();
    if (file is null) return Results.NotFound();
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    return Results.File(file.Content, "application/octet-stream", file.Name);
});
issues.MapDelete("/{id:guid}/attachments/{attachmentId:guid}", async (Guid projectId, Guid id, Guid attachmentId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users, IAntiforgery antiforgery) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await antiforgery.IsRequestValidAsync(context)) return Results.BadRequest();
    var userId = users.GetUserId(context.User);
    var admin = context.User.IsInRole("Administrator");
    await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
    var deleted = await db.Database.ExecuteSqlInterpolatedAsync($"""
        DELETE FROM "IssueAttachments"
        WHERE "ProjectId" = {projectId} AND "IssueId" = {id} AND "Id" = {attachmentId}
          AND ({admin} OR ("UploaderId" = {userId} AND EXISTS (
              SELECT 1 FROM "ProjectMembers" WHERE "ProjectId" = {projectId} AND "UserId" = {userId}
          )))
        """, context.RequestAborted);
    if (deleted != 1) return Results.NotFound();
    db.Set<IssueActivity>().Add(new IssueActivity { ProjectId = projectId, IssueId = id, ActorId = userId!, Kind = "AttachmentDeleted" });
    await db.SaveChangesAsync(context.RequestAborted);
    await transaction.CommitAsync(context.RequestAborted);
    return Results.NoContent();
});
issues.MapGet("/{id:guid}/attachments", async (Guid projectId, Guid id, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users) => {
    if (!await CanAccessProject(projectId, db, context, users)) return Results.NotFound();
    if (!await db.Issues.AnyAsync(i => i.ProjectId == projectId && i.Id == id)) return Results.NotFound();
    return Results.Ok(await db.Database.SqlQuery<AttachmentMetadata>($"""
        SELECT "Id", "Name", "Size", "UploaderId", "CreatedAt" FROM "IssueAttachments"
        WHERE "ProjectId" = {projectId} AND "IssueId" = {id}
        ORDER BY "CreatedAt" DESC, "Id" DESC LIMIT 50
        """).ToListAsync(context.RequestAborted));
});
app.Run();
static async Task<bool> CanAccessProject(Guid projectId, WorkspaceDb db, HttpContext context, UserManager<IdentityUser> users)
{
    var userId = users.GetUserId(context.User);
    var admin = context.User.IsInRole("Administrator");
    return await db.Projects.AnyAsync(p => p.Id == projectId && (admin || db.ProjectMembers.Any(m => m.ProjectId == p.Id && m.UserId == userId)));
}
public sealed record LoginRequest(string Email, string Password);
public partial class Program { }

public sealed record ProjectRequest(string Key, string Name);
public sealed record RenameProjectRequest(string Name);

public sealed record CreateMemberRequest(string Email, string Password);

public sealed record CreateIssueRequest(string Title, string? Description, string Type, string Priority, Guid? ParentId, string? AssigneeId);

public sealed record UpdateIssueRequest(string Title, string? Description, string Priority, string? AssigneeId);
public sealed record ChangeIssueStatusRequest(string Status);

public sealed record CreateSprintRequest(string Name, string? Goal, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);

public sealed record SprintStateRequest(string State);

public sealed record CommentRequest(string Body);

public sealed record AttachmentDownload(string Name, byte[] Content);
public sealed record AttachmentMetadata(Guid Id, string Name, int Size, string UploaderId, string CreatedAt);
