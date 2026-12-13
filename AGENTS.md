# CrateSync AI assistant instructions

Read README.md, docs/architecture/system.md, docs/architecture/database-relationships.md and docs/engineering/conventions.md before changing code. Read relevant existing module source, handlers, configuration, tests and migration snapshot; docs are orientation, not proof of current behavior.

- Current phase: V1 feature freeze; prioritize documentation, Azure dev readiness and verified defect fixes. Do not expand scope without request.
- Preserve .NET 10 modular monolith, vertical feature slices, EF writes/Dapper reads, module Contracts boundaries and existing Vue/CoreUI patterns. Do not introduce Redis or new frameworks for V1.
- Tenant isolation and role checks are mandatory on server-side reads/writes/exports/email. Never trust tenant IDs supplied by browser. Background reporting uses explicit trusted tenant scope; never fabricate HTTP identities.
- Preserve financial reconciliation, currency separation, stock reservations, idempotent invoice issuance and outbox behavior.
- Use centrally managed package versions; inspect actual library signatures and compile before declaring fixes verified.
- Never commit secrets, real customer information, tokens or production connection strings. Never run destructive tests against shared databases.
- Branch from develop, use readable formatting and small reviewable commits. Run applicable build/tests; disclose anything not run. Do not merge/deploy or create paid resources without explicit authorization and verified target.
- Update docs and migration snapshots with material changes. Use scripts/Update-Database.ps1, respecting context prerequisites.

For user-facing guides see src/Web/cratesync-web/src/docs/usage.md. For deployment see docs/deployment/azure-dev.md.
