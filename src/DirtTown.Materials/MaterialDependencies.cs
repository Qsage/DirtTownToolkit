namespace DirtTown.Materials;

public sealed record MissingFineMaterial(string Material, string Fines);

public static class MaterialDependencies
{
    public static IReadOnlyList<MissingFineMaterial> MissingFines(IEnumerable<Material> definitions, IEnumerable<string> palette)
    {
        var present = new HashSet<string>(palette, StringComparer.Ordinal);
        var missing = new List<MissingFineMaterial>();
        foreach (var m in definitions.Where(m => present.Contains(m.Name)))
        {
            if (!m.Values.TryGetValue("fines", out var raw)) continue;
            var fines = MaterialCodec.Unquote(raw).Trim();
            if (fines.Length > 0 && !present.Contains(fines)) missing.Add(new(m.Name, fines));
        }
        return missing.Distinct().OrderBy(x => x.Material, StringComparer.Ordinal).ThenBy(x => x.Fines, StringComparer.Ordinal).ToArray();
    }

    public static IReadOnlyList<string> PaletteWarnings(MaterialState? state, IEnumerable<string> palette)
    {
        if (state == null) return [];
        var definitions = new List<Material>();
        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(state.BasePath))
        {
            try { definitions.AddRange(MaterialCodec.Parse(File.ReadAllText(state.BasePath), false)); }
            catch (Exception ex) { warnings.Add("Material dependencies: base registry could not be read: " + ex.Message); }
        }
        foreach (var row in state.Custom ?? [])
        {
            var material = new Material { Custom = true };
            foreach (var kv in row) material.Values[kv.Key] = kv.Value;
            definitions.Add(material);
        }
        warnings.AddRange(MissingFines(definitions, palette).Select(d => $"Material {d.Material} declares fines '{d.Fines}', missing from the site palette."));
        return warnings;
    }
}
