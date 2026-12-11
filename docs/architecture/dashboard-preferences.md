# Dashboard preferences

Personalization is browser-local in this increment, not synchronized across devices. The storage key includes the authenticated API user ID, tenant ID, and access mode. Only display/filter choices are persisted; no financial values, credentials, or API responses. Explicit Save as default and Reset default controls avoid overwriting a saved configuration during temporary exploration.

Saved JSON is versioned and validated. Relative periods (today, last seven/thirty days and this month) are recalculated using the tenant reporting time zone; custom dates remain fixed. Browser time is used for relative periods; API date validation remains authoritative. Unsupported browser time-zone IDs fall back to the server's month default. Shared chart/table preference is injected into dashboard chart widgets; inherently tabular reports remain tables.

On restoration, warehouse choices and report/breakdown choices are checked against current capabilities. Currency is checked against actual loaded data. Existing server authorization remains authoritative. Invalid or unavailable storage falls back safely, and write failures are shown to the user. Sign-out, user, tenant or access-mode changes clear in-memory preferences and data before reloading. Local storage remains on the device until reset or browser data removal; it is not a security boundary.

No backend changes, migrations, packages or SignalR. Verify two users and tenants on the same browser, removed warehouse access, changed roles, corrupted storage, denied storage, refresh after midnight, save/reset, and charts/tables. Frontend build and browser checks were not run in the authoring environment.
