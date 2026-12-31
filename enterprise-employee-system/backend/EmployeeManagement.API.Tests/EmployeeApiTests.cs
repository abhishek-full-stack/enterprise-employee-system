using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EmployeeManagement.API.Controllers;
using EmployeeManagement.API.DTOs;
using EmployeeManagement.API.Models;
using EmployeeManagement.API.Repositories;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Xunit;

namespace EmployeeManagement.API.Tests;

public class EmployeeApiTests : IDisposable
{
    private const string Route = "/api/employees";
    private readonly IEmployeeRepository repository = Substitute.For<IEmployeeRepository>();
    private readonly WebApplicationFactory<EmployeesController> factory;
    private readonly HttpClient client;

    public EmployeeApiTests()
    {
        factory = new WebApplicationFactory<EmployeesController>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmployeeRepository>();
                services.AddSingleton(repository);
            }));
        client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
    }

    public void Dispose()
    {
        client.Dispose();
        factory.Dispose();
    }

    private static CreateEmployeeDto Sample() => new()
    {
        FirstName = "Sample", LastName = "Person", Email = "sample@example.test",
        Department = "Support", Salary = 0, DateOfJoining = new(2020, 1, 1)
    };

    private static async Task<JsonElement> Problem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("type").GetString()));
        return body;
    }

    private static async Task AssertInvalid(HttpResponseMessage response, string field)
    {
        var body = await Problem(response, HttpStatusCode.BadRequest);
        var errors = body.GetProperty("errors").GetProperty(field);
        Assert.NotEmpty(errors.EnumerateArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task InvalidIdNeverReachesStorage(string id)
    {
        using var response = await client.GetAsync($"{Route}/{id}");
        await AssertInvalid(response, "id");
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task InvalidJsonReturnsValidationErrors()
    {
        using var content = new StringContent("{", Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(Route, content);
        await AssertInvalid(response, "$");
        Assert.Empty(repository.ReceivedCalls());
    }

    [Theory]
    [InlineData("salary")]
    [InlineData("dateOfJoining")]
    public async Task RequiredValuesCannotBeOmitted(string field)
    {
        var body = JsonSerializer.SerializeToNode(Sample(), JsonSerializerOptions.Web)!.AsObject();
        Assert.True(body.Remove(field));
        using var response = await client.PostAsJsonAsync(Route, body);
        await AssertInvalid(response, "$");
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task InvalidFieldsAreReportedTogether()
    {
        var request = Sample();
        request.Email = "invalid";
        request.Salary = -1;
        request.Department = " ";
        using var response = await client.PostAsJsonAsync(Route, request);
        var body = await Problem(response, HttpStatusCode.BadRequest);
        foreach (var field in new[] { "Email", "Salary", "Department" })
            Assert.NotEmpty(body.GetProperty("errors").GetProperty(field).EnumerateArray());
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task MismatchedUpdateIdIsRejected()
    {
        var request = new UpdateEmployeeDto
        {
            Id = 2, FirstName = "Sample", LastName = "Person", Email = "sample@example.test",
            Department = "Support", DateOfJoining = new(2020, 1, 1)
        };
        using var response = await client.PutAsJsonAsync($"{Route}/1", request);
        await AssertInvalid(response, "id");
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task FutureJoiningDateReturnsFieldError()
    {
        var request = Sample();
        request.DateOfJoining = DateTime.UtcNow.AddDays(1);
        using var response = await client.PostAsJsonAsync(Route, request);
        await AssertInvalid(response, "DateOfJoining");
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task DuplicateEmailReturnsFieldErrorWithoutInsert()
    {
        var request = Sample();
        repository.GetByEmailAsync(request.Email).Returns(new Employee { Id = 1, Email = request.Email });
        using var response = await client.PostAsJsonAsync(Route, request);
        await AssertInvalid(response, "Email");
        await repository.DidNotReceive().AddAsync(Arg.Any<Employee>());
    }

    [Fact]
    public async Task MissingEmployeeReturnsNotFound()
    {
        repository.GetByIdAsync(42).Returns((Employee?)null);
        using var response = await client.GetAsync($"{Route}/42");
        await Problem(response, HttpStatusCode.NotFound);
        await repository.Received(1).GetByIdAsync(42);
    }

    [Fact]
    public async Task UnexpectedFailureHidesInternalDetails()
    {
        const string marker = "synthetic repository failure";
        repository.GetAllAsync().Returns(Task.FromException<IEnumerable<Employee>>(new ArgumentException(marker)));
        using var response = await client.GetAsync(Route);
        var problem = await Problem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(marker, problem.GetRawText());
        Assert.DoesNotContain("ArgumentException", problem.GetRawText());
    }

    [Fact]
    public async Task ExplicitZeroSalaryCreatesAnActiveEmployee()
    {
        repository.AddAsync(Arg.Any<Employee>()).Returns(call =>
        {
            var employee = call.Arg<Employee>();
            employee.Id = 7;
            return employee;
        });
        using var response = await client.PostAsJsonAsync(Route, Sample());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/Employees/7", response.Headers.Location?.AbsolutePath, ignoreCase: true);
        var created = await response.Content.ReadFromJsonAsync<EmployeeDto>();
        Assert.NotNull(created);
        Assert.Equal(7, created.Id);
        Assert.True(created.IsActive);
        Assert.Equal(0m, created.Salary);
    }
}
