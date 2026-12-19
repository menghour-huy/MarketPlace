# Admin user management integration tests

These tests require SQL Server and permission to create and drop a database. They create uniquely named `MarketAdminUserTests_*` databases, initialize them with EF `EnsureCreated` (not migrations), and drop them afterward. They do not use or change the application's configured database. The connection string's initial catalog is ignored. Do not point the tests at a production server.

From the repository root in PowerShell:

```powershell
$env:MARKET_ADMIN_TEST_SQLSERVER = 'Server=.;Integrated Security=True;TrustServerCertificate=True'
dotnet test Market.API.Tests\Market.API.Tests.csproj --filter FullyQualifiedName~AdminUserIntegrationTests
```

Without the environment variable, the SQL Server tests are skipped. The suite enables EF SQL Server retries and exercises concurrent SuperAdmin changes, concurrent admin reads and Identity writes, and email-confirmation behavior using separate contexts.
