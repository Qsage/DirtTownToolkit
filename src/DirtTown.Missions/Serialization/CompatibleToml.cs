using Tomlyn;
using Tomlyn.Model;
namespace Editor.Core.Serialization;

// The Toolkit and editor share one Tomlyn 0.19 assembly. Keep parsing at one boundary.
public static class CompatibleToml
{
    public static TomlTable Parse(string text)
    {
        try { return Toml.ToModel(text); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { throw new InvalidDataException("Invalid or unsupported TOML: " + ex.Message, ex); }
    }
}
