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
app.MapGet("/api/auth/me", (HttpContext context) => Results.Ok(new { name = context.User.Identity?.Name, administrator = context.User.IsInRole("Administrator") })).RequireAuthorization();
app.Run();
public sealed record LoginRequest(string Email, string Password);
public partial class Program { }
