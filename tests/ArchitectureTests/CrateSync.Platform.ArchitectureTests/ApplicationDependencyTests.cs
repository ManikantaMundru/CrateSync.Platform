using Xunit;

namespace CrateSync.Platform.ArchitectureTests;

public sealed class ApplicationDependencyTests
{
    [Fact]
    public void Application_projects_must_not_depend_on_infrastructure_or_host()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Layer == "Application"
            from target in graph.Dependencies(source)
            where target.Layer == "Infrastructure" || target.Area == "Host" ||
                target.Name == "CrateSync.Platform.Documents.QuestPdf"
            select $"{source.Name} -> {target.Name}");
    }

    [Fact]
    public void Application_projects_must_not_reference_infrastructure_packages()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Layer == "Application"
            from package in source.Packages
            where DependencyRules.IsInfrastructurePackage(package)
            select $"{source.Name} -> {package}");
    }

    [Fact]
    public void Public_contracts_must_not_expose_module_implementation_projects()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Modules
            where source.Layer == "Contracts"
            from target in graph.Dependencies(source)
            where target.Area == "Modules" && !IsExistingException(source, target)
            select $"{source.Name} -> {target.Name}");
    }

    [Fact]
    public void Public_contracts_must_not_reference_infrastructure()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Layer == "Contracts" || source.Name == "CrateSync.Platform.IntegrationContracts"
            from target in graph.Dependencies(source)
            where target.Area == "Host" || target.Layer == "Infrastructure" ||
                target.Name == "CrateSync.Platform.Documents.QuestPdf"
            select $"{source.Name} -> {target.Name}");
    }

    private static bool IsExistingException(ProjectNode source, ProjectNode target) =>
        source.Name == "CrateSync.Platform.Warehousing.Contracts" &&
        target.Name == "CrateSync.Platform.Warehousing.Domain";
}
