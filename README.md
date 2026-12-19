# MarketPlace

A multi-store marketplace application built with **.NET 10**, **ASP.NET Core MVC**, and **ASP.NET Core Web API**. The solution separates the user-facing web application from backend API services and organizes application logic, persistence, and shared contracts into dedicated projects.

> **Project status:** In active development. Authentication and the initial application structure are implemented. Product catalog, ordering, payments, and other marketplace capabilities should be considered planned until they are implemented.

## Overview

MarketPlace is being developed as a foundation for a multi-store e-commerce platform. Its current focus is the application architecture, client-to-API communication, and user authentication.

### Current capabilities

- User registration and login through the web client and backend API.
- JWT generation and role-based identity integration with ASP.NET Core Identity.
- Cookie-based sign-in for the MVC web application.
- Shared request and response DTOs between client and API.
- API response envelopes and centralized exception handling.
- Configurable HTTP client timeout, retry, and circuit-breaker policies.
- Application logging for client and API components.

### Technology stack

| Area | Technologies |
| --- | --- |
| Framework | .NET 10 |
| Web client | ASP.NET Core MVC, Razor views |
| Backend | ASP.NET Core Web API |
| Application patterns | MediatR, FluentValidation |
| Authentication | ASP.NET Core Identity, JWT, cookie authentication |
| Data access | Entity Framework Core, SQL Server |
| HTTP resiliency | HttpClient, Polly |
| Logging | Serilog on the client; rolling-file logging in the API |
| Shared contracts | C# class library / DTOs |

## Solution structure

| Project | Responsibility |
| --- | --- |
| `Market.Client` | User-facing web application, MVC controllers and Razor views |
| `Market.Client.API` | Typed HTTP clients and communication from the web client to the backend |
| `Market.API` | Backend API host, controllers, middleware, and response formatting |
| `Market.API.Application` | Use cases, MediatR commands/handlers, validators, and application abstractions |
| `Market.API.Persistence` | Entity Framework Core, SQL Server, ASP.NET Core Identity, and data access |
| `Market.API.Domain` | Reserved for domain entities and business rules; currently a placeholder |
| `Market.API.Infrastructure` | Reserved for external infrastructure integrations; currently a placeholder |
| `Market.Shared.Contracts` | DTOs shared between the client and API |
| `MarketPlace.slnx` | .NET solution file |

## Architecture

The main request flow is:

```text
Browser
   |
   v
Market.Client
(ASP.NET Core MVC)
   |
   v
Market.Client.API
(HttpClient + resiliency)
   |
   v
Market.API
(ASP.NET Core Web API)
   |
   v
Market.API.Application
(MediatR + validation)
   |
   v
Application abstractions
   |
   v
Market.API.Persistence
(EF Core + ASP.NET Core Identity)
   |
   v
SQL Server
```

The client and API share request/response types through `Market.Shared.Contracts`. The architecture is separated into layers, while the Domain and Infrastructure projects are currently placeholders and should not be considered fully implemented.

## Getting started

### Prerequisites

