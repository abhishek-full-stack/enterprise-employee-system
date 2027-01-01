using EmployeeManagement.API.Data;
using EmployeeManagement.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using EmployeeManagement.API.Repositories;
using Xunit;

namespace EmployeeManagement.API.Tests;

public class SqlErrorTests
{
    private const string Duplicate = "Cannot insert duplicate key row in object 'dbo.Employees' " +
        "with unique index 'IX_Employees_Email'. The duplicate key value is (sample@example.test).";

    [Fact]
    public void OnlyTheEmployeeEmailIndexIsRecognized()
    {
        Assert.True(EmployeeRepository.IsDuplicateEmail(2601, Duplicate));
        Assert.False(EmployeeRepository.IsDuplicateEmail(2627, Duplicate));
        Assert.False(EmployeeRepository.IsDuplicateEmail(2601, Duplicate.Replace("dbo.Employees", "dbo.Other")));
        Assert.False(EmployeeRepository.IsDuplicateEmail(2601, Duplicate.Replace("IX_Employees_Email", "IX_Other")));
        Assert.False(EmployeeRepository.IsDuplicateEmail(2601, "Unexpected error " + Duplicate));
    }

    [Fact]
    public void MigrationCreatesTheExpectedUniqueEmailIndex()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
        using var db = new ApplicationDbContext(options);
        var script = db.GetService<IMigrator>().GenerateScript();
        Assert.Contains("CREATE UNIQUE INDEX [IX_Employees_Email] ON [Employees] ([Email])", script);
    }

    [Fact]
    public async Task UnrelatedWriteFailurePropagatesUnchanged()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
        await using var db = new FailingContext(options);
        var repository = new EmployeeRepository(db);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(new Employee()));

        Assert.Same(db.Failure, error);
    }

    private sealed class FailingContext(DbContextOptions<ApplicationDbContext> options)
        : ApplicationDbContext(options)
    {
        public DbUpdateException Failure { get; } = new("Synthetic write failure");

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<int>(Failure);
    }
}
