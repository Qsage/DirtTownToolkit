using DirtTown.Generation;
using DirtTown.Projects;
namespace DirtTown.Export;

public sealed record StampGroup(string Name,int Stamps);
public sealed record ExportStatistics(int Budget,int Stamps,int Batches,int RecipeOperations,long TomlBytes,long ResourceBytes,
    IReadOnlyList<StampGroup> Materials,IReadOnlyList<StampGroup> Radii,IReadOnlyList<string> WorkshopWarnings)
{
    public string WorkingGrid { get; init; } = "";
    public double BudgetPercent => Budget > 0 ? 100.0 * Stamps / Budget : 0;
    public static ExportStatistics Build(MapProject p,GenerationResult r,long tomlBytes,long resourceBytes)
    {
        var materials=r.Batches.GroupBy(b=>b.Style.Material).Select(g=>new StampGroup(g.Key,g.Sum(b=>b.Points.Count))).OrderByDescending(g=>g.Stamps).ToArray();
        var radii=r.Batches.GroupBy(b=>b.Style.Radius).OrderByDescending(g=>g.Key).Select(g=>new StampGroup(g.Key.ToString("G",System.Globalization.CultureInfo.InvariantCulture)+" m",g.Sum(b=>b.Points.Count))).ToArray();
        var warnings=new List<string>();
        // Community-documented publication checks; not an official engine validator.
        if(tomlBytes>16L*1024*1024)warnings.Add("TOML exceeds 16 MiB.");
        if(resourceBytes>32L*1024*1024)warnings.Add("Referenced PNG exceeds 32 MiB.");
        if(r.Heightmap.Width>4097||r.Heightmap.Height>4097)warnings.Add("PNG dimension exceeds 4097 pixels.");
        if(p.Cells<256||p.Cells>4096||p.Cells%32!=0)warnings.Add("Grid outside 256–4096 cells or not divisible by 32.");
        if(p.Size>1024)warnings.Add("Site extent exceeds 1024 m.");
        return new(p.GeoStampBudget,r.StampCount,r.Batches.Count,checked(4+r.Batches.Count+p.Missions.Count),tomlBytes,resourceBytes,materials,radii,warnings){WorkingGrid=DescribeGrid(p)};
    }
    private static string DescribeGrid(MapProject p)
    {
        int layers=p.Geology.Count(g=>g.Enabled), masks=p.Masks.Count(m=>m.Enabled);
        int n=layers>0&&masks==0?MapGenerator.GetGeologyGridSize(p):MapGenerator.GetSurfaceGridSize(p);
        int gn=MapGenerator.GetGeologyGridSize(p);
        double primary=8.0*n*n/1048576.0;
        double targets=4.0*gn*gn*layers/1048576.0;
        return $"Primary grid: {n} × {n}\nGeology grid: {gn} × {gn}\nSurface + label arrays: {primary:F1} MiB\nGeology target arrays: {targets:F1} MiB\nPartial array sizes only; excludes image decoding, solver scratch space, brushes and other allocations.";
    }
    public string Format()=> $"Brush stamps: {Stamps:N0} / {Budget:N0} ({BudgetPercent:F2}%)\nRemaining budget: {Budget-Stamps:N0}\nPaint batches: {Batches:N0}\nRecipe operations: {RecipeOperations:N0}\nTOML: {TomlBytes/1048576.0:F2} MiB ({TomlBytes:N0} bytes)\nReferenced PNG: {ResourceBytes/1048576.0:F2} MiB\n\nStamps by material:\n"+string.Join("\n",Materials.Select(g=>$"  {g.Name}: {g.Stamps:N0}"))+"\nStamps by radius:\n"+string.Join("\n",Radii.Select(g=>$"  {g.Name}: {g.Stamps:N0}"))+"\n\nWorking grids:\n"+WorkingGrid+"\n\nWorkshop preflight (community limits; not certification):\n"+(WorkshopWarnings.Count==0?"No issues in checked size/grid limits.":string.Join("\n",WorkshopWarnings));
}
