using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using LeaveFlow.Api.Data;
using LeaveFlow.Api.Endpoints;
using LeaveFlow.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace LeaveFlow.Tests;

/// <summary>Runs the real API in memory against a private SQLite database and a fixed clock.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        _conn.Open();
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<DbContextOptions<LeaveDbContext>>();
            s.RemoveAll<IDbContextOptionsConfiguration<LeaveDbContext>>();
            s.AddDbContext<LeaveDbContext>(o => o.UseSqlite(_conn));
            s.RemoveAll<TimeProvider>();
            s.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _conn.Dispose();
    }
}

public class ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly ApiFactory _factory = new();

    private HttpClient As(int employeeId)
    {
        var c = _factory.CreateClient();
        c.DefaultRequestHeaders.Add(LeaveEndpoints.ActorHeader, employeeId.ToString());
        return c;
    }

    private static async Task<LeaveRequestDto> Created(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<LeaveRequestDto>(Json))!;
    }

    private static Task<HttpResponseMessage> Request(HttpClient c, string start, string end, LeaveType type = LeaveType.Annual) =>
        c.PostAsJsonAsync("/api/leave-requests", new CreateLeaveRequest(type, DateOnly.Parse(start), DateOnly.Parse(end), "Trip"), Json);

    [Fact]
    public async Task Lists_seeded_employees()
    {
        var people = await _factory.CreateClient().GetFromJsonAsync<List<EmployeeDto>>("/api/employees", Json);
        Assert.Equal(4, people!.Count);
        Assert.All(people.Skip(1), p => Assert.Equal(1, p.ManagerId));
    }

    [Fact]
    public async Task Missing_actor_header_is_401()
    {
        var res = await Request(_factory.CreateClient(), "2027-03-07", "2027-03-08");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Full_flow_create_approve_and_balance()
    {
        var created = await Created(await Request(As(2), "2027-03-07", "2027-03-11"));
        Assert.Equal(5, created.WorkingDays);

        var approve = await As(1).PostAsJsonAsync($"/api/leave-requests/{created.Id}/approve", new DecisionRequest("OK"), Json);
        approve.EnsureSuccessStatusCode();
        var decided = await approve.Content.ReadFromJsonAsync<LeaveRequestDto>(Json);
        Assert.Equal(LeaveStatus.Approved, decided!.Status);

        var balance = await As(2).GetFromJsonAsync<List<LeaveBalance>>("/api/employees/2/balance?year=2027", Json);
        var annual = balance!.Single(b => b.Type == LeaveType.Annual);
        Assert.Equal((5, 9), (annual.Used, annual.Remaining));
    }

    [Fact]
    public async Task Peer_approval_is_403_with_problem_details()
    {
        var created = await Created(await Request(As(2), "2027-03-07", "2027-03-08"));
        var res = await As(3).PostAsJsonAsync($"/api/leave-requests/{created.Id}/approve", new DecisionRequest(null), Json);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType!.MediaType);
        Assert.Contains(ErrorCodes.NotAllowed, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Overlapping_request_is_409()
    {
        await Created(await Request(As(2), "2027-03-07", "2027-03-09"));
        var res = await Request(As(2), "2027-03-09", "2027-03-10", LeaveType.Sick);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Over_balance_is_400()
    {
        // Rakib (id 4) has 10 annual days; 3 Sun-Thu weeks is 15 working days
        var res = await Request(As(4), "2027-03-07", "2027-03-25");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains(ErrorCodes.InsufficientBalance, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cancel_uses_the_server_clock()
    {
        var created = await Created(await Request(As(2), "2027-03-07", "2027-03-08"));
        (await As(1).PostAsync($"/api/leave-requests/{created.Id}/approve", JsonContent.Create(new DecisionRequest(null), options: Json))).EnsureSuccessStatusCode();

        _factory.Clock.SetUtcNow(new DateTimeOffset(2027, 3, 8, 9, 0, 0, TimeSpan.Zero));
        var late = await As(2).PostAsync($"/api/leave-requests/{created.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
    }

    [Fact]
    public async Task Filters_by_status()
    {
        var a = await Created(await Request(As(2), "2027-03-07", "2027-03-07"));
        await Created(await Request(As(3), "2027-03-07", "2027-03-07"));
        await As(1).PostAsJsonAsync($"/api/leave-requests/{a.Id}/reject", new DecisionRequest("Audit week"), Json);

        var pending = await _factory.CreateClient().GetFromJsonAsync<List<LeaveRequestDto>>("/api/leave-requests?status=Pending", Json);
        Assert.Single(pending!);
        Assert.Equal(3, pending![0].EmployeeId);
    }

    public void Dispose() => _factory.Dispose();
}
