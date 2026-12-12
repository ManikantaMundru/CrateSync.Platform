# Integration test database configuration

The API reads connection strings during minimal-host service registration. The test factory supplies its generated connection string through host configuration before the entry point registers services and repeats it in application configuration. Do not set ConnectionStrings__CrateSync to the development database to make the tests pass.

The factory creates a unique CrateSyncTests_<guid> database on the configured SQL Server (CRATESYNC_TEST_CONNECTION_STRING or Windows LocalDB default). The configured account must be allowed to create and drop test databases. Use a dedicated development/test SQL Server, never a production server. EF context database and server identity are checked before migrations, resets and deletion. The Dapper connection is checked after migrations. Existing fixture schema and reset behavior are otherwise unchanged.

PowerShell example using Windows authentication:
```powershell
$env:CRATESYNC_TEST_CONNECTION_STRING = 'Server=localhost;Integrated Security=true;TrustServerCertificate=true;'
dotnet test
```

Use the actual local SQL Server instance name. The factory overrides the catalog, not the server. Do not commit credentials.

This fixes the early missing connection-string failure reported after PR 111. Actual database connectivity, migrations and business journey assertions still require execution locally; they were not verified in the authoring environment.
