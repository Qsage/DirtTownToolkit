using DirtTown.Core;
namespace DirtTown.Generation;

// Optional preprocessing of *local layer thickness*. Absolute depths and elevations are never masked.
public static class GeologyPreprocessor
{
    public static float[] Process(float[] samples,int w,int h,double step,double low,double high,double threshold,double smoothRadius,double minFeatureArea,double minThickness,CancellationToken ct=default,Action<string>? diagnostic=null)
    {
        if(w<=0||h<=0||samples.Length!=checked(w*h)||!double.IsFinite(step)||step<=0||!double.IsFinite(low)||!double.IsFinite(high)||low<0||high<low||!double.IsFinite(threshold)||threshold<0||threshold>1||!double.IsFinite(smoothRadius)||smoothRadius<0||smoothRadius>64||!double.IsFinite(minFeatureArea)||minFeatureArea<0||!double.IsFinite(minThickness)||minThickness<0)throw new ArgumentException("Invalid thickness-map settings");
        var histogram=new long[10];int rawPositive=0,thresholdRemoved=0,featureRemoved=0,thinRemoved=0;double rawVolume=0;
        // Owns samples: convert in place, keeping memory proportional to raster size.
        for(int i=0;i<samples.Length;i++){
            if((i&65535)==0)ct.ThrowIfCancellationRequested();
            float s=samples[i];if(!float.IsFinite(s)||s<0||s>1)throw new ArgumentException("Expected normalized grayscale samples");
            histogram[Math.Min(9,(int)(s*10))]++;
            float d=(float)(low+s*(high-low));if(d>0)rawPositive++;rawVolume+=d;
            if(threshold>0&&s<threshold){if(d>0)thresholdRemoved++;d=0;}samples[i]=d;
        }
        if(smoothRadius>0){
            int k=Math.Min(Math.Max(w,h)-1,(int)Math.Floor(smoothRadius/step+1e-9));
            if(k>0)SmoothSupported(samples,w,h,k,ct);
        }
        if(minThickness>0)for(int i=0;i<samples.Length;i++){if((i&65535)==0)ct.ThrowIfCancellationRequested();if(samples[i]>0&&samples[i]<minThickness){samples[i]=0;thinRemoved++;}}
        if(minFeatureArea>0){long cells=(long)Math.Ceiling(minFeatureArea/(step*step));if(cells>1)featureRemoved=RemoveSmallComponents(samples,w,h,cells,ct);}
        if(diagnostic is not null){int positive=0;double volume=0;foreach(float d in samples){if(d>0)positive++;volume+=d;}diagnostic($"Thickness preprocessing: raw positive={rawPositive}; final positive={positive}; threshold={threshold:G6}; threshold removed={thresholdRemoved}; smoothing radius={smoothRadius:G6} m; min thickness={minThickness:G6} m; thin removed={thinRemoved}; min feature area={minFeatureArea:G6} m2; component cells removed={featureRemoved}; local volume raw/processed={rawVolume*step*step:G8}/{volume*step*step:G8} m3; source intensity histogram (10 equal bins 0–1)=[{string.Join(", ",histogram)}]");}
        return samples;
    }
    // Separable normalized box filter over positive samples; zeros remain zeros.
    // The square kernel is measured in world metres. Do not mix values across a blank cell into that cell.
    private static void SmoothSupported(float[] a,int w,int h,int k,CancellationToken ct)
    {
        var sumX=new float[a.Length];var countX=new int[a.Length];var output=new float[a.Length];
        var opt=new ParallelOptions{CancellationToken=ct};
        Parallel.For(0,h,opt,z=>{int row=z*w;double sum=0;int count=0;
            void Update(int x,int sign){float v=a[row+x];if(v>0){sum+=sign*(double)v;count+=sign;}}
            for(int x=0;x<=Math.Min(k,w-1);x++)Update(x,1);
            for(int x=0;x<w;x++){sumX[row+x]=(float)sum;countX[row+x]=count;if(x-k>=0)Update(x-k,-1);if(x+k+1<w)Update(x+k+1,1);}
        });
        Parallel.For(0,w,opt,x=>{double sum=0;int count=0;
            void Update(int z,int sign){int i=z*w+x;sum+=sign*(double)sumX[i];count+=sign*countX[i];}
            for(int z=0;z<=Math.Min(k,h-1);z++)Update(z,1);
            for(int z=0;z<h;z++){int i=z*w+x;output[i]=a[i]>0&&count>0?(float)Math.Max(0,sum/count):0;if(z-k>=0)Update(z-k,-1);if(z+k+1<h)Update(z+k+1,1);}
        });
        Array.Copy(output,a,a.Length);
    }
    private static int RemoveSmallComponents(float[] a,int w,int h,long minCells,CancellationToken ct)
    {
        var visited=new bool[a.Length];var queue=new int[a.Length];int removed=0;
        for(int i=0;i<a.Length;i++){
            if((i&65535)==0)ct.ThrowIfCancellationRequested();if(visited[i]||a[i]<=0)continue;
            int head=0,tail=0;void Add(int j){if(!visited[j]&&a[j]>0){visited[j]=true;queue[tail++]=j;}}Add(i);
            while(head<tail){if((head&65535)==0)ct.ThrowIfCancellationRequested();int j=queue[head++];int x=j%w,z=j/w;if(x>0)Add(j-1);if(x+1<w)Add(j+1);if(z>0)Add(j-w);if(z+1<h)Add(j+w);}
            if(tail<minCells){for(int j=0;j<tail;j++)a[queue[j]]=0;removed+=tail;}
        }return removed;
    }
    // One common quantization increment for the whole column; using per-layer increments
    // would risk inconsistent cumulative boundaries. Bedrock sentinel is excluded.
    public static double AdaptiveStep(float[] surface,IReadOnlyList<GeoLayer> layers,double requested,int maxLevels,CancellationToken ct=default)
    {
        if(!double.IsFinite(requested)||requested<.05||requested>10||maxLevels<1||maxLevels>2000)throw new ArgumentException("Invalid adaptive depth step settings");
        double max=0;
        for(int i=0;i<surface.Length;i++){
            if((i&65535)==0)ct.ThrowIfCancellationRequested();float prior=0;
            foreach(var l in layers){if(l.Mode==DepthMode.Bedrock)break;
                float raw=l.Mode switch{DepthMode.Constant=>prior+(float)l.Constant,DepthMode.ThicknessMap=>prior+l.Values![i],DepthMode.DepthMap=>l.Values![i],DepthMode.Boundary=>surface[i]-l.Values![i],_=>throw new ArgumentException("Unknown depth mode")};
                if(!float.IsFinite(raw)||raw<prior-1e-4)throw new ArgumentException("Crossing geological boundaries");prior=Math.Max(raw,prior);max=Math.Max(max,prior);
            }
        }
        double increment=requested*Math.Max(1,Math.Ceiling(max/(requested*maxLevels)-1e-12));
        if(increment>10+1e-9)throw new InvalidOperationException("Adaptive depth level limit would require a step above 10 m. Increase the level limit.");
        return Math.Min(10,increment);
    }
}
