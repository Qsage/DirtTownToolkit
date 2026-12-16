namespace DirtTown.Projects;

// Approximate preview colors, not game material definitions.
public static class MaterialPreviewColors
{
    public static (byte R, byte G, byte B) Get(string name) => name.ToLowerInvariant() switch
    {
        "sand" => (213,181,114), "rock" => (112,115,125), "gravel" => (156,150,137),
        "quartz" or "quartz_gravel" => (224,221,210), "rusty_ore" or "rusty_ore_2" => (167,90,54),
        "clay" => (115,119,150), "moraine" => (126,125,108), "topsoil" => (91,74,55),
        "duff" => (97,83,49), "asphalt" => (55,58,63), "roadmix" => (135,130,119),
        "concrete" => (185,183,176), "ice" => (150,205,225), "snow" => (238,242,248),
        "blue_ore_2" => (77,124,167), _ => (146,111,75)
    };
}
