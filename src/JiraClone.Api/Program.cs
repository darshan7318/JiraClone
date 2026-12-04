var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", service = "JiraClone" }));
app.Run();
public partial class Program { }
