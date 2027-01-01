using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EmployeeManagement.API.Controllers;
using EmployeeManagement.API.Data;
using EmployeeManagement.API.Models;
using EmployeeManagement.API.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace EmployeeManagement.API.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("EMPLOYEE_SQL_TEST_PORT") is null)
            Skip = "Use run-sql-tests.sh to start an isolated SQL Server.";
    }
}

[Trait("Category", "SqlServer")]
public class SqlServerTests
{
    private const string Email = "sample@example.test";

    private static DbContextOptions<ApplicationDbContext> Options(string database)
    {
        var port = ushort.Parse(Environment.GetEnvironmentVariable("EMPLOYEE_SQL_TEST_PORT")!);
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = $"127.0.0.1,{port}",
            InitialCatalog = database,
            UserID = "sa",
            Password = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD"),
            TrustServerCertificate = true,
            Pooling = false
        };
        return new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection.ConnectionString).Options;
    }

    private static Employee Sample(string email = Email) => new()
    {
        FirstName = "Test", LastName = "Person", Email = email,
        DateOfJoining = new(2020, 1, 1), Department = "Support", Salary = 123.45m
    };

    [SqlServerFact]
    public async Task MigrationsAndCrudPersistAcrossContexts()
    {
        var options = Options("EmployeeCrud");
        int id;
        await using (var db = new ApplicationDbContext(options))
        {
            await db.Database.MigrateAsync();
            Assert.Contains("20260623171151_InitialCreate", await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            id = (await new EmployeeRepository(db).AddAsync(Sample())).Id;
            Assert.True(id > 0);
        }

        await using (var db = new ApplicationDbContext(options))
        {
            var repository = new EmployeeRepository(db);
            var employee = await repository.GetByIdAsync(id);
            Assert.NotNull(employee);
            Assert.Equal(123.45m, employee.Salary);
            employee.Department = "Finance";
            await repository.UpdateAsync(employee);
        }

        await using (var db = new ApplicationDbContext(options))
        {
            var repository = new EmployeeRepository(db);
            var employee = await repository.GetByEmailAsync(Email);
            Assert.NotNull(employee);
            Assert.Equal("Finance", employee.Department);
            await repository.DeleteAsync(employee);
        }

        await using var check = new ApplicationDbContext(options);
        Assert.Empty(await check.Employees.ToListAsync());
    }

    [SqlServerFact]
    public async Task CaseInsensitiveIndexRejectsDuplicateEvenWithoutService()
    {
        var options = Options("EmployeeIndex");
        await using var db = new ApplicationDbContext(options);
        await db.Database.MigrateAsync();
        var collation = await db.Database.SqlQueryRaw<string>(
            "SELECT CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128)) AS [Value]").SingleAsync();
        Assert.Equal("SQL_Latin1_General_CP1_CI_AS", collation);
        db.Add(Sample());
        await db.SaveChangesAsync();
        var upper = Email.ToUpperInvariant();
        Assert.NotNull(await new EmployeeRepository(db).GetByEmailAsync(upper));
        db.Add(Sample(upper));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var sql = Assert.IsType<SqlException>(error.InnerException);
        Assert.Equal(2601, sql.Number);
        Assert.Contains("IX_Employees_Email", sql.Message);
        await using var check = new ApplicationDbContext(options);
        Assert.Equal(1, await check.Employees.CountAsync());
    }

    [SqlServerFact]
    public async Task ConcurrentCreatesReturnOneCreatedAndOneSafeEmailError()
    {
        var options = Options("EmployeeRace");
        await using (var db = new ApplicationDbContext(options))
            await db.Database.MigrateAsync();

        var gate = new SaveGate();
        await using var factory = new WebApplicationFactory<EmployeesController>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.AddSingleton(new DbContextOptionsBuilder<ApplicationDbContext>(options)
                    .AddInterceptors(gate).Options);
            }));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var first = client.PostAsJsonAsync("/api/employees", Sample());
        var second = client.PostAsJsonAsync("/api/employees", Sample());
        await Task.WhenAll(first, second);
        using var left = await first;
        using var right = await second;
        Assert.Equal(2, gate.Arrivals);
        var responses = new[] { left, right };
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var rejected = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.BadRequest);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        var problem = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal("An employee with the provided email already exists.",
            problem.GetProperty("errors").GetProperty("Email")[0].GetString());
        Assert.DoesNotContain(Email, problem.GetRawText());
        Assert.DoesNotContain("IX_Employees_Email", problem.GetRawText());
        await using var check = new ApplicationDbContext(options);
        Assert.Equal(Email, (await check.Employees.SingleAsync()).Email);
    }

    private sealed class SaveGate : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivals;
        public int Arrivals => arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref arrivals) == 2)
                ready.TrySetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            return result;
        }
    }
}
