using EmployeeManagement.API.DTOs;
using EmployeeManagement.API.Models;
using EmployeeManagement.API.Repositories;
using EmployeeManagement.API.Services;
using NSubstitute;
using Xunit;

namespace EmployeeManagement.API.Tests;

public class EmployeeServiceTests
{
    private readonly IEmployeeRepository repository = Substitute.For<IEmployeeRepository>();

    [Fact]
    public async Task NegativeSalaryIsRejectedBeforeAccessingStorage()
    {
        var request = new CreateEmployeeDto { Salary = -0.01m, DateOfJoining = new(2020, 1, 1) };
        var service = new EmployeeService(repository);

        var error = await Assert.ThrowsAsync<EmployeeValidationException>(() => service.CreateAsync(request));

        Assert.Equal(nameof(request.Salary), error.Field);
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task FutureJoiningDateIsRejectedBeforeLookingUpTheEmployee()
    {
        var request = new UpdateEmployeeDto { Id = 1, DateOfJoining = DateTime.UtcNow.AddDays(1) };
        var service = new EmployeeService(repository);

        var error = await Assert.ThrowsAsync<EmployeeValidationException>(() => service.UpdateAsync(request));

        Assert.Equal(nameof(request.DateOfJoining), error.Field);
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task UpdateCannotTakeAnotherEmployeesEmail()
    {
        var employee = new Employee { Id = 1, Email = "original@example.test" };
        var other = new Employee { Id = 2, Email = "taken@example.test" };
        repository.GetByIdAsync(1).Returns(employee);
        repository.GetByEmailAsync(other.Email).Returns(other);
        var request = new UpdateEmployeeDto { Id = 1, Email = other.Email, DateOfJoining = new(2020, 1, 1) };
        var service = new EmployeeService(repository);

        var error = await Assert.ThrowsAsync<EmployeeValidationException>(() => service.UpdateAsync(request));

        Assert.Equal(nameof(request.Email), error.Field);
        Assert.Equal("original@example.test", employee.Email);
        await repository.DidNotReceive().UpdateAsync(Arg.Any<Employee>());
    }

    [Fact]
    public async Task UpdateWithSameEmailPersistsChanges()
    {
        var employee = new Employee { Id = 1, Email = "sample@example.test", IsActive = true };
        repository.GetByIdAsync(1).Returns(employee);
        var request = new UpdateEmployeeDto
        {
            Id = 1, FirstName = "Test", LastName = "Person", Email = employee.Email,
            Department = "Support", DateOfJoining = new(2020, 1, 1), IsActive = false
        };

        Assert.True(await new EmployeeService(repository).UpdateAsync(request));

        await repository.Received(1).UpdateAsync(employee);
        Assert.Equal("Support", employee.Department);
        Assert.False(employee.IsActive);
        Assert.NotNull(employee.ModifiedDate);
    }
}
