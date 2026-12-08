# Module dependency rules

Architecture tests inspect the project reference graph of every source project in the checkout, including future modules. They use the existing xUnit v3 and Shouldly packages; no new package versions are introduced.

## Rules

- Module internals cannot reference other module internals.
- Cross-module public contract references require explicit review and an exact allowlist entry.
- Domains can reference only the shared Domain building block.
- Application and Domain projects cannot directly reference selected persistence, web or rendering packages.
- Application projects cannot reference Infrastructure or the concrete QuestPDF engine.
- Public module contracts cannot reference module implementation projects, except the existing Warehousing.Contracts -> Warehousing.Domain dependency.
- Building blocks cannot depend on business modules; neither modules nor building blocks may depend on the host.
- Only Documents.QuestPdf may directly reference the QuestPDF package. Documents.Abstractions remains dependency-free.

Existing exceptions are deliberately narrow: Inventory.Application -> InboundLogistics.Contracts (shipment events), and Warehousing.Contracts -> Warehousing.Domain. Remove these when the contracts are decoupled; do not extend them without review.

The API host is the composition root and may coordinate modules. Shared integration contracts remain available to event producers and consumers.

## Run

From the repository root:

```powershell
dotnet test tests/ArchitectureTests/CrateSync.Platform.ArchitectureTests/CrateSync.Platform.ArchitectureTests.csproj
```

The tests require the source checkout alongside the test output. They inspect explicit project/package references, not compiled IL, runtime calls, dynamically imported MSBuild references or SQL schema ownership. Cross-schema Dapper queries remain a separate review concern. Existing business behaviour, database schema and frontend are unchanged.
