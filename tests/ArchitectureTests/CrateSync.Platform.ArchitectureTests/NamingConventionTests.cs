using Xunit;

namespace CrateSync.Platform.ArchitectureTests;

public sealed class NamingConventionTests
{
    [Fact]
    public void Module_project_names_must_match_their_module_and_layer()
    {
        var graph = ProjectGraph.Load();
        ProjectGraph.AssertNoViolations(graph.Modules
            .Where(project => project.Layer is not ("Domain" or "Application" or "Infrastructure" or "Contracts") ||
                project.Name != $"CrateSync.Platform.{project.Module}.{project.Layer}")
            .Select(project => project.Path));
    }
}
