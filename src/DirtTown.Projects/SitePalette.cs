namespace DirtTown.Projects;

// Toolkit's protected set, derived from the user-tested preliminary minimum.
// This is an application policy, not a claim that every ID is mandatory in every game build.
public static class SitePalette
{
    public const int Limit = 16;
    private static readonly string[] core = ["sand","gravel","asphalt","ice","snow","rock","roadmix","concrete","topsoil","dirt"];
    public static IReadOnlyList<string> Required { get; } = Array.AsReadOnly(core);
    public static bool IsRequired(string name) => core.Contains(name, StringComparer.OrdinalIgnoreCase);
    public static List<string> Complete(IEnumerable<string> selected)
    {
        var result = new List<string>();
        foreach (var name in selected)
        {
            if(string.IsNullOrWhiteSpace(name)) continue;
            var canonical = core.FirstOrDefault(x=>string.Equals(x,name,StringComparison.OrdinalIgnoreCase)) ?? name;
            if(!result.Contains(canonical,StringComparer.OrdinalIgnoreCase)) result.Add(canonical);
        }
        // Preserve existing relative order. Insert missing core names before the next core anchor.
        for(int i=0;i<core.Length;i++)
        {
            if(result.Contains(core[i],StringComparer.Ordinal)) continue;
            int position=-1;
            for(int j=i+1;j<core.Length&&position<0;j++) position=result.IndexOf(core[j]);
            if(position<0) result.Add(core[i]); else result.Insert(position,core[i]);
        }
        return result;
    }
    public static List<string> ForExport(IEnumerable<string> selected)
    {
        var result=Complete(selected);
        if(result.Count>Limit) throw new InvalidOperationException($"Site palette requires {result.Count} slots; only {Limit} are available. Remove optional materials before exporting.");
        return result;
    }
}
