using EmployeeManagement.API.Services;

namespace EmployeeManagement.API.Middleware;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (EmployeeValidationException error) when (!context.Response.HasStarted)
        {
            await Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [error.Field] = [error.Message]
            }).ExecuteAsync(context);
        }
    }
}