Install the following before running the solution:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [SQL Server](https://www.microsoft.com/sql-server) or a compatible SQL Server instance
- An IDE or editor such as [Visual Studio](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/)

### 1. Clone the repository

```bash
git clone https://github.com/menghour-huy/MarketPlace.git
cd MarketPlace
```

### 2. Configure the backend API

Set the database connection string and JWT settings for `Market.API` using **User Secrets**, environment variables, or another secure configuration provider.

The main configuration keys are:

- `ConnectionStrings:DefaultConnection`
- `Jwt:Key`
- `Jwt:Issuer`
- `Jwt:Audience`
- `Jwt:ExpiryMinutes`

For local development, you can use User Secrets from the API project directory:

```bash
cd Market.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "YOUR_SQL_SERVER_CONNECTION_STRING"
dotnet user-secrets set "Jwt:Key" "YOUR_SECURE_RANDOM_SECRET_KEY"
dotnet user-secrets set "Jwt:Issuer" "YOUR_JWT_ISSUER"
dotnet user-secrets set "Jwt:Audience" "YOUR_JWT_AUDIENCE"
dotnet user-secrets set "Jwt:ExpiryMinutes" "60"
cd ..
```

Replace every placeholder with your local values. Use a sufficiently long, random JWT signing key and **never commit secrets, passwords, or production connection strings** to source control.

### 3. Configure the web client

Configure the API base URL in `Market.Client` using local configuration or environment variables:

- `ApiSettings:BaseUrl`
- `ApiSettings:TimeoutSeconds`

Make sure the URL points to the address and port where the backend API is listening.

### 4. Restore and build

From the repository root:

```bash
dotnet restore MarketPlace.slnx
dotnet build MarketPlace.slnx
```

### 5. Apply database migrations

The API seeds roles at startup. In production, apply EF Core migrations explicitly before starting it; the API refuses to start when migrations are pending. In non-production environments it applies pending migrations at startup. In particular, `20261113000855_Phase1IdentityFoundation` moves the Identity role columns into `core.tbl_Roles`; an older database otherwise fails with invalid column names during role seeding.

`20261219063640_PermissionCatalog` adds `core.tbl_Permissions`, a unique permission-code index, and the shared permission catalog. `20261219064122_StoreMembershipFoundation` adds a minimal GUID-only `core.tbl_Stores` principal and the membership, role, role-permission, member-role, and invitation tables. Neither migration creates store-specific roles or assigns permissions to users. Their rollbacks drop the new tables and their data; review before rolling them back.

`20261219072410_PlatformRolePermissions` and `20261219072625_CompletePlatformPermissionCatalog` add platform grants and the remaining catalog entries without replacing the existing store permissions. `20261219073044_PlatformPermissionCacheRevision` adds a singleton revision and triggers on the permission and platform-grant tables. These migrations do not drop Identity or store data; their rollback methods intentionally refuse to run because deleting grants or cache invalidation could be unsafe. Before deployment, check for pre-existing catalog codes or IDs that conflict with the seeded entries; a conflict fails the migration instead of overwriting data. Back up the database and review the generated migration script before applying it.

The legacy `core.tbl_Users.StoreId` is preserved, but is not automatically converted to membership: there was no existing store table to validate its values against. Reconcile legacy store IDs and create memberships explicitly once store data is defined. Member-role assignments require the same `StoreId` as both the member and role; the database enforces this using composite foreign keys. Store and user deletes are restricted when referenced; member-role rows cascade from members and role-permission rows cascade from roles. Role names and permission codes follow the SQL Server database collation.

Invitation code must hash high-entropy tokens before storing them in `TokenHash` and must never persist raw tokens. New membership and catalog timestamps must be UTC; the EF mappings reject non-UTC writes and restore the UTC kind when reading SQL Server `datetime2` values.

Back up existing databases and review the migration and its data transfer before applying it. The API and EF tooling use `core.__EFMigrationsHistory`. If a database has history in `dbo.__EFMigrationsHistory`, first verify that the recorded migrations match the actual schema. If `core.__EFMigrationsHistory` does not already exist, move the existing history in the target database:

```sql
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    THROW 50000, 'The dbo migration history table does not exist.', 1;
IF OBJECT_ID(N'core.__EFMigrationsHistory', N'U') IS NOT NULL
    THROW 50000, 'The core migration history table already exists; reconcile the histories manually.', 1;
ALTER SCHEMA core TRANSFER dbo.__EFMigrationsHistory;
```

If both history tables exist, reconcile them and the actual schema manually; do not blindly rerun migrations. The role migration also stops if a legacy role has no matching `core.tbl_Roles` row, so those records can be reconciled without data loss.

From the repository root, with the API's connection string configured:

```bash
dotnet ef migrations list --project Market.API.Persistence --startup-project Market.API
dotnet ef database update --project Market.API.Persistence --startup-project Market.API
```

If the EF Core CLI is not installed, install it using the official [EF Core tools documentation](https://learn.microsoft.com/ef/core/cli/dotnet). Use an EF CLI version compatible with the project's EF Core version and verify the target connection string before running database commands.

SQL Server integration tests are opt-in. Set `MARKET_TEST_SQLSERVER` to a test SQL Server connection string before running the tests. They use `tempdb`; the membership test creates an isolated schema and tables inside a rolled-back transaction and requires permission to create schemas and tables. Without this variable, those tests are reported as skipped.

### 6. Run the applications

Run the backend API and web client in separate terminals. For example:

Terminal 1 — API:

```bash
dotnet run --project Market.API
```

Terminal 2 — web client:

```bash
dotnet run --project Market.Client
```

Use the actual local URLs printed by each application. Ensure `Market.Client` has the correct `ApiSettings:BaseUrl` and that the API can connect to SQL Server.

## Authentication flow

1. A user submits the login or registration form in `Market.Client`.
2. The client API layer sends the request to `Market.API`.
3. The API forwards the use case to a MediatR command handler.
4. The persistence implementation uses ASP.NET Core Identity to manage user credentials and roles.
5. On successful login, the API returns an authentication response containing a JWT.
6. The web client stores the token in session and creates an authentication cookie for the signed-in user.
7. Authenticated API calls can attach the token as a bearer token.

The API uses a common response envelope. Client API calls should account for the wrapped response format rather than assuming every endpoint returns a raw DTO.

## Platform administration

Platform administrators can manage global users and the support team from the admin area. The API provides paginated, searchable, filterable, and sortable user lists, profile details and edits, account status changes, and platform role assignment. Roles are `SuperAdmin`, `PlatformAdmin`, `PlatformSupport`, and `Customer`; they are distinct from store roles.

Active users are authorized by their current platform roles and active permission grants; SuperAdmin bypasses grants for known active platform permissions. PlatformSupport can read users when granted `users.view`. Only SuperAdmin can change privileged role assignments or modify privileged accounts; privileged self-role changes and removal or deactivation of the last active SuperAdmin are prohibited. This stricter rule prevents a restricted administrator from taking over another configurable role. The API checks current account status and roles rather than relying solely on access-token claims. Initial SuperAdmin provisioning is an operational prerequisite; the application does not automatically grant it to a user. The MVC sign-in cookie retains its original role claims, so sign out and back in after being granted an administrator role to see admin navigation.

The 22 platform codes cover dashboard, users, roles, stores, products, orders, support and settings. Existing shared catalog entries retain their IDs; store-role grants never imply platform grants. On first startup after role creation, defaults grant PlatformAdmin dashboard, users, stores, products, orders and support permissions plus `roles.view` and `roles.assign`; PlatformSupport receives dashboard, user/store/order view and support view/manage. Customer receives none. A durable per-role marker preserves later customizations, including empty grants. Only SuperAdmin can edit PlatformAdmin or PlatformSupport permissions.

The API endpoints are `GET /api/admin/users`, `GET /api/admin/users/{id}`, `PUT /api/admin/users/{id}/profile`, `PUT /api/admin/users/{id}/status`, and `PUT` or `DELETE /api/admin/users/{id}/roles/{role}`. List query parameters are `page`, `pageSize`, `search`, `role`, `status`, `sortBy`, and `descending`. The support page uses the `PlatformSupport` role filter; it does not manage store staff or tickets. `GET /api/admin/permissions/current` returns effective codes; SuperAdmin-only endpoints `GET /api/admin/permissions/roles`, `GET /api/admin/permissions/catalog`, `GET /api/admin/permissions/catalog/groups`, and `GET` or `PUT /api/admin/permissions/roles/{roleId}` manage the catalog and replace a role's grants. The PUT body is `{ "permissionIds": ["<guid>"] }`; an empty list removes all grants.

Permission cache hits still check live account roles and the shared SQL Server revision. Catalog or platform-grant changes increment the revision transactionally, invalidating caches across instances; do not disable the revision triggers or modify the revision row manually. A missing revision fails closed. The singleton revision serializes writes to these tables and should be monitored under high write load. In-flight requests can complete using the authorization state observed before a concurrent revocation.

Admin SQL Server integration tests are opt-in via `MARKET_ADMIN_TEST_SQLSERVER`. Use a dedicated test server: these tests require create/drop database permissions, create randomly named `MarketAdminUserTests_...` databases, and drop only those test databases after execution. They do not use the application's configured database. Without this variable they are skipped.

## Documentation

- [Technical Documentation](TECHNICAL_DOCUMENTATION.md) — solution projects, implementation notes, configuration, and request flows.
- [Timeout Fix Summary](TIMEOUT_FIX_SUMMARY.md) — notes on HTTP timeout troubleshooting and fixes.

## Security notes

- Keep secrets and credentials out of source control.
- Use HTTPS for non-local environments.
- Use secure, environment-specific JWT signing keys.
- Review cookie settings, token lifetime, authorization policies, and session handling before production deployment.
- Validate and test all configuration and database migrations before using real data.

## Roadmap

The broader marketplace roadmap may include the following areas as the project evolves:

- Store and seller management
- Product catalog and categories
- Product search and filtering
- Shopping cart and checkout
- Order management
- Payment and delivery integrations
- Public product pages and search-engine optimization
- Automated tests and deployment pipelines

These are roadmap ideas, not a claim that the features are already available.

## Contributing

Contributions and suggestions are welcome. For substantial changes, open an issue first to discuss the proposed approach. Keep changes focused, follow the existing project boundaries, and add tests when practical.

## License

No license has currently been specified. Unless a license is added to this repository, reuse and redistribution are not automatically granted.
