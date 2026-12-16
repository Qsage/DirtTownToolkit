namespace DirtTown.Imaging;
public enum Interpolation { Nearest, Bilinear }
public static class ImageTransforms
{
    // Python convention: clockwise rotation, then X/Z flips.
    public static ImageBuffer Orient(ImageBuffer image,int rotation=0,bool flipX=false,bool flipZ=false,CancellationToken ct=default)
    {
        if(rotation%90!=0)throw new ArgumentException("Rotation must be a multiple of 90");
        int r=(rotation%360+360)%360, w=r is 90 or 270?image.Height:image.Width, h=r is 90 or 270?image.Width:image.Height, c=image.Channels;
        var dst=new ushort[image.Samples.Length];
        Parallel.For(0,h,new ParallelOptions{CancellationToken=ct},z=>{for(int x=0;x<w;x++){
            int u=flipX?w-1-x:x,v=flipZ?h-1-z:z;
            (int sx,int sz)=r switch {0=>(u,v),90=>(v,image.Height-1-u),180=>(image.Width-1-u,image.Height-1-v),270=>(image.Width-1-v,u),_=>throw new ArgumentException()};
            Array.Copy(image.Samples,(sz*image.Width+sx)*c,dst,(z*w+x)*c,c);
        }});
        return new(w,h,image.Bits,c,dst);
    }
    // Separable triangle filter with widened support for downsampling (Pillow-style bilinear).
    public static float[] Resize(float[] src,int sw,int sh,int dw,int dh,Interpolation mode=Interpolation.Bilinear,CancellationToken ct=default)
    {
        if(sw<=0||sh<=0||dw<=0||dh<=0||src.Length!=checked(sw*sh))throw new ArgumentException("Invalid raster dimensions");
        if(sw==dw&&sh==dh)return (float[])src.Clone();
        var options=new ParallelOptions{CancellationToken=ct}; var dst=new float[checked(dw*dh)];
        if(mode==Interpolation.Nearest){Parallel.For(0,dh,options,y=>{int sy=Math.Min(sh-1,(int)((y+.5)*sh/dh));for(int x=0;x<dw;x++)dst[y*dw+x]=src[sy*sw+Math.Min(sw-1,(int)((x+.5)*sw/dw))];});return dst;}
        if(mode!=Interpolation.Bilinear)throw new ArgumentOutOfRangeException(nameof(mode));
        var wx=Weights(sw,dw);var wy=Weights(sh,dh);var temp=new float[checked(dw*sh)];
        Parallel.For(0,sh,options,y=>{for(int x=0;x<dw;x++){double sum=0;var k=wx[x];for(int i=0;i<k.Values.Length;i++)sum+=src[y*sw+k.Start+i]*k.Values[i];temp[y*dw+x]=(float)sum;}});
        Parallel.For(0,dh,options,y=>{var k=wy[y];for(int x=0;x<dw;x++){double sum=0;for(int i=0;i<k.Values.Length;i++)sum+=temp[(k.Start+i)*dw+x]*k.Values[i];dst[y*dw+x]=(float)sum;}});
        return dst;
    }
    readonly record struct Kernel(int Start,double[] Values);
    static Kernel[] Weights(int input,int output){var result=new Kernel[output];double scale=(double)input/output,support=Math.Max(1,scale);for(int i=0;i<output;i++){double center=(i+.5)*scale-.5;int a=Math.Max(0,(int)Math.Ceiling(center-support)),b=Math.Min(input-1,(int)Math.Floor(center+support));var values=new double[b-a+1];double total=0;for(int j=a;j<=b;j++){double v=Math.Max(0,1-Math.Abs(j-center)/support);values[j-a]=v;total+=v;}for(int j=0;j<values.Length;j++)values[j]/=total;result[i]=new(a,values);}return result;}
}
