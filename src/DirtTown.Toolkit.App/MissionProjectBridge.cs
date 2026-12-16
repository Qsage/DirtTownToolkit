using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DirtTown.Imaging;
using DirtTown.Projects;
using DirtTown.Generation;
namespace DirtTown.Toolkit.App;
internal static class MissionProjectBridge
{
    public const int Resolution=256;
    // Same row-major X/Z image for generator top view and project mission editor.
    public static BitmapSource FromHeights(float[] heights,MapProject map)
    {
        double range=Math.Max(1e-9,map.High-map.Low);
        var data=new byte[Resolution*Resolution];
        for(int i=0;i<data.Length;i++)data[i]=(byte)Math.Clamp((heights[i]-map.Low)/range*255,0,255);
        var image=BitmapSource.Create(Resolution,Resolution,96,96,PixelFormats.Gray8,null,data,Resolution);image.Freeze();return image;
    }
    public static BitmapSource? Preview(MapProject map, CancellationToken ct=default)
    {
        if(string.IsNullOrWhiteSpace(map.Image)||!File.Exists(map.Image))return null;
        var source=PngDecoder.Load(map.Image,ct); int n=Resolution;
        var h=Heightmap.Sample(source,n,n,map.Low,map.High,map.Rotation,map.FlipX,map.FlipZ,ct);
        var targets=new List<(string Material,float[] Depth)>();
        if(map.Geology.Any(g=>g.Enabled)){
            int gn=MapGenerator.GetGeologyGridSize(map);
            var gh=gn==n?h:Heightmap.Sample(source,gn,gn,map.Low,map.High,map.Rotation,map.FlipX,map.FlipZ,ct);
            foreach(var g in MapGenerator.BuildGeologyTargets(map,gh,gn,ct)){
                var d=ImageTransforms.Resize(g.Target,gn,gn,n,n,Interpolation.Nearest,ct);
                targets.Add((g.Material,d));
            }
        }
        return FromTargets(map,h,targets,ct);
    }
    public static BitmapSource FromTargets(MapProject map,float[] h,IEnumerable<(string Material,float[] Depth)> targets,CancellationToken ct=default)
    {
        int n=Resolution;var colors=Enumerable.Repeat(MapPreviewWindow.MaterialColor(map.Layers.LastOrDefault()?.Material??"dirt",map),n*n).ToArray();
        foreach(var g in targets.Reverse()){ct.ThrowIfCancellationRequested();var color=MapPreviewWindow.MaterialColor(g.Material,map);for(int i=0;i<colors.Length;i++)if(g.Depth[i]>0)colors[i]=color;}
        foreach(var m in map.Masks.Where(x=>x.Enabled&&x.SourceMode=="gray"&&x.Kind=="paint")){
            var mask=MaskProcessor.Sample(PngDecoder.Load(m.Image,ct),n,n,rotation:map.Rotation,flipX:map.FlipX,flipZ:map.FlipZ,ct:ct);var color=MapPreviewWindow.MaterialColor(m.Material,map);
            for(int z=0;z<n;z++){ct.ThrowIfCancellationRequested();for(int x=0;x<n;x++){
                int i=z*n+x;if(mask[i]<m.Threshold)continue;
                if(m.HeightMin is double lo&&h[i]<lo || m.HeightMax is double hi&&h[i]>hi)continue;
                int x0=Math.Max(0,x-1),x1=Math.Min(n-1,x+1),z0=Math.Max(0,z-1),z1=Math.Min(n-1,z+1);
                double step=(double)map.Size/n,dx=(h[z*n+x1]-h[z*n+x0])/((x1-x0)*step),dz=(h[z1*n+x]-h[z0*n+x])/((z1-z0)*step);
                double slope=Math.Atan(Math.Sqrt(dx*dx+dz*dz))*180/Math.PI;
                if(slope<m.SlopeMin||slope>m.SlopeMax)continue;
                colors[i]=color;
            }}
        }
        var pixels=new byte[n*n*4];for(int i=0;i<colors.Length;i++){pixels[4*i]=colors[i].B;pixels[4*i+1]=colors[i].G;pixels[4*i+2]=colors[i].R;pixels[4*i+3]=255;}
        var bitmap=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);bitmap.Freeze();return bitmap;
    }
}
