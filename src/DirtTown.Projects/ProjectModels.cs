using System.Text.Json;
using System.Text.Json.Serialization;

namespace DirtTown.Projects;

public abstract class Extensible
{
    [JsonExtensionData] public Dictionary<string, JsonElement> Extra { get; set; } = new();
}

public sealed class BaseLayer : Extensible
{
    [JsonPropertyName("material")] public string Material { get; set; } = "dirt";
    [JsonPropertyName("thickness")] public double Thickness { get; set; } = 5.0;
    [JsonPropertyName("density")] public double Density { get; set; } = 1.0;
    [JsonPropertyName("moisture")] public double Moisture { get; set; } = 0.0;
}

public sealed class MaterialMask : Extensible
{
    [JsonPropertyName("material")] public string Material { get; set; } = "rock";
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    [JsonPropertyName("threshold")] public double Threshold { get; set; } = 0.5;
    [JsonPropertyName("thickness")] public double Thickness { get; set; } = 0.15;
    [JsonPropertyName("min_radius")] public double MinRadius { get; set; } = 1.0;
    [JsonPropertyName("max_radius")] public double MaxRadius { get; set; } = 20.0;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "paint";
    [JsonPropertyName("kinds")] public List<string> Kinds { get; set; } = new();
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("hardness")] public double? Hardness { get; set; } = null;
    [JsonPropertyName("taper")] public bool Taper { get; set; } = false;
    [JsonPropertyName("bedrock")] public bool Bedrock { get; set; } = false;
    [JsonPropertyName("density")] public double? Density { get; set; } = null;
    [JsonPropertyName("front")] public double? Front { get; set; } = null;
    [JsonPropertyName("height_min")] public double? HeightMin { get; set; } = null;
    [JsonPropertyName("height_max")] public double? HeightMax { get; set; } = null;
    [JsonPropertyName("slope_min")] public double SlopeMin { get; set; } = 0.0;
    [JsonPropertyName("slope_max")] public double SlopeMax { get; set; } = 90.0;
    [JsonPropertyName("curve")] public string Curve { get; set; } = "any";
    [JsonPropertyName("mode")] public string Mode { get; set; } = "precise";
    [JsonPropertyName("coverage")] public double Coverage { get; set; } = 1.0;
    [JsonPropertyName("strength")] public double Strength { get; set; } = 0.5;
    [JsonPropertyName("seed")] public int Seed { get; set; } = 42;
    [JsonPropertyName("exclude")] public List<string> Exclude { get; set; } = new();
    [JsonPropertyName("source_mode")] public string SourceMode { get; set; } = "gray";
    [JsonPropertyName("channel")] public string Channel { get; set; } = "R";
    [JsonPropertyName("colors")] public List<string> Colors { get; set; } = new();
    [JsonPropertyName("color_index")] public int ColorIndex { get; set; } = 0;
    [JsonPropertyName("tolerance")] public double Tolerance { get; set; } = 20.0;
}

public sealed class GeologyLayer : Extensible
{
    // These controls apply only to thickness_map (not absolute depths or elevations).
    [JsonPropertyName("mask_threshold")] public double MaskThreshold { get; set; } = 0;
    [JsonPropertyName("smooth_radius")] public double SmoothRadius { get; set; } = 0;
    [JsonPropertyName("min_feature_area")] public double MinFeatureArea { get; set; } = 0;
    [JsonPropertyName("min_thickness")] public double MinThickness { get; set; } = 0;
    [JsonPropertyName("material")] public string Material { get; set; } = "sand";
    [JsonPropertyName("mode")] public string Mode { get; set; } = "constant";
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    [JsonPropertyName("low")] public double Low { get; set; } = 0.0;
    [JsonPropertyName("high")] public double High { get; set; } = 2.0;
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
}

