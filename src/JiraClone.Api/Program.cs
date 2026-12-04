using JiraClone.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<WorkspaceDb>(options => options.UseSqlite(builder.Configuration.GetConnectionString("Workspace") ?? "Data Source=workspace.db"));
builder.Services.AddIdentityCore<IdentityUser>(options => {
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.User.RequireUniqueEmail = true;
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<WorkspaceDb>();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", service = "JiraClone" }));
app.Run();
public partial class Program { }
