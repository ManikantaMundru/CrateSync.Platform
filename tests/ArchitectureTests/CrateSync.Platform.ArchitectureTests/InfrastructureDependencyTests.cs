using Xunit;

namespace CrateSync.Platform.ArchitectureTests;

public sealed class InfrastructureDependencyTests
{
    [Fact]
    public void QuestPdf_package_is_owned_by_the_shared_rendering_project()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(
            from source in graph.Projects
            where source.Name != "CrateSync.Platform.Documents.QuestPdf"
            from package in source.Packages
            where package.Equals("QuestPDF", StringComparison.OrdinalIgnoreCase)
            select $"{source.Name} -> {package}");
    }

    [Fact]
    public void Document_abstractions_must_remain_dependency_free()
    {
        var graph = ProjectGraph.Load();
        var project = graph.Projects.Single(node =>
            node.Name == "CrateSync.Platform.Documents.Abstractions");

        ProjectGraph.AssertNoViolations(project.References.Concat(project.Packages));
    }

    [Fact]
    public void Shared_rendering_engine_must_not_depend_on_business_or_application_projects()
    {
        var graph = ProjectGraph.Load();
        var engine = graph.Projects.Single(node =>
            node.Name == "CrateSync.Platform.Documents.QuestPdf");

        ProjectGraph.AssertNoViolations(graph.Dependencies(engine)
            .Where(target => target.Name != "CrateSync.Platform.Documents.Abstractions")
            .Select(target => $"{engine.Name} -> {target.Name}"));
    }
}
