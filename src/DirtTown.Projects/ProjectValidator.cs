using System.Text.Json;
using System.Text.RegularExpressions;

namespace DirtTown.Projects;

public static class ProjectValidator
{
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase) { "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9" };
    private static bool Range(double v, double lo, double hi) => double.IsFinite(v) && v >= lo && v <= hi;
    public static IReadOnlyList<ProjectIssue> Validate(MapProject p, bool discFallback = false)
    {
        var issues = new List<ProjectIssue>();
        void Error(string f, string m) => issues.Add(new(f,m,true));
        void Warn(string f, string m) => issues.Add(new(f,m,false));
        void Asset(string f, string? s, bool required) { if (string.IsNullOrWhiteSpace(s)) { if(required) Error(f,"Select a file."); } else if (!File.Exists(s)) Warn(f,"File not found: " + s); }
        if (string.IsNullOrEmpty(p.Name) || !Regex.IsMatch(p.Name, "^[a-z0-9_]+$") || Reserved.Contains(p.Name)) Error("name","Invalid map name.");
        if (p.Size is not (128 or 256 or 512 or 1024)) Error("size","Unsupported world size.");
        if (!double.IsFinite(p.Low) || !double.IsFinite(p.High) || p.High <= p.Low) Error("height","High must exceed Low.");
        if (p.Rotation is not (0 or 90 or 180 or 270)) Error("rotation","Invalid rotation.");
        Asset("image",p.Image,true);
        if(p.SiteMaterials is { } palette){
            if(palette.Any(string.IsNullOrWhiteSpace)||palette.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=palette.Count) Error("site_materials","Expected distinct nonempty material IDs.");
            var effective=SitePalette.Complete(palette);
            if(effective.Count>SitePalette.Limit) Error("site_materials",$"Palette requires {effective.Count} slots including protected materials; maximum is 16. Remove optional materials.");
            var required=p.Layers.Select(x=>x.Material).Concat(p.Geology.Where(x=>x.Enabled).Select(x=>x.Material)).Concat(p.Masks.Where(x=>x.Enabled&&x.Kind=="paint").Select(x=>x.Material)).Distinct(StringComparer.Ordinal);
            foreach(var name in required)if(!effective.Contains(name,StringComparer.Ordinal))Error("site_materials","Missing terrain material: "+name);
        }
        if (p.Layers.Count == 0) Error("layers","At least one base layer is required.");
        for (int i=0;i<p.Layers.Count;i++) { var l=p.Layers[i]; if (string.IsNullOrWhiteSpace(l.Material) || !double.IsFinite(l.Thickness) || l.Thickness<=0 || !double.IsFinite(l.Density) || l.Density<=0 || !Range(l.Moisture,0,1)) Error($"layers[{i}]","Invalid base layer."); }
        if (p.BrushStrategy is not ("disc" or "hybrid")) Error("brush_strategy","Unknown brush strategy.");
        if(p.BrushEngine is not ("legacy" or "texture")) Error("brush_engine","Unknown engine.");
        if(!discFallback && p.BrushEngine=="texture") {
            if(p.BrushFalloff is not (1 or 2)||!Range(p.BrushOffThreshold,.001,1)||!Range(p.BrushEffectiveThreshold,.001,1)||!Range(p.DiskCoverageFactor,.25,1)||!Range(p.BrushTextureRadius,.25,40)) Error("brush_engine","Invalid texture model settings.");
            if(p.BrushStrategy=="hybrid"||p.GeoHybrid) Asset("original_brush_catalog",p.OriginalBrushCatalog,true);
        }
        if (!discFallback && p.BrushEngine=="legacy" && (p.BrushStrategy == "hybrid" || p.GeoHybrid)) Asset("brush_catalog",p.BrushCatalog,false);
        if (p.ExperimentalTransforms) Warn("experimental_transforms","Experimental transforms are not implemented yet.");
        for(int i=0;i<p.Masks.Count;i++)
        {
            var m=p.Masks[i]; string f=$"masks[{i}]";
            if (m.SourceMode != "gray") Warn(f+".source_mode","RGB/palette/channel mapping is unsupported; settings preserved, convert to grayscale before export.");
            if (!m.Enabled) continue;
            Asset(f+".image",m.Image,true);
            if (m.Kind is not ("paint" or "vegetation" or "tree_brush") || !Range(m.Threshold,0,1) || !Range(m.Thickness,double.Epsilon,10) || !Range(m.MinRadius,0.25,40) || !Range(m.MaxRadius,m.MinRadius,40)) Error(f,"Invalid mask parameters.");
            if (m.Kind != "paint") Warn(f+".kind","Vegetation/tree export is not implemented yet.");
            if (m.Kind == "paint" && string.IsNullOrWhiteSpace(m.Material)) Error(f+".material","Material is required.");
            if (m.Mode is not ("precise" or "organic") || !Range(m.Coverage,0,1) || !Range(m.Strength,0,1) || m.Seed<0 || !Range(m.SlopeMin,0,90) || !Range(m.SlopeMax,m.SlopeMin,90) || m.Curve is not ("any" or "ridge" or "valley")) Error(f,"Invalid distribution or terrain filter.");
            if (m.Hardness is double h && !Range(h,0,1) || m.Density is double d && (!double.IsFinite(d)||d<=0) || m.Front is double fr && (!double.IsFinite(fr)||fr<0)) Error(f,"Invalid optional brush parameter.");
            if (m.HeightMin.HasValue != m.HeightMax.HasValue || m.HeightMin is double lo && m.HeightMax is double hi && (!double.IsFinite(lo)||!double.IsFinite(hi)||lo>hi)) Error(f,"Invalid height filter.");
        }
        if (!Range(p.GeoStep,0.05,10) || !Range(p.GeoMinRadius,0.25,40) || !Range(p.GeoMaxRadius,p.GeoMinRadius,40) || p.GeoStampBudget is <1000 or >5000000) Error("geology","Invalid geology settings.");
        if (p.GeoSampleStep is not (0 or .25 or .5 or 1 or 2) || p.GeoMaxDepthLevels is <0 or >2000 || !Range(p.GeoDepthTolerance,0,10) || !Range(p.GeoRadiusFirstMin,0,40) || !Range(p.GeoRadiusFirstGain,0,1)) Error("geology.adaptive","Invalid adaptive geology settings.");
        if(p.GeoRadiusFirstMin>p.GeoMaxRadius) Error("geology.geo_radius_first_min","Must not exceed maximum geology radius.");
        if(p.GeoSampleStep>0 && p.GeoMinRadius*(!discFallback && p.BrushEngine=="texture"?p.DiskCoverageFactor:1)<p.GeoSampleStep/Math.Sqrt(2)) Warn("geology.geo_sample_step","The smallest effective brush is smaller than the half-diagonal of a sample cell. Coarse coverage may overestimate real coverage.");
        var active=p.Geology.Where(g=>g.Enabled).ToArray();
        for(int i=0;i<active.Length;i++) { var g=active[i]; string f=$"geology.enabled[{i}]"; if (string.IsNullOrWhiteSpace(g.Material) || g.Mode is not ("constant" or "thickness_map" or "depth_map" or "boundary" or "bedrock") || !double.IsFinite(g.Low) || !double.IsFinite(g.High) || g.High<g.Low || (g.Mode!="boundary" && g.Low<0)) Error(f,"Invalid geological layer."); if(g.Mode is "thickness_map" or "depth_map" or "boundary") Asset(f+".image",g.Image,true); if(g.Mode=="bedrock" && i!=active.Length-1) Error(f,"Bedrock must be deepest enabled layer."); }
        for(int i=0;i<active.Length;i++) {var g=active[i];string f=$"geology.enabled[{i}]";
            if(!Range(g.MaskThreshold,0,1)||!Range(g.SmoothRadius,0,64)||!Range(g.MinFeatureArea,0,1000000)||!Range(g.MinThickness,0,10000)) Error(f,"Invalid thickness-map preprocessing settings.");
            if(g.Mode!="thickness_map"&&(g.MaskThreshold!=0||g.SmoothRadius!=0||g.MinFeatureArea!=0||g.MinThickness!=0)) Warn(f,"Threshold, smoothing, feature area and minimum thickness apply only to thickness_map; other depth modes are not modified.");
        }
        if (p.BatchSize is <1 or >65536) Error("batch_size","Expected 1–65536.");
        foreach(var key in new[]{"avatar","large_loader","dozer"}) if(!p.Spawns.TryGetValue(key,out var a)||a is null||a.Length!=3||!Range(a[0],0,1)||!Range(a[1],0,1)||!double.IsFinite(a[2])) Error("spawns."+key,"Invalid spawn position.");
        foreach(var m in p.Missions) if(!MissionRows.IsSupported(m)) Warn("missions","Unsupported mission row preserved; edit or remove it before export.");
        return issues;
    }
}
