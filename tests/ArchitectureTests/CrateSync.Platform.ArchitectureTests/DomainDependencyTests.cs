using Xunit;

namespace CrateSync.Platform.ArchitectureTests;

public sealed class DomainDependencyTests
{
    [Fact]
    public void Domain_projects_may_only_reference_the_shared_domain_building_block()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Modules
            where source.Layer == "Domain"
            from target in graph.Dependencies(source)
            where target.Name != "CrateSync.Platform.BuildingBlocks.Domain"
            select $"{source.Name} -> {target.Name}");
    }

    [Fact]
    public void Domain_projects_must_not_reference_persistence_or_rendering_packages()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Layer == "Domain"
            from package in source.Packages
            where DependencyRules.IsInfrastructurePackage(package)
            select $"{source.Name} -> {package}");
    }
}
