namespace DirtTown.Imaging;
public static class MaskProcessor
{
    public static float[] Sample(ImageBuffer image,int width,int height,Channel channel=Channel.Gray,int rotation=0,bool flipX=false,bool flipZ=false,bool invert=false,Interpolation interpolation=Interpolation.Bilinear,CancellationToken ct=default)
    {
        var oriented=rotation==0&&!flipX&&!flipZ?image:ImageTransforms.Orient(image,rotation,flipX,flipZ,ct);
        var raw=oriented.Extract(channel,ct);
        var result=ImageTransforms.Resize(raw,oriented.Width,oriented.Height,width,height,interpolation,ct);
        if(invert)Parallel.For(0,result.Length,new ParallelOptions{CancellationToken=ct},i=>result[i]=1-result[i]);return result;
    }
    public static bool[] Threshold(float[] samples,float threshold,CancellationToken ct=default)
    {
        if(!float.IsFinite(threshold)||threshold<0||threshold>1)throw new ArgumentOutOfRangeException(nameof(threshold));
        var mask=new bool[samples.Length];Parallel.For(0,samples.Length,new ParallelOptions{CancellationToken=ct},i=>mask[i]=samples[i]>=threshold);return mask;
    }
    public static float[] SmoothEdge(float[] samples,float low,float high,CancellationToken ct=default)
    {
        if(!float.IsFinite(low)||!float.IsFinite(high)||low<0||high>1||low>=high)throw new ArgumentException("Invalid transition interval");
        var result=new float[samples.Length];Parallel.For(0,samples.Length,new ParallelOptions{CancellationToken=ct},i=>{float t=Math.Clamp((samples[i]-low)/(high-low),0,1);result[i]=t*t*(3-2*t);});return result;
    }
}
public static class Heightmap
{
    public static float[] Sample(ImageBuffer image,int width,int height,double low,double high,int rotation=0,bool flipX=false,bool flipZ=false,CancellationToken ct=default)
    {
        if(image.Channels!=1||image.Width<2||image.Height<2)throw new ArgumentException("Heightmap must be grayscale 8/16-bit");
        if(!double.IsFinite(low)||!double.IsFinite(high)||high<low)throw new ArgumentException("Invalid height range");
        var data=MaskProcessor.Sample(image,width,height,rotation:rotation,flipX:flipX,flipZ:flipZ,ct:ct);
        Parallel.For(0,data.Length,new ParallelOptions{CancellationToken=ct},i=>data[i]=(float)(low+data[i]*(high-low)));return data;
    }
}
public readonly record struct CoordinateMapper
{
    public int Width{get;} public int Height{get;} public double SizeX{get;} public double SizeZ{get;}
    public CoordinateMapper(int width,int height,double sizeX,double sizeZ){if(width<=0||height<=0||!double.IsFinite(sizeX)||!double.IsFinite(sizeZ)||sizeX<=0||sizeZ<=0)throw new ArgumentException("Invalid grid");Width=width;Height=height;SizeX=sizeX;SizeZ=sizeZ;}
    public (double X,double Z) PixelToWorld(int x,int z){if(x<0||x>=Width||z<0||z>=Height)throw new ArgumentOutOfRangeException();return ((x+.5)*SizeX/Width,(z+.5)*SizeZ/Height);}
    public (int X,int Z) WorldToPixel(double x,double z){if(!double.IsFinite(x)||!double.IsFinite(z)||x<0||z<0||x>=SizeX||z>=SizeZ)throw new ArgumentOutOfRangeException();return (Math.Min(Width-1,(int)(x*Width/SizeX)),Math.Min(Height-1,(int)(z*Height/SizeZ)));}
}
