# Enterprise Employee System

A personal full-stack portfolio project built with ASP.NET Core, EF Core, SQL Server, React and TypeScript. The repository is being developed with AI assistance; features and tests are reviewed incrementally.

## Current functionality

- Employee CRUD API with DTO validation, service and repository layers.
- SQL Server migrations and a unique email index.
- Global exception handling and OpenAPI documentation in development.
- Read-only employee directory with search, loading, empty and error states.

Authentication, server-side pagination and employee editing from the UI are still planned. The API is for local development only until authentication is implemented. Use synthetic employee data.

## Run locally

Install the .NET 10 SDK, Node.js 22.18+ or 24+, and a development SQL Server instance.

### Backend tests

Run the xUnit suite from the repository root with the .NET 10 SDK. No database setup is needed.

```bash
dotnet test enterprise-employee-system/backend/EmployeeManagement.API/EmployeeManagement.API.sln
```

Service tests check validation and updates. HTTP tests run the API in process with ASP.NET Core's test server and check request binding, Problem Details and employee creation. These tests use synthetic data and repository substitutes. The default run skips the three SQL Server tests.

### SQL Server integration tests

From the repository root, run the following command with Bash, OpenSSL, the .NET 10 SDK and a local Docker engine for Linux x86-64 containers. Running the script accepts the SQL Server Developer edition EULA for this disposable test instance.

```bash
bash enterprise-employee-system/backend/run-sql-tests.sh
```

The script uses the official SQL Server 2022 image, a random password, a loopback port and a new volume. It removes the container and volume on exit. It does not read the application's database credentials for these tests.

The tests apply the EF migrations, exercise CRUD across fresh contexts and check the unique email index with case variants under `SQL_Latin1_General_CP1_CI_AS`. Two HTTP requests wait at the save boundary after both email checks pass. The expected result is one 201, one 400 with an Email validation error and one stored employee. The script recreates the container with the same volume and checks that employee again.

The duplicate-write handler recognizes the English SQL Server 2601 message for `dbo.Employees` and `IX_Employees_Email`. Other persistence failures follow the generic error path. A skipped suite or failed image pull provides no SQL Server verification.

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
