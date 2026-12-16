using System.Text.Json;
namespace DirtTown.Projects;

// The project stores the recipe operations in original order, not an interpreted
// or flattened mission tree. Deletions/moves must survive regeneration too.
public static class MissionRows
{
    public static bool IsMissionLike(string tool) => tool.StartsWith("task_", StringComparison.OrdinalIgnoreCase) || tool.StartsWith("mission_", StringComparison.OrdinalIgnoreCase);
    private static string Text(JsonElement row, string name) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    private static bool Index(JsonElement row, string name, bool optional) => !row.TryGetProperty(name, out var value) ? optional : value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int i) && i >= 0;
    public static bool IsSupported(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object) return false;
        string tool = Text(row, "tool"), kind = Text(row, "kind"), id = Text(row, "id");
        if (row.TryGetProperty("kind", out var k) && k.ValueKind != JsonValueKind.String) return false;
        return tool switch
        {
            "task_add" => id.Length > 0 && kind.Length > 0 && Index(row, "mission", true),
            "task_delete" => id.Length > 0,
            "task_move" => id.Length > 0 && Index(row, "pos", false),
            "mission_set" => (kind is "mission" or "road") && Index(row, "mission", true),
            "mission_delete" => (kind is "" or "mission" or "name" or "road") && Index(row, "mission", true),
            _ => false
        };
    }
    public static void RequireSupported(JsonElement row)
    {
        if (!IsSupported(row)) throw new InvalidDataException("Unsupported mission row: " + Text(row, "tool") + ". No export performed.");
    }
}
