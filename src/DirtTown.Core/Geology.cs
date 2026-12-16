namespace DirtTown.Core;
public enum DepthMode { Constant, ThicknessMap, DepthMap, Boundary, Bedrock }
public sealed record GeoLayer(string Material,DepthMode Mode,double Constant=0,float[]? Values=null);
public sealed record DepthLayer(string Material,float[] Target);
public static class Geology
{
    public const float ToBedrock=1e6f;
    // Inputs already sampled in metres, top to bottom. Output depth targets for reverse-order painting.
    public static IReadOnlyList<DepthLayer> Depths(float[] surface,IReadOnlyList<GeoLayer> layers,double increment=.25,bool quantize=true,CancellationToken ct=default)
    {
        if(!double.IsFinite(increment)||increment<.05||increment>10)throw new ArgumentException("Invalid depth step");
        var prev=new float[surface.Length];var result=new List<DepthLayer>();
        for(int j=0;j<layers.Count;j++){ct.ThrowIfCancellationRequested();var l=layers[j];if(l.Mode==DepthMode.Bedrock&&j!=layers.Count-1)throw new ArgumentException("Bedrock must be deepest");if((l.Mode is DepthMode.ThicknessMap or DepthMode.DepthMap or DepthMode.Boundary) && l.Values?.Length!=surface.Length)throw new ArgumentException("Invalid depth raster");var target=new float[surface.Length];for(int i=0;i<surface.Length;i++){if((i&65535)==0)ct.ThrowIfCancellationRequested();float raw=l.Mode switch{DepthMode.Constant=>prev[i]+(float)l.Constant,DepthMode.ThicknessMap=>prev[i]+l.Values![i],DepthMode.DepthMap=>l.Values![i],DepthMode.Boundary=>surface[i]-l.Values![i],DepthMode.Bedrock=>ToBedrock,_=>throw new ArgumentException()};if(!float.IsFinite(raw)||raw<prev[i]-1e-4)throw new ArgumentException("Crossing geological boundaries");raw=Math.Max(raw,prev[i]);float q=l.Mode==DepthMode.Bedrock||!quantize?raw:(float)(Math.Round(raw/increment)*increment);float prior=!quantize?prev[i]:(float)(Math.Round(prev[i]/increment)*increment);target[i]=q>prior+1e-5?q:0;prev[i]=raw;}result.Add(new(l.Material,target));}
        return result;
    }
    public static (IReadOnlyList<Disc> Stamps,float[] Achieved) Optimize(float[] target,int w,int h,double step,double minRadius,double maxRadius,int budget=100000,CancellationToken ct=default,HybridEngine? hybrid=null,bool radiusFirst=false,double diskCoverageFactor=1,Action<string>? diagnostic=null,double radiusFirstMin=0,double radiusFirstGain=.15,double depthTolerance=0)
    {
        if(!double.IsFinite(diskCoverageFactor)||diskCoverageFactor<=0||diskCoverageFactor>1)throw new ArgumentOutOfRangeException(nameof(diskCoverageFactor));
        if(!double.IsFinite(radiusFirstMin)||radiusFirstMin<0||radiusFirstMin>maxRadius||!double.IsFinite(radiusFirstGain)||radiusFirstGain<0||radiusFirstGain>1||!double.IsFinite(depthTolerance)||depthTolerance<0)throw new ArgumentException("Invalid adaptive geology settings");
        if(target.Length!=checked(w*h)||target.Any(v=>!float.IsFinite(v)||v<0))throw new ArgumentException("Invalid target");
        var levels=target.Where(v=>v>0).Distinct().OrderDescending().ToArray();if(levels.Length>2000)throw new ArgumentException("Too many depth levels");
        var achieved=new float[target.Length];var strokes=new List<Disc>();
        int targetCount=target.Count(v=>v>0);int levelIndex=0;float currentDepth=0;string phase="initial";double currentRadius=0;
        string Context(){int hit=0,partial=0;double missing=0;for(int i=0;i<target.Length;i++)if(target[i]>0){if(achieved[i]>=target[i]-1e-5)hit++;else if(achieved[i]>0)partial++;if(target[i]<ToBedrock)missing+=Math.Max(0,target[i]-achieved[i]);}return $"phase={phase}; committed layer stamps={strokes.Count}/{budget}; depth pass={levelIndex}/{levels.Length}; depth={currentDepth:G6} m; radius={currentRadius:G6} m; target cells={targetCount}; full-depth cells (completed passes)={hit}; partial cells={partial}; remaining cells={targetCount-hit}; finite remaining volume={missing*step*step:G8} m3 (bedrock excluded)";}
        void Fail(){throw new InvalidOperationException("Geology stamp budget exceeded | "+Context());}
        diagnostic?.Invoke($"Geology setup: grid={w}x{h}; sample step={step:G6} m; depth levels={levels.Length}; min/max depth={(levels.Length==0?0:levels[^1]):G6}/{(levels.Length==0?0:levels[0]):G6} m; target cells={targetCount}; budget={budget}; min/max radius={minRadius:G6}/{maxRadius:G6} m; effective disk={diskCoverageFactor:G6}; radius first={radiusFirst}; hybrid={hybrid is not null}");
        bool Sufficient(float value,float desired)=>value>=desired-1e-5 || (depthTolerance>0 && desired<ToBedrock && value>0 && desired-value<=depthTolerance+1e-5);
        if(diagnostic is not null){
            long edges=0,transitions=0;for(int z=0;z<h;z++){ct.ThrowIfCancellationRequested();for(int x=0;x<w;x++){int i=z*w+x;if(x+1<w&&(target[i]>0||target[i+1]>0)){edges++;if(target[i]!=target[i+1])transitions++;}if(z+1<h&&(target[i]>0||target[i+w]>0)){edges++;if(target[i]!=target[i+w])transitions++;}}}
            double equivalent=targetCount*step*step/(Math.PI*Math.Pow(minRadius*diskCoverageFactor,2));
            diagnostic($"Adaptive geology: target area={targetCount*step*step:G8} m2; changing depth/support edges={transitions}/{edges}; min-disc area equivalents={equivalent:G8} (single-level reference, not a budget forecast); radius-first min={radiusFirstMin:G6} m; radius-first gain={radiusFirstGain:G6}; accepted depth deficit={depthTolerance:G6} m (positive coverage only, bedrock exact)");
        }
        void FinalReport(){if(diagnostic is not null){int strict=0,accepted=0,missing=0,bedrockMiss=0;double deficit=0,maxDeficit=0;for(int i=0;i<target.Length;i++)if(target[i]>0){if(achieved[i]>=target[i]-1e-5)strict++;if(Sufficient(achieved[i],target[i]))accepted++;if(achieved[i]<=0)missing++;if(target[i]>=ToBedrock){if(achieved[i]<target[i]-1e-5)bedrockMiss++;}else{double d=Math.Max(0,target[i]-achieved[i]);deficit+=d;maxDeficit=Math.Max(maxDeficit,d);}}diagnostic($"Geology final: strict={strict}/{targetCount}; within tolerance={accepted}/{targetCount}; entirely uncovered={missing}; bedrock missing={bedrockMiss}; finite deficit volume={deficit*step*step:G8} m3; max finite deficit={maxDeficit:G6} m; stamps={strokes.Count}/{budget}");}}
        if(hybrid is null&&!radiusFirst&&depthTolerance==0){
        foreach(var depth in levels){levelIndex++;currentDepth=depth;phase="Depth refinement";currentRadius=0;ct.ThrowIfCancellationRequested();var mask=new bool[target.Length];var covered=new bool[target.Length];int needed=0,support=0;for(int i=0;i<mask.Length;i++){mask[i]=target[i]>=depth-1e-5;covered[i]=achieved[i]>=depth-1e-5;if(mask[i]){support++;if(!covered[i])needed++;}}if(needed==0)continue;
            diagnostic?.Invoke($"Depth pass {levelIndex}/{levels.Length} start: depth={depth:G6} m; support={support}; missing at start={needed}; committed={strokes.Count}/{budget}");
            // Generate full support, then omit stamps that make no new contribution at this depth.
            int before=strokes.Count;var pass=DiscEngine.Generate(mask,w,h,step,minRadius,maxRadius,int.MaxValue,ct,true);
            foreach(var d in pass.Stamps){int k=(int)Math.Ceiling(d.Radius/step);bool gain=false;for(int z=Math.Max(0,d.Z-k);z<=Math.Min(h-1,d.Z+k);z++)for(int x=Math.Max(0,d.X-k);x<=Math.Min(w-1,d.X+k);x++){double dx=x-d.X,dz=z-d.Z;if((dx*dx+dz*dz)*step*step<=d.Radius*d.Radius&&achieved[z*w+x]<depth-1e-5){gain=true;achieved[z*w+x]=depth;}}if(gain){if(strokes.Count>=budget)Fail();strokes.Add(d with{Depth=depth});if(strokes.Count%10000==0)diagnostic?.Invoke($"Depth refinement: committed layer stamps={strokes.Count}/{budget}");}}
            diagnostic?.Invoke($"Depth pass {levelIndex}/{levels.Length}: depth={depth:G6} m; emitted={strokes.Count-before}; total={strokes.Count}/{budget}");
        }FinalReport();return(strokes,achieved);
        }
        void Add(Disc d){if(strokes.Count>=budget)Fail();strokes.Add(d);if(strokes.Count%10000==0)diagnostic?.Invoke($"{phase}: committed layer stamps={strokes.Count}/{budget}");}
        if(radiusFirst){var radii=new List<double>{maxRadius};while(radii[^1]/2>minRadius)radii.Add(radii[^1]/2);if(radii[^1]!=minRadius)radii.Add(minRadius);
            foreach(var r in radii.Take(Math.Max(1,radii.Count-1)).Where(r=>radiusFirstMin==0||r>=radiusFirstMin-1e-9)){phase="Radius First";currentRadius=r;int before=strokes.Count;diagnostic?.Invoke($"Radius First start: radius={r:G6} m; committed={before}/{budget}");int k=(int)Math.Floor(r/step);var foot=new List<(int X,int Z)>();for(int z=-k;z<=k;z++)for(int x=-k;x<=k;x++)if((x*x+z*z)*step*step<=r*r+1e-9)foot.Add((x,z));var effectiveFoot=diskCoverageFactor==1?foot:foot.Where(f=>(f.X*f.X+f.Z*f.Z)*step*step<=r*r*diskCoverageFactor*diskCoverageFactor+1e-9).ToList();int sx=Math.Max(1,(int)Math.Floor(1.6*r*diskCoverageFactor/step)),sz=Math.Max(1,(int)Math.Floor(sx*Math.Sqrt(3)/2));
                for(int z=k,row=0;z<h-k;z+=sz,row++){ct.ThrowIfCancellationRequested();for(int x=k+(row%2)*(sx/2);x<w-k;x+=sx){float d=float.PositiveInfinity;foreach(var f in foot)d=Math.Min(d,target[(z+f.Z)*w+x+f.X]);if(d<=0)continue;int gain=0;foreach(var f in effectiveFoot)if(!Sufficient(achieved[(z+f.Z)*w+x+f.X],d))gain++;if(gain<Math.Max(1,radiusFirstGain*effectiveFoot.Count))continue;currentDepth=d;Add(new(x,z,r,d));foreach(var f in effectiveFoot){int i=(z+f.Z)*w+x+f.X;achieved[i]=Math.Max(achieved[i],d);}}}
                diagnostic?.Invoke($"Radius First: radius={r:G6} m; emitted={strokes.Count-before}; total={strokes.Count}/{budget}");
            }}
        foreach(var depth in levels){levelIndex++;currentDepth=depth;phase="Depth refinement";currentRadius=0;ct.ThrowIfCancellationRequested();var mask=new bool[target.Length];var covered=new bool[target.Length];int needed=0,support=0;for(int i=0;i<mask.Length;i++){mask[i]=target[i]>=depth-1e-5;covered[i]=Sufficient(achieved[i],depth);if(mask[i]){support++;if(!covered[i])needed++;}}if(needed==0)continue;
            diagnostic?.Invoke($"Depth pass {levelIndex}/{levels.Length} start: depth={depth:G6} m; support={support}; missing at start={needed}; committed={strokes.Count}/{budget}");
            int before=strokes.Count;DiscResult pass;
            try{pass=hybrid is null?DiscEngine.Generate(mask,w,h,step,minRadius,maxRadius,budget-strokes.Count,ct,true,covered,diskCoverageFactor):hybrid.Generate(mask,w,h,step,minRadius,maxRadius,budget-strokes.Count,ct,covered,true);}catch(InvalidOperationException ex){throw new InvalidOperationException("Geology pass failed | "+Context()+" | "+ex.Message,ex);}
            foreach(var d in pass.Stamps)Add(d with{Depth=depth});for(int i=0;i<mask.Length;i++)if(mask[i]&&pass.Covered[i]&&(depthTolerance==0||!covered[i]))achieved[i]=Math.Max(achieved[i],depth);
            diagnostic?.Invoke($"Depth pass {levelIndex}/{levels.Length}: depth={depth:G6} m; emitted={strokes.Count-before}; total={strokes.Count}/{budget}");
        }
        FinalReport();
        if(radiusFirst)strokes=strokes.OrderByDescending(d=>d.Depth).ThenByDescending(d=>d.Radius).ThenBy(d=>d.Brush,StringComparer.Ordinal).ThenBy(d=>d.Yaw).ToList();return(strokes,achieved);
    }
}
