using Xunit;

namespace CrateSync.Platform.ArchitectureTests;

public sealed class ModuleIsolationTests
{
    [Fact]
    public void Modules_must_not_reference_other_modules_internal_projects()
    {
        var graph = ProjectGraph.Load();
        var violations = from source in graph.Modules
                         from target in graph.Dependencies(source)
                         where target.Area == "Modules" && source.Module != target.Module
                         where target.Layer != "Contracts"
                         select $"{source.Name} -> {target.Name}";

        ProjectGraph.AssertNoViolations(violations);
    }

    [Fact]
    public void Cross_module_contract_dependencies_require_explicit_review()
    {
        var graph = ProjectGraph.Load();
        // Existing inbound shipment event consumer. New entries require architecture review.
        var allowed = new HashSet<(string Source, string Target)>
        {
            ("CrateSync.Platform.Inventory.Application", "CrateSync.Platform.InboundLogistics.Contracts")
        };

        var violations = from source in graph.Modules
                         from target in graph.Dependencies(source)
                         where target.Area == "Modules" && source.Module != target.Module
                         where target.Layer == "Contracts"
                         where !allowed.Contains((source.Name, target.Name))
                         select $"{source.Name} -> {target.Name}";

        ProjectGraph.AssertNoViolations(violations);
    }

    [Fact]
    public void Modules_and_building_blocks_must_not_reference_host_projects()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Area is "Modules" or "BuildingBlocks"
            from target in graph.Dependencies(source)
            where target.Area == "Host"
            select $"{source.Name} -> {target.Name}");
    }

    [Fact]
    public void Building_blocks_must_not_reference_business_modules()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Area == "BuildingBlocks"
            from target in graph.Dependencies(source)
            where target.Area == "Modules"
            select $"{source.Name} -> {target.Name}");
    }
}
