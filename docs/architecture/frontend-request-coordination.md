# Frontend request coordination

Concurrent explicit token renewal calls share one pending promise. Initialization and /api/me refresh share pending work; successful login marks initialization complete to avoid a second /api/me call on the first protected route. Failed initialization is retryable. Session generation guards reject obsolete results on logout and explicit session changes. OIDC automatic renewal remains enabled; the library owns its own renewal lifecycle.

Warehouse reference reads in Sales and Inventory opt into in-flight sharing only, keyed by session version, exact access token and endpoint. Completed results are not retained and mutations, financial reads, stock, dashboard and binary responses are not cached. No new dependencies. Tenant settings and display preferences reuse the existing scoped store with a 60-second freshness window on subsequent loads, explicit save invalidation and warehouse-role change invalidation. No background polling added; already mounted views are not forcibly refreshed at TTL expiry.

Verify simultaneous initialization/refresh, near-expiry token calls, failed renewal, login callback, logout, tenant switch, changed roles, warehouse updates, failed requests and settings saves. Type-check/build and browser integration tests were not executed in the authoring environment. No measured performance claim.
