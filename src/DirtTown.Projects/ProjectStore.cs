using System.Text.Json;
using System.Text.RegularExpressions;

namespace DirtTown.Projects;

public sealed record ProjectIssue(string Field, string Message, bool IsError);
public sealed record ProjectLoadResult(ToolkitProject Project, bool IsLegacy, string SourcePath)
{
    public IReadOnlyList<ProjectIssue> Issues => ProjectValidator.Validate(Project.Map);
}

public static class ProjectStore
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true };
    public static ProjectLoadResult Load(string file)
    {
        file = Path.GetFullPath(file);
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Expected JSON object.");
        bool legacy = !root.TryGetProperty("format", out var format);
        ToolkitProject project;
        if (legacy)
        {
            if (!root.TryGetProperty("name", out _) || !root.TryGetProperty("layers", out _)) throw new InvalidDataException("Not a GaeaToDirtTown project.");
            project = new() { Map = root.Deserialize<MapProject>(Options) ?? throw new InvalidDataException("Empty map") };
        }
        else
        {
            if (format.ValueKind != JsonValueKind.String || format.GetString() != "dirttown-toolkit" || !root.TryGetProperty("schema_version", out var version) || !version.TryGetInt32(out int v) || v != 1 || !root.TryGetProperty("map", out _)) throw new InvalidDataException("Unsupported project format or version.");
            project = root.Deserialize<ToolkitProject>(Options) ?? throw new InvalidDataException("Empty project");
        }
        if (project.Map is null || project.Map.Layers is null || project.Map.Masks is null || project.Map.Geology is null || project.Map.Spawns is null || project.Map.Missions is null) throw new InvalidDataException("Missing project collection.");
        if (project.Map.Layers.Any(x => x is null) || project.Map.Masks.Any(x => x is null) || project.Map.Geology.Any(x => x is null)) throw new InvalidDataException("Null layer or mask.");
        ResolvePaths(project.Map, Path.GetDirectoryName(file)!);
        return new(project, legacy, file);
    }
    public static string ResolvePath(string? path, string directory)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        // Keep Windows absolute paths intact even when inspecting on another OS.
        if (Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") || path.StartsWith(@"\\")) return path;
        return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(directory, path.Replace('\\', Path.DirectorySeparatorChar)));
    }
    private static void ResolvePaths(MapProject p, string dir)
    {
        p.Image = ResolvePath(p.Image, dir); p.BrushCatalog = ResolvePath(p.BrushCatalog, dir); p.OriginalBrushCatalog = ResolvePath(p.OriginalBrushCatalog, dir);
        foreach (var m in p.Masks) m.Image = ResolvePath(m.Image, dir);
        foreach (var g in p.Geology) g.Image = ResolvePath(g.Image, dir);
    }
    public static void SaveNew(ToolkitProject p, string file, bool relativePaths = true)
    {
        file = Path.GetFullPath(file);
        if (p.Format != "dirttown-toolkit" || p.SchemaVersion != 1) throw new InvalidDataException("Unsupported project version.");
        // Clone before path conversion; never change the live model.
        var copy = JsonSerializer.Deserialize<ToolkitProject>(JsonSerializer.Serialize(p, Options), Options)!;
        if (relativePaths)
        {
            string Rel(string s) => string.IsNullOrEmpty(s) || !Path.IsPathFullyQualified(s) ? s : Path.GetRelativePath(Path.GetDirectoryName(file)!, s);
            copy.Map.Image = Rel(copy.Map.Image); copy.Map.BrushCatalog = Rel(copy.Map.BrushCatalog); copy.Map.OriginalBrushCatalog = Rel(copy.Map.OriginalBrushCatalog);
            foreach (var m in copy.Map.Masks) m.Image = Rel(m.Image);
            foreach (var g in copy.Map.Geology) g.Image = Rel(g.Image);
        }
        // CreateNew deliberately refuses to overwrite an existing legacy or toolkit file.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(copy, Options);
        using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
    }
}
