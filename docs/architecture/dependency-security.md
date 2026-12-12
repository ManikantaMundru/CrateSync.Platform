# Dependency security and image licensing — December 2026

## Security updates

Central package management aligns existing 10.0.13 Microsoft packages to 10.0.16, including EF Core, JWT bearer, Identity EF, MVC testing and Extensions abstractions. Central transitive pinning selects Microsoft.Bcl.Cryptography 10.0.16 and Microsoft.OpenApi 2.7.5; no warning suppressions. Remain on .NET 10 LTS.

Verified advisories:
- https://github.com/advisories/GHSA-47j5-f64q-w7xc — Identity EF 10.0.16 and patched ASP.NET Core runtime.
- https://github.com/advisories/GHSA-jhxf-6qff-p2jg — Bcl.Cryptography 10.0.16 and patched .NET runtime.
- https://github.com/advisories/GHSA-v5pm-xwqc-g5wc — OpenAPI.NET 2.7.5 or 3.5.4.

Update the installed .NET 10 runtime and ASP.NET Core runtime to at least 10.0.16 on development and deployment hosts; package updates alone do not update framework-dependent deployments. Verify actual restore results and transitive vulnerabilities. OpenAPI stays on the existing major version for Swashbuckle compatibility.

## Logo processing

Replace ImageSharp 3.2.1 with SkiaSharp 4.159.0 (MIT) and matching Linux NoDependencies native assets, retaining Windows/macOS assets from the managed package's dependencies. Native loading must be verified for deployment architectures. Keep the applicable SkiaSharp and bundled third-party copyright/license notices when distributing the application. See https://github.com/mono/SkiaSharp/blob/main/LICENSE.md and upstream package notices. No commercial ImageSharp key or warning suppression is introduced.

The existing tenant logo endpoint, database rows, content hash and normalized PNG storage remain unchanged. Size limits (2 MiB input/output), actual format detection (PNG/JPEG/WebP), dimensions (2048x2048), first-frame decoding, full decode result and re-encoding from pixels remain enforced. Cancellation is checked before and after synchronous native processing. Native codec errors are not silently treated as deployment success. No migration. Existing logos remain readable.

QuestPDF and Duende IdentityServer retain their existing license requirements; this change does not certify eligibility or remove those obligations.

## Local/CI verification

Run dotnet restore, dotnet build -c Release, dotnet test, and dotnet list package --vulnerable --include-transitive. Verify API startup, IdentityServer login/tenant selection, Swagger generation, logo upload for each supported format, malformed/oversized input, existing logo retrieval and PDF invoice rendering. Run logo tests on Windows and the target Linux deployment runtime. Review all new native transitive dependencies and license notices before shipping.

The authoring environment did not execute restore, build, tests or runtime checks; the security fixes target the reported advisories, not a guarantee that the full dependency graph has no vulnerabilities.

## Test runner

The repository uses xUnit v3 with Microsoft.Testing.Platform. Root global.json selects MTP for dotnet test on .NET 10/11 SDKs without pinning an SDK version. Explicitly pin Microsoft.Extensions.Identity.Core 10.0.16 for GHSA-fq9x-gv3c-8fxr as well. Verify restore and test execution on the actual PR branch.
