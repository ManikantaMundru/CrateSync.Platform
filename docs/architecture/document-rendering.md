# Shared document rendering

The document rendering building blocks are technical capabilities, not business modules.

- Documents.Abstractions owns the generic renderer interface and has no dependencies on QuestPDF or business modules.
- Documents.QuestPdf owns the QuestPDF engine, configuration and license initialization. It accepts an already composed QuestPDF document.
- Finance retains the invoice document model, business data retrieval, historical snapshots and invoice-specific layout. It delegates PDF generation to the shared engine.

The existing invoice API, frontend and schema are unchanged. No migration is required.

Other modules can implement their own typed document renderer and compose their own layouts using the shared engine. They must not reference Finance for rendering. The future Invoicing module can take ownership of the invoice layout and data without moving the engine.

The existing Documents:QuestPdfLicense configuration remains mandatory. Configure Community, Professional or Enterprise only if eligible. No default license is selected.

Validation: run dotnet build CrateSync.Platform.slnx and the integration test project's DocumentRenderingTests; smoke-test the existing Finance PDF endpoint using eligible local license configuration. Run npm run build in src/Web/cratesync-web to verify frontend compatibility.
