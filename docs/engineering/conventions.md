# Engineering conventions and workflow

1. Inspect existing feature slice, contracts, authorization and tests. Domain rules stay in domain, orchestration in application/host as appropriate, persistence in infrastructure. Use feature folders rather than generic Commands/Queries folders when module uses vertical slices.
2. Keep cross-module integration events in Contracts; avoid circular references. EF Core for transactional writes, Dapper parameterized SQL for reads. Filter tenant and applicable warehouse IDs on every query, including joins. Verify actual column names against migrations.
3. Preserve Result/Problem Details and FluentValidation patterns; use TimeProvider and UTC persistence. Local dates require explicit tenant timezone conversion. Never sum mixed currencies, unknown costs or margins.
4. Vue Composition API, TypeScript, CoreUI and existing apiFetch/apiResponse helpers. Match existing navigation and role guards; UI gating does not replace backend authorization. Abort stale requests on tenant changes. Use normal developer formatting.
5. Central Package Management: Directory.Packages.props. Verify NuGet versions and signatures. Avoid new dependencies unless needed.
6. Add EF migrations only when model changes. Check migration snapshot and run has-pending-model-changes. Apply via central runner, not startup auto-migrations.
7. Build API and IdentityServer; npm run type-check and npm run build. Unit and architecture tests plus targeted disposable SQL integration tests. global.json selects Microsoft.Testing.Platform; use dotnet run --project <test csproj> for executable suites or runner-compatible dotnet test --project syntax. Do not imply passing results without executing them.
8. Branch from develop, descriptive commits/PR, document scope and risk; do not push secrets. For V1 prioritize stabilization and documentation, not new business features.

For integration tests set CRATESYNC_TEST_CONNECTION_STRING to a disposable test SQL server; the fixture creates and drops a random CrateSyncTests_ database. Live SMTP and scheduled delivery are disabled in tests. Never use shared Azure dev for destructive tests.