public sealed class MapProject : Extensible
{
    [JsonPropertyName("name")] public string Name { get; set; } = "gaea_landscape";
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    [JsonPropertyName("size")] public int Size { get; set; } = 128;
    [JsonPropertyName("low")] public double Low { get; set; } = 0.0;
    [JsonPropertyName("high")] public double High { get; set; } = 20.0;
    [JsonPropertyName("rotation")] public int Rotation { get; set; } = 0;
    [JsonPropertyName("flip_x")] public bool FlipX { get; set; } = false;
    [JsonPropertyName("flip_z")] public bool FlipZ { get; set; } = false;
    [JsonPropertyName("settle")] public bool Settle { get; set; } = false;
    [JsonPropertyName("site_materials"), JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<string>? SiteMaterials { get; set; }
    [JsonPropertyName("layers")] public List<BaseLayer> Layers { get; set; } = new() { new BaseLayer { Thickness = 30 } };
    [JsonPropertyName("masks")] public List<MaterialMask> Masks { get; set; } = new();
    [JsonPropertyName("brush_engine")] public string BrushEngine { get; set; } = "legacy";
    [JsonPropertyName("original_brush_catalog")] public string OriginalBrushCatalog { get; set; } = "";
    [JsonPropertyName("brush_falloff")] public int BrushFalloff { get; set; } = 2;
    [JsonPropertyName("brush_off_threshold")] public double BrushOffThreshold { get; set; } = .5;
    [JsonPropertyName("brush_effective_threshold")] public double BrushEffectiveThreshold { get; set; } = .1;
    [JsonPropertyName("disk_coverage_factor")] public double DiskCoverageFactor { get; set; } = .75;
    [JsonPropertyName("brush_texture_radius")] public double BrushTextureRadius { get; set; } = 16;
    [JsonPropertyName("brush_catalog")] public string BrushCatalog { get; set; } = "";
    [JsonPropertyName("brush_strategy")] public string BrushStrategy { get; set; } = "disc";
    [JsonPropertyName("experimental_transforms")] public bool ExperimentalTransforms { get; set; } = false;
    [JsonPropertyName("geology")] public List<GeologyLayer> Geology { get; set; } = new();
    [JsonPropertyName("geo_step")] public double GeoStep { get; set; } = 0.25;
    [JsonPropertyName("geo_sample_step")] public double GeoSampleStep { get; set; } = 0;
    [JsonPropertyName("geo_max_depth_levels")] public int GeoMaxDepthLevels { get; set; } = 0;
    [JsonPropertyName("geo_depth_tolerance")] public double GeoDepthTolerance { get; set; } = 0;
    [JsonPropertyName("geo_radius_first_min")] public double GeoRadiusFirstMin { get; set; } = 0;
    [JsonPropertyName("geo_radius_first_gain")] public double GeoRadiusFirstGain { get; set; } = 0.15;
    [JsonPropertyName("geo_min_radius")] public double GeoMinRadius { get; set; } = 0.5;
    [JsonPropertyName("geo_max_radius")] public double GeoMaxRadius { get; set; } = 20.0;
    [JsonPropertyName("geo_hybrid")] public bool GeoHybrid { get; set; } = false;
    [JsonPropertyName("geo_stamp_budget")] public int GeoStampBudget { get; set; } = 1000000;
    [JsonPropertyName("batch_size")] public int BatchSize { get; set; } = 1024;
    [JsonPropertyName("missions")] public List<JsonElement> Missions { get; set; } = new();
    [JsonPropertyName("radius_first")] public bool RadiusFirst { get; set; } = false;
    [JsonPropertyName("spawns")] public Dictionary<string, double[]> Spawns { get; set; } = new() { ["avatar"] = [0.5, 0.55, 0], ["large_loader"] = [0.4375, 0.5, 90], ["dozer"] = [0.5625, 0.5, 270] };
    [JsonIgnore] public double CellSize => 0.25;
    [JsonIgnore] public int Cells => checked(Size * 4);
}

public sealed class ToolkitProject : Extensible
{
    public string Format { get; set; } = "dirttown-toolkit";
    public int SchemaVersion { get; set; } = 1;
    public MapProject Map { get; set; } = new();
    public JsonElement? MaterialEditor { get; set; }
    public JsonElement? MissionEditor { get; set; }
}
