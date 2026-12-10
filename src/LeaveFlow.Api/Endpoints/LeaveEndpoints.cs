using LeaveFlow.Api.Data;
using LeaveFlow.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveFlow.Api.Endpoints;

public static class LeaveEndpoints
{
    /// <summary>
    /// Demo stand-in for authentication: the caller says who they are in the X-Employee-Id header.
    /// A real deployment would take this from a verified identity token instead.
    /// </summary>
    public const string ActorHeader = "X-Employee-Id";

    public static void MapLeaveEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/employees", async (LeaveDbContext db) =>
            await db.Employees.OrderBy(e => e.Id).Select(e => new EmployeeDto(e.Id, e.Name, e.ManagerId)).ToListAsync());

        api.MapGet("/employees/{id:int}/balance", async (int id, int? year, LeaveDbContext db, TimeProvider clock) =>
        {
            var employee = await db.Employees.FindAsync(id);
            if (employee is null) return Results.NotFound();
            var y = year ?? clock.GetLocalNow().Year;
            var requests = await db.LeaveRequests.Where(r => r.EmployeeId == id).ToListAsync();
            return Results.Ok(Enum.GetValues<LeaveType>().Select(t => LeavePolicy.BalanceFor(employee, t, y, requests)));
        });

        api.MapGet("/leave-requests", async (int? employeeId, LeaveStatus? status, LeaveDbContext db) =>
        {
            var q = db.LeaveRequests.AsQueryable();
            if (employeeId is not null) q = q.Where(r => r.EmployeeId == employeeId);
            if (status is not null) q = q.Where(r => r.Status == status);
            var rows = await q.OrderByDescending(r => r.Id).ToListAsync();
            var names = await db.Employees.ToDictionaryAsync(e => e.Id, e => e.Name);
            return rows.Select(r => ToDto(r, names));
        });

        api.MapPost("/leave-requests", async (CreateLeaveRequest body, HttpContext http, LeaveDbContext db, LeavePolicy policy) =>
        {
            var actor = await ActorAsync(http, db);
            if (actor is null) return MissingActor();
            var existing = await db.LeaveRequests.Where(r => r.EmployeeId == actor.Id).ToListAsync();
            var request = policy.Create(actor, body.Type, body.Start, body.End, body.Reason, existing);
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            return Results.Created($"/api/leave-requests/{request.Id}", ToDto(request, new() { [actor.Id] = actor.Name }));
        });

        api.MapPost("/leave-requests/{id:int}/approve", (int id, DecisionRequest? body, HttpContext http, LeaveDbContext db, TimeProvider clock) =>
            Decide(id, http, db, (r, actor, owner) => r.Approve(actor, owner, clock.GetUtcNow(), body?.Note)));

        api.MapPost("/leave-requests/{id:int}/reject", (int id, DecisionRequest body, HttpContext http, LeaveDbContext db, TimeProvider clock) =>
            Decide(id, http, db, (r, actor, owner) => r.Reject(actor, owner, clock.GetUtcNow(), body.Note ?? "")));

        api.MapPost("/leave-requests/{id:int}/cancel", (int id, HttpContext http, LeaveDbContext db, TimeProvider clock) =>
            Decide(id, http, db, (r, actor, _) => r.Cancel(actor, DateOnly.FromDateTime(clock.GetLocalNow().DateTime), clock.GetUtcNow())));
    }

    private static async Task<IResult> Decide(int id, HttpContext http, LeaveDbContext db, Action<LeaveRequest, Employee, Employee> action)
    {
        var actor = await ActorAsync(http, db);
        if (actor is null) return MissingActor();
        var request = await db.LeaveRequests.FindAsync(id);
        if (request is null) return Results.NotFound();
        var owner = await db.Employees.FindAsync(request.EmployeeId);
        action(request, actor, owner!);
        await db.SaveChangesAsync();
        var names = await db.Employees.ToDictionaryAsync(e => e.Id, e => e.Name);
        return Results.Ok(ToDto(request, names));
    }

    private static async Task<Employee?> ActorAsync(HttpContext http, LeaveDbContext db) =>
        int.TryParse(http.Request.Headers[ActorHeader], out var id) ? await db.Employees.FindAsync(id) : null;

    private static IResult MissingActor() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unknown employee",
            detail: $"Send a valid employee id in the {ActorHeader} header.");

    private static LeaveRequestDto ToDto(LeaveRequest r, Dictionary<int, string> names) =>
        new(r.Id, r.EmployeeId, names.GetValueOrDefault(r.EmployeeId, "?"), r.Type, r.Start, r.End, r.WorkingDays,
            r.Reason, r.Status, r.DecidedBy, r.DecidedAt, r.DecisionNote);
}
