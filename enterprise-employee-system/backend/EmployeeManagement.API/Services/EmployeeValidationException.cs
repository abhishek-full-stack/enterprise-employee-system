namespace EmployeeManagement.API.Services;

public sealed class EmployeeValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
