namespace DirtTown.Core;
public readonly record struct Disc(int X,int Z,double Radius,double Depth,string? Brush=null,double? Yaw=null);
public sealed record DiscResult(IReadOnlyList<Disc> Stamps,bool[] Covered);
public static class DiscEngine
{
    // Precise disc branch + gap fill. Gap fill uses exact feasible centers; tie order may differ from SciPy.
    public static DiscResult Generate(bool[] mask,int w,int h,double step,double minRadius,double maxRadius,int budget=100000,CancellationToken ct=default,bool geology=false,bool[]? initial=null,double coverageFactor=1)
    {
        if(!double.IsFinite(step)||step<=0||!double.IsFinite(minRadius)||!double.IsFinite(maxRadius)||minRadius<.25||maxRadius>40||minRadius>maxRadius||budget<0)throw new ArgumentException("Invalid brush settings");
        if(!double.IsFinite(coverageFactor)||coverageFactor<=0||coverageFactor>1)throw new ArgumentOutOfRangeException(nameof(coverageFactor));
        var covered=initial is null?new bool[mask.Length]:(bool[])initial.Clone();var result=new List<Disc>();var dist=DistanceField.ToOutside(mask,w,h,ct);
        var radii=new List<double>{maxRadius};while(radii[^1]/2>minRadius) radii.Add(radii[^1]/2);if(radii[^1]!=minRadius)radii.Add(minRadius);
        List<(int X,int Z)> Foot(double r){int k=(int)Math.Ceiling(r/step);var f=new List<(int,int)>();for(int z=-k;z<=k;z++)for(int x=-k;x<=k;x++)if(((double)x*x+(double)z*z)*step*step<=r*r)f.Add((x,z));return f;}
        string phase="Disc placement";
        void Emit(int x,int z,double r,List<(int X,int Z)> foot){if(result.Count>=budget){int wanted=0,hit=0;for(int i=0;i<mask.Length;i++)if(mask[i]){wanted++;if(covered[i])hit++;}throw new InvalidOperationException($"Stamp budget exceeded | phase={phase}; local stamps={result.Count}/{budget}; target={wanted}; covered={hit}; remaining={wanted-hit}; radius={r:G6} m; coverage factor={coverageFactor:G6}; center=({x},{z})");}foreach(var p in foot){int xx=x+p.X,zz=z+p.Z;if(xx>=0&&xx<w&&zz>=0&&zz<h)covered[zz*w+xx]=true;}result.Add(new(x,z,r,0));}
        foreach(double r in radii){var foot=Foot(r*coverageFactor);int stride=!geology&&r==minRadius?1:Math.Max(1,(int)(r/step));for(int z=0;z<h;z+=stride){ct.ThrowIfCancellationRequested();for(int x=0;x<w;x+=stride){int i=z*w+x;double d=Math.Sqrt(dist[i])*step;if(!covered[i]&&(geology?d>r+1e-9:d-step/2>=r))Emit(x,z,r,foot);}}}
        phase="Gap Fill";var minFoot=Foot(minRadius*coverageFactor);minFoot.Sort((a,b)=>{int c=((long)a.X*a.X+(long)a.Z*a.Z).CompareTo((long)b.X*b.X+(long)b.Z*b.Z);return c!=0?c:(a.Z!=b.Z?a.Z.CompareTo(b.Z):a.X.CompareTo(b.X));});
        for(int z=0;z<h;z++){ct.ThrowIfCancellationRequested();for(int x=0;x<w;x++){int i=z*w+x;if(!mask[i]||covered[i])continue;foreach(var p in minFoot){int cx=x+p.X,cz=z+p.Z;if(cx<0||cx>=w||cz<0||cz>=h||Math.Sqrt(dist[cz*w+cx])*step<=minRadius+1e-9)continue;Emit(cx,cz,minRadius,minFoot);break;}}}
        return new(result,covered);
    }
}
