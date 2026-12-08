namespace CrateSync.Platform.ArchitectureTests;

internal static class DependencyRules
{
    public static bool IsInfrastructurePackage(string package) =>
        package.Equals("Dapper", StringComparison.OrdinalIgnoreCase) ||
        package.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase) ||
        package.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase) ||
        package.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase) ||
        package.StartsWith("QuestPDF", StringComparison.OrdinalIgnoreCase) ||
        package.StartsWith("SixLabors.ImageSharp", StringComparison.OrdinalIgnoreCase);
}
