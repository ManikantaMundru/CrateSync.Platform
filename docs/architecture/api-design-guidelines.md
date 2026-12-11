# API design and request efficiency

Prefer cohesive read models that match a screen or workflow. Review request counts, response sizes, database round trips and authorization before adding endpoints. Consolidate related reads when the same data is repeatedly fetched; avoid large unrelated payloads on hot paths. Keep binary assets separately cacheable. Preserve business commands for independent state transitions, and preserve domain ownership.

Settings use a permission-filtered consolidated representation and section-scoped PATCH. Omitted fields remain unchanged; explicit null clears nullable values. Reject unknown fields, validate before mutation, and avoid pretending cross-module independent writes are atomic. Retain legacy contracts during migration. Cache invalidation follows successful writes. Use request deduplication, tenant/user scope guards, and explicit refresh after edits; never treat client caching as authorization.

For future PRs, review repeated /api/me and reference-data calls, detail screens, dashboard polling, and cross-module reporting. Measure before optimizing; no arbitrary endpoint-count target. Verify role boundaries, stale requests, tenant switching, concurrent edits, cancellation, and legacy compatibility.
