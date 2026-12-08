using System.Xml.Linq;
using Shouldly;

namespace CrateSync.Platform.ArchitectureTests;

internal sealed record ProjectNode(
    string Path,
    string Name,
    string Area,
    string? Module,
    string Layer,
    IReadOnlyList<string> References,
    IReadOnlyList<string> Packages);

internal sealed class ProjectGraph
{
    private const string Prefix = "CrateSync.Platform.";

    public IReadOnlyList<ProjectNode> Projects { get; }

    private ProjectGraph(IReadOnlyList<ProjectNode> projects)
    {
        Projects = projects;
    }

    public static ProjectGraph Load()
    {
        var root = FindRepositoryRoot();
        var source = Path.Combine(root, "src");
        var projects = Directory.EnumerateFiles(source, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(source, path)
                .Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj" or "node_modules"))
            .Select(path => ReadProject(root, path))
            .OrderBy(project => project.Path, StringComparer.Ordinal)
            .ToArray();

        projects.ShouldNotBeEmpty();
        projects.Any(project => project.Module == "Sales").ShouldBeTrue();
        projects.Any(project => project.Module == "Finance").ShouldBeTrue();
        projects.Any(project => project.Name == Prefix + "Documents.QuestPdf").ShouldBeTrue();
        return new ProjectGraph(projects);
    }

    public IEnumerable<ProjectNode> Modules => Projects.Where(project => project.Area == "Modules");

    public IEnumerable<ProjectNode> Dependencies(ProjectNode source)
    {
        foreach (var reference in source.References)
        {
            var target = Projects.SingleOrDefault(project => project.Path == reference);
            target.ShouldNotBeNull($"Unresolved source project reference: {source.Path} -> {reference}");
            yield return target!;
        }
    }

    public static void AssertNoViolations(IEnumerable<string> violations)
    {
        var failures = violations.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        failures.ShouldBeEmpty("Architecture violations:" + Environment.NewLine +
            string.Join(Environment.NewLine, failures));
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CrateSync.Platform.slnx")) &&
                Directory.Exists(Path.Combine(directory.FullName, "src")))
                return directory.FullName;
        }

        throw new InvalidOperationException(
            "Architecture tests must run from a build output inside the repository checkout.");
    }

    private static ProjectNode ReadProject(string root, string path)
    {
        var relative = Normalize(Path.GetRelativePath(root, path));
        var parts = relative.Split('/');
        var area = parts[1];
        var name = Path.GetFileNameWithoutExtension(path);
        var module = area == "Modules" ? parts[2] : null;
        var layer = name.Split('.').Last();
        var document = XDocument.Load(path);

        var references = document.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => RequiredInclude(element, relative))
            .Select(reference => Normalize(Path.GetRelativePath(root,
                Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,
                    reference.Replace('\\', Path.DirectorySeparatorChar)
                        .Replace('/', Path.DirectorySeparatorChar))))))
            .ToArray();

        var packages = document.Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => RequiredInclude(element, relative))
            .ToArray();

        return new ProjectNode(relative, name, area, module, layer, references, packages);
    }

    private static string RequiredInclude(XElement element, string path) =>
        element.Attribute("Include")?.Value ??
        throw new InvalidOperationException($"Missing Include on {element.Name} in {path}.");

    private static string Normalize(string path) => path.Replace('\\', '/');
}
