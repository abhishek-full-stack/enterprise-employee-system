# Enterprise Employee System

A personal full-stack portfolio project built with ASP.NET Core, EF Core, SQL Server, React and TypeScript. The repository is being developed with AI assistance; features and tests are reviewed incrementally.

## Current functionality

- Employee CRUD API with DTO validation, service and repository layers.
- SQL Server migrations and a unique email index.
- Global exception handling and OpenAPI documentation in development.
- Read-only employee directory with search, loading, empty and error states.

Authentication, server-side pagination, employee editing from the UI, and backend automated tests are still planned. The API is for local development only until authentication is implemented. Use synthetic employee data.

## Run locally

Install the .NET 10 SDK, Node.js 22.18+ or 24+, and a development SQL Server instance.

### API

From the repository root:

```bash
cd enterprise-employee-system/backend/EmployeeManagement.API
dotnet restore
dotnet tool install --global dotnet-ef --version 10.0.8
```

Set `ConnectionStrings__DefaultConnection` in the local environment to your development database connection string. Keep credentials out of the repository. If you already have the matching EF tool installed, skip its installation.

```bash
dotnet ef database update
dotnet run --launch-profile http
```

The HTTP development profile listens on port 5127. The employee collection is available at `/api/employees` and OpenAPI at `/openapi/v1.json`.

### Frontend

In a separate terminal from the repository root:

```bash
cd enterprise-employee-system/frontend
npm ci
npm run dev
```

Vite proxies `/api` to the local API. Open the URL printed by Vite. The proxy is only for local development; a production deployment needs its own API routing and authorization.

```bash
npm test
npm run lint
npm run build
```

## Employee API errors

The API returns Problem Details JSON with `type`, `title` and `status`. For a 400 response, inspect `errors` for lists of messages keyed by field or JSON path. A malformed or missing request body may have a request-level error.

Employee IDs must be positive integers. For updates, the body ID must match the URL. Include salary on create and update, even when it is zero. Include the joining date on create. Future joining dates and duplicate email addresses detected by the service return 400.

A missing employee returns 404. Unexpected failures return 500 without exposing exception messages.
