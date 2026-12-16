namespace DirtTown.Projects;

// Presets are explicit edits to existing settings, not a new project schema.
public sealed record GeologyMaskPreset(double Threshold, double Smoothing, double FeatureArea, double MinThickness)
{
    public static GeologyMaskPreset Capture(GeologyLayer layer) => new(layer.MaskThreshold, layer.SmoothRadius, layer.MinFeatureArea, layer.MinThickness);
    public void Validate()
    {
        if (!Valid(Threshold, 1) || !Valid(Smoothing, 64) || !Valid(FeatureArea, 1000000) || !Valid(MinThickness, 10000))
            throw new ArgumentException("Invalid geology mask preset values.");
    }
    private static bool Valid(double n, double max) => double.IsFinite(n) && n >= 0 && n <= max;
    public void Apply(GeologyLayer layer)
    {
        Validate();
        if (layer.Mode != "thickness_map") throw new InvalidOperationException("Mask presets apply only to thickness_map layers.");
        layer.MaskThreshold = Threshold; layer.SmoothRadius = Smoothing; layer.MinFeatureArea = FeatureArea; layer.MinThickness = MinThickness;
    }
}

public sealed record GeologyGenerationPreset(double SampleStep, double DepthStep, double MinRadius, double MaxRadius, double RadiusFirstMin, double RadiusFirstGain, int MaxDepthLevels, double Underfill, bool RadiusFirst, bool Hybrid)
{
    public static GeologyGenerationPreset Capture(MapProject p) => new(p.GeoSampleStep,p.GeoStep,p.GeoMinRadius,p.GeoMaxRadius,p.GeoRadiusFirstMin,p.GeoRadiusFirstGain,p.GeoMaxDepthLevels,p.GeoDepthTolerance,p.RadiusFirst,p.GeoHybrid);
    private static bool Range(double n,double lo,double hi)=>double.IsFinite(n)&&n>=lo&&n<=hi;
    public void Validate()
    {
        if(SampleStep is not (0 or .25 or .5 or 1 or 2) || !Range(DepthStep,.05,10) || !Range(MinRadius,.25,40) || !Range(MaxRadius,MinRadius,40) || !Range(RadiusFirstMin,0,MaxRadius) || !Range(RadiusFirstGain,0,1) || MaxDepthLevels is <0 or >2000 || !Range(Underfill,0,10))
            throw new ArgumentException("Invalid geology generation preset values.");
    }
    public void Apply(MapProject p)
    {
        Validate();
        p.GeoSampleStep=SampleStep;p.GeoStep=DepthStep;p.GeoMinRadius=MinRadius;p.GeoMaxRadius=MaxRadius;p.GeoRadiusFirstMin=RadiusFirstMin;p.GeoRadiusFirstGain=RadiusFirstGain;p.GeoMaxDepthLevels=MaxDepthLevels;p.GeoDepthTolerance=Underfill;p.RadiusFirst=RadiusFirst;p.GeoHybrid=Hybrid;
    }
}

public static class GeologyPresets
{
    public static IReadOnlyDictionary<string,GeologyMaskPreset> Masks { get; } = new System.Collections.ObjectModel.ReadOnlyDictionary<string,GeologyMaskPreset>(new Dictionary<string,GeologyMaskPreset> {
        ["Unfiltered"] = new(0,0,0,0),
        ["High detail"] = new(.05,.5,.5,.1),
        ["Balanced"] = new(.15,1,2,.25),
        ["Complex / noisy"] = new(.20,1.5,3,.25),
        ["Fast"] = new(.25,2,4,.5)
    });
    public static IReadOnlyDictionary<string,GeologyGenerationPreset> Generation { get; } = new System.Collections.ObjectModel.ReadOnlyDictionary<string,GeologyGenerationPreset>(new Dictionary<string,GeologyGenerationPreset> {
        ["High detail"] = new(.25,.25,.5,20,2.5,.15,0,0,true,true),
        ["Balanced"] = new(.5,.25,1,20,2.5,.15,8,.1,true,true),
        ["Complex / noisy"] = new(.5,.5,1,20,2.5,.20,12,.1,true,true),
        ["Fast"] = new(1,.5,2,20,5,.25,8,.2,true,true)
    });
}
