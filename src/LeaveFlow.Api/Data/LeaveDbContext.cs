using LeaveFlow.Domain;
using Microsoft.EntityFrameworkCore;

namespace LeaveFlow.Api.Data;

public sealed class LeaveDbContext(DbContextOptions<LeaveDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Employee>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120);
        });

        b.Entity<LeaveRequest>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.Property(x => x.DecisionNote).HasMaxLength(500);
            e.HasIndex(x => new { x.EmployeeId, x.Status });
            e.Ignore(x => x.HoldsDays);
        });
    }
}

public static class SeedData
{
    public static void Apply(LeaveDbContext db)
    {
        if (db.Employees.Any()) return;
        db.Employees.AddRange(
            new Employee { Id = 1, Name = "Nusrat Jahan (Manager)" },
            new Employee { Id = 2, Name = "Tanvir Hasan", ManagerId = 1 },
            new Employee { Id = 3, Name = "Farzana Akter", ManagerId = 1 },
            new Employee { Id = 4, Name = "Rakib Chowdhury", ManagerId = 1, AnnualDays = 10 });
        db.SaveChanges();
    }
}
