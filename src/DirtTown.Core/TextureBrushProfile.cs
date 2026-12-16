namespace DirtTown.Core;

// Experimental response model. Texture coordinates: X right, Z down.
public sealed record TextureBrushProfile(string Name, float[] Intensity, int Size)
{
    public double Sample(double x, double z)
    {
        double u=(x+1)*Size/2-.5, v=(z+1)*Size/2-.5;
        if(x < -1 || x > 1 || z < -1 || z > 1) return 0;
        u=Math.Clamp(u,0,Size-1); v=Math.Clamp(v,0,Size-1);
        int a=(int)u,b=(int)v,c=Math.Min(a+1,Size-1),d=Math.Min(b+1,Size-1);
        double tx=u-a,tz=v-b;
        return (Intensity[b*Size+a]*(1-tx)+Intensity[b*Size+c]*tx)*(1-tz)
            +(Intensity[d*Size+a]*(1-tx)+Intensity[d*Size+c]*tx)*tz;
    }
    public static double DepthFraction(double intensity,bool taper,int falloff,double offThreshold)
    {
        if(falloff is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(falloff));
        intensity=Math.Clamp(intensity,0,1);
        // Hypotheses, not reverse-engineered game equations.
        return taper ? Math.Pow(intensity,falloff) : intensity>=offThreshold ? 1 : 0;
    }
}
