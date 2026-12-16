namespace DirtTown.Core;
// Exact separable squared Euclidean distance transform, padded by one false cell.
public static class DistanceField
{
    public static double[] ToOutside(bool[] mask,int w,int h,CancellationToken ct=default)
    {
        if(w<=0||h<=0||mask.Length!=checked(w*h)) throw new ArgumentException("Invalid dimensions");
        int pw=w+2, ph=h+2; var a=new double[checked(pw*ph)];
        Parallel.For(1,h+1,new ParallelOptions{CancellationToken=ct}, y=>{for(int x=1;x<=w;x++) a[y*pw+x]=mask[(y-1)*w+x-1]?1e20:0;});
        Parallel.For(0,ph,new ParallelOptions{CancellationToken=ct},y=>{var f=new double[pw];Array.Copy(a,y*pw,f,0,pw);var d=Transform(f);Array.Copy(d,0,a,y*pw,pw);});
        var result=new double[mask.Length];
        Parallel.For(1,w+1,new ParallelOptions{CancellationToken=ct},x=>{var f=new double[ph];for(int y=0;y<ph;y++) f[y]=a[y*pw+x];var d=Transform(f);for(int y=1;y<=h;y++)result[(y-1)*w+x-1]=d[y];});
        return result;
    }
    private static double[] Transform(double[] f) {
        int n=f.Length,k=0;var v=new int[n];var z=new double[n+1];var d=new double[n];z[0]=double.NegativeInfinity;z[1]=double.PositiveInfinity;
        for(int q=1;q<n;q++) {double s;while(true){int p=v[k];s=((f[q]+(double)q*q)-(f[p]+(double)p*p))/(2.0*(q-p));if(s>z[k]||k==0)break;k--;} k++;v[k]=q;z[k]=s;z[k+1]=double.PositiveInfinity;}
        k=0;for(int q=0;q<n;q++){while(z[k+1]<q)k++;double delta=q-v[k];d[q]=delta*delta+f[v[k]];}return d;
    }
}
