namespace DirtTown.Projects;

// Baseline IDs known to Toolkit; not an enumeration of installed game mods.
public static class GameDataRegistry
{
    public static IReadOnlyList<string> StandardMaterials { get; } = Array.AsReadOnly(new[] {"sand","gravel","clay","asphalt","ice","snow","rock","roadmix","concrete","duff","topsoil","moraine","dirt","quartz","quartz_gravel","rusty_ore","rusty_ore_2","blue_ore_2"});
}
