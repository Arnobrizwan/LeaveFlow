using System.Text.Json.Serialization;
using LeaveFlow.Api.Data;
using LeaveFlow.Api.Endpoints;
using LeaveFlow.Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<LeaveDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Leave") ?? "Data Source=leaveflow.db"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(WorkingCalendar.Bangladesh());
builder.Services.AddSingleton<LeavePolicy>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LeaveDbContext>();
    db.Database.EnsureCreated();
    SeedData.Apply(db);
}

app.UseExceptionHandler();
app.UseCors();
app.MapLeaveEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

public partial class Program;
