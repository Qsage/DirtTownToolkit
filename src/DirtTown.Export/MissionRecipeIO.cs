using System.Text.Json;
using DirtTown.Projects;
using Tomlyn;
using Tomlyn.Model;
namespace DirtTown.Export;

// Import only known mission commands. Unknown mission-like commands are an
// error, not silently discarded. Never change the source map.
public static class MissionRecipeIO
{
    public static List<JsonElement> ReadRows(string path)
    {
        var root = Toml.ToModel(File.ReadAllText(path, new System.Text.UTF8Encoding(false,true)));
        if (!root.TryGetValue("recipe", out var value) || value is not TomlArray recipe) throw new InvalidDataException("No recipe array.");
        var rows = new List<JsonElement>();
        foreach (var valueRow in recipe)
        {
            if (valueRow is not TomlTable row) throw new InvalidDataException("Invalid recipe row.");
            if (!row.TryGetValue("tool", out var t) || t is not string tool || !MissionRows.IsMissionLike(tool)) continue;
            var json = JsonSerializer.SerializeToElement(Plain(row));
            MissionRows.RequireSupported(json);
            rows.Add(json);
        }
        return rows;
    }
    private static object? Plain(object? v) => v switch
    {
        TomlTable t => t.ToDictionary(k=>k.Key,k=>Plain(k.Value)),
        TomlArray a => a.Select(Plain).ToArray(),
        string or bool or long or int or double => v,
        _ => throw new InvalidDataException("Unsupported mission field type; project not modified.")
    };
}
