using System.Numerics;
using System.Collections.Concurrent;
namespace DirtTown.Core;
public sealed record MeasuredBrush(string Name,bool[] Mask,int Size,double Radius,double Extent,double Yaw,TextureBrushProfile? Texture=null,bool Taper=false,int Falloff=2,double OffThreshold=.5,double EffectiveThreshold=.8);
public sealed class HybridEngine(IReadOnlyList<MeasuredBrush> library,double diskCoverageFactor=1)
{
    private readonly ConcurrentDictionary<(MeasuredBrush,double,bool), (int X,int Z)[]> cache=new();
    private (int X,int Z)[] Foot(MeasuredBrush b,double step,bool effective=false)=>cache.GetOrAdd((b,step,effective), key=>{
        int k=(int)Math.Ceiling(b.Extent*b.Radius/step*Math.Sqrt(2));var points=new List<(int,int)>();
        for(int z=-k;z<=k;z++)for(int x=-k;x<=k;x++){
            if(b.Texture is not null){double i=b.Texture.Sample(x*step/b.Radius/b.Extent,z*step/b.Radius/b.Extent);if(effective?TextureBrushProfile.DepthFraction(i,b.Taper,b.Falloff,b.OffThreshold)>=b.EffectiveThreshold:i>0)points.Add((x,z));continue;}
            double u=(x*step/b.Radius/b.Extent+1)*b.Size/2-.5,v=(z*step/b.Radius/b.Extent+1)*b.Size/2-.5;
            if(u<0||v<0||u>b.Size-1||v>b.Size-1)continue;
            if(b.Mask[(int)Math.Floor(v+.5)*b.Size+(int)Math.Floor(u+.5)])points.Add((x,z));
        }return points.ToArray();});
    private static int Pow2(int n){int p=1;while(p<n)p=checked(p*2);return p;}
    private static void Fft(Complex[] a,bool inverse){int n=a.Length;for(int i=1,j=0;i<n;i++){int bit=n>>1;for(; (j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j)(a[i],a[j])=(a[j],a[i]);}for(int len=2;len<=n;len*=2){var root=Complex.FromPolarCoordinates(1,(inverse?2:-2)*Math.PI/len);for(int i=0;i<n;i+=len){Complex w=Complex.One;for(int j=0;j<len/2;j++){var u=a[i+j];var v=a[i+j+len/2]*w;a[i+j]=u+v;a[i+j+len/2]=u-v;w*=root;}}}if(inverse)for(int i=0;i<n;i++)a[i]/=n;}
    private static void Transform(Complex[] a,int w,int h,bool inverse,CancellationToken ct){var opt=new ParallelOptions{CancellationToken=ct};Parallel.For(0,h,opt,z=>{var line=new Complex[w];Array.Copy(a,z*w,line,0,w);Fft(line,inverse);Array.Copy(line,0,a,z*w,w);});Parallel.For(0,w,opt,x=>{var line=new Complex[h];for(int z=0;z<h;z++)line[z]=a[z*w+x];Fft(line,inverse);for(int z=0;z<h;z++)a[z*w+x]=line[z];});}
    public DiscResult Generate(bool[] mask,int w,int h,double step,double min,double max,int budget,CancellationToken ct=default,bool[]? initial=null,bool geology=false){
        if(mask.Length!=checked(w*h)||initial is not null&&initial.Length!=mask.Length)throw new ArgumentException("Invalid raster");
        var covered=initial is null?new bool[mask.Length]:(bool[])initial.Clone();var result=new List<Disc>();int remaining=0;for(int i=0;i<mask.Length;i++)if(mask[i]&&!covered[i])remaining++;
        int factor=Math.Max(1,(int)Math.Ceiling(Math.Max(w,h)/256.0)),cw=(w+factor-1)/factor,ch=(h+factor-1)/factor;
        var variants=library.Where(b=>b.Radius>=min&&b.Radius<=max).Select(b=>(Brush:b,Small:Foot(b,step*factor))).Where(b=>b.Small.Length>=4).OrderByDescending(b=>b.Small.Length).ToArray();
        if(remaining>0&&variants.Length>0){int pad=variants.Max(v=>v.Small.Max(p=>Math.Max(Math.Abs(p.X),Math.Abs(p.Z))));int fw=Pow2(cw+2*pad),fh=Pow2(ch+2*pad);var spectrum=new Complex[checked(fw*fh)];for(int z=0;z<ch;z++)for(int x=0;x<cw;x++)if(mask[z*factor*w+x*factor])spectrum[z*fw+x]=Complex.One;Transform(spectrum,fw,fh,false,ct);
        foreach(var v in variants){ct.ThrowIfCancellationRequested();var b=v.Brush;var support=Foot(b,step);var fine=Foot(b,step,true);if(fine.Length<4||remaining<Math.Max(4,.3*fine.Length))continue;var corr=new Complex[spectrum.Length];foreach(var p in v.Small)corr[((-p.Z+fh)%fh)*fw+(-p.X+fw)%fw]=Complex.One;Transform(corr,fw,fh,false,ct);for(int i=0;i<corr.Length;i++)corr[i]*=spectrum[i];Transform(corr,fw,fh,true,ct);
            var candidates=new List<(int X,int Z)>();for(int z=0;z<ch;z++)for(int x=0;x<cw;x++)if(corr[z*fw+x].Real>=v.Small.Length-.5)candidates.Add((x*factor,z*factor));int stride=Math.Max(1,(candidates.Count+8191)/8192);
            for(int j=0;j<candidates.Count;j+=stride){if((j&255)==0)ct.ThrowIfCancellationRequested();var (x,z)=candidates[j];int gain=0;bool valid=true;foreach(var p in support){int xx=x+p.X,zz=z+p.Z;if(xx<0||xx>=w||zz<0||zz>=h||!mask[zz*w+xx]){valid=false;break;}}if(valid)foreach(var p in fine)if(!covered[(z+p.Z)*w+x+p.X])gain++;if(!valid||gain<Math.Max(4,.3*fine.Length))continue;if(result.Count>=budget)throw new InvalidOperationException($"Stamp budget exceeded | phase=Hybrid FFT; local stamps={result.Count}/{budget}; remaining={remaining}; brush={b.Name}; radius={b.Radius:G6} m");foreach(var p in fine)covered[(z+p.Z)*w+x+p.X]=true;remaining-=gain;result.Add(new(x,z,b.Radius,0,b.Name,b.Yaw));}
        }}
        DiscResult discs;try{discs=DiscEngine.Generate(mask,w,h,step,min,max,budget-result.Count,ct,geology,covered,diskCoverageFactor);}catch(InvalidOperationException ex){throw new InvalidOperationException($"Hybrid stamps before disc fallback={result.Count}/{budget} | {ex.Message}",ex);}result.AddRange(discs.Stamps);return new(result,discs.Covered);
    }
}
