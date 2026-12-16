using System.Threading.Tasks;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DirtTown.Materials;

namespace DirtTown.Materials.Wpf;

// Orthographic ray renderer. Preview-only approximation; no game code or assets.
internal static class MaterialPreview
{
    static float Num(Material m,string key,float fallback,float min,float max) =>
        m.Values.TryGetValue(key,out var v)&&MaterialCodec.Number(v,out var n)?(float)Math.Clamp(n,min,max):fallback;
    static Vector3 Rgb(Material m,string key,Vector3 fallback) =>
        m.Values.TryGetValue(key,out var v)&&MaterialCodec.RGB(v,out var rgb)?new((float)rgb[0],(float)rgb[1],(float)rgb[2]):fallback;
    static float Hash(int x,int y,int z){unchecked{uint n=(uint)x*374761393u+(uint)y*668265263u+(uint)z*2246822519u;n=(n^(n>>13))*1274126177u;return (n^(n>>16))/4294967295f;}}
    static float Mix(float a,float b,float t)=>a+(b-a)*t;
    static float Smooth(float x)=>x*x*(3-2*x);
    static float Noise(Vector3 p){int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y),z=(int)MathF.Floor(p.Z);float u=Smooth(p.X-x),v=Smooth(p.Y-y),w=Smooth(p.Z-z);return Mix(Mix(Mix(Hash(x,y,z),Hash(x+1,y,z),u),Mix(Hash(x,y+1,z),Hash(x+1,y+1,z),u),v),Mix(Mix(Hash(x,y,z+1),Hash(x+1,y,z+1),u),Mix(Hash(x,y+1,z+1),Hash(x+1,y+1,z+1),u),v),w);}
    static float Height(Vector3 p,float freq,float clod,float density,float round){float n=Noise(p*freq), q=Noise(p*freq*.24f);float threshold=1-density*.65f;float lumps=Math.Clamp((q-threshold)/Math.Max(.05f,1-threshold),0,1);return .65f*Mix(n,MathF.Pow(n,2),1-round)+.35f*Noise(p*freq*2.7f)+clod*lumps*.7f;}
    static bool Hit(Vector3 o,Vector3 d,int mode,float height,out float t,out Vector3 normal){t=float.PositiveInfinity;normal=Vector3.UnitY;
        if(mode==2){var q=o-new Vector3(0,1,0);float sphereB=Vector3.Dot(q,d),c=q.LengthSquared()-1,disc=sphereB*sphereB-c;if(disc<0)return false;float hit=-sphereB-MathF.Sqrt(disc);if(hit<=0)return false;t=hit;normal=Vector3.Normalize(q+d*t);return true;}
        if(mode==0){if(Math.Abs(d.Y)<1e-6f)return false;float hit=-o.Y/d.Y;var p=o+d*hit;if(hit<=0||Math.Abs(p.X)>1.35f||Math.Abs(p.Z)>1.35f)return false;t=hit;return true;}
        // Cone with radius 1.25, base y=0 and apex y=height.
        float k=1.25f/height,k2=k*k, oy=o.Y-height;
        float a=d.X*d.X+d.Z*d.Z-k2*d.Y*d.Y,b=2*(o.X*d.X+o.Z*d.Z-k2*oy*d.Y),c2=o.X*o.X+o.Z*o.Z-k2*oy*oy;
        void Consider(float hit,ref float best,ref Vector3 norm){if(hit<=0||hit>=best)return;var p=o+d*hit;if(p.Y<0||p.Y>height)return;best=hit;var n=new Vector3(p.X,k2*(height-p.Y),p.Z);norm=n.LengthSquared()>1e-12f?Vector3.Normalize(n):Vector3.UnitY;}
        if(Math.Abs(a)<1e-6f){if(Math.Abs(b)>1e-6f)Consider(-c2/b,ref t,ref normal);}else{float disc=b*b-4*a*c2;if(disc>=0){float root=MathF.Sqrt(disc);Consider((-b-root)/(2*a),ref t,ref normal);Consider((-b+root)/(2*a),ref t,ref normal);}}
        return float.IsFinite(t);
    }
    public static BitmapSource Render(Material m,int mode,double yaw,double pitch,double angle,double power,double detail, bool interactive=false, System.Threading.CancellationToken cancellationToken=default){
        int w=interactive?192:640,h=interactive?138:460;var pixels=new byte[w*h*4];
        var color=Rgb(m,"color",new(.5f));var shade=Rgb(m,"shade",color*.5f);var light=Rgb(m,"light",Vector3.Min(Vector3.One,color*1.3f));var varyColor=Rgb(m,"vary_color",color);var clodColor=Rgb(m,"clod_color",light);
        float shape=Num(m,"shape",1,.2f,5),round=Num(m,"round",.4f,0,1),clod=Num(m,"clod",.5f,0,3),density=Num(m,"clod_density",.16f,0,1),vary=Num(m,"vary",.08f,0,1),scale=Num(m,"vary_scale",.5f,.05f,10),shine=Num(m,"shine",0,0,5),facet=Num(m,"facet",0,0,1);
        float height=Math.Clamp(1.25f*MathF.Tan(Num(m,"repose_deg",34,5,89)*MathF.PI/180),.12f,4f),freq=36f*(float)detail/MathF.Sqrt(shape);
        var eye=new Vector3((float)(Math.Cos(pitch)*Math.Cos(yaw)),(float)Math.Sin(pitch),(float)(Math.Cos(pitch)*Math.Sin(yaw)));var right=Vector3.Normalize(Vector3.Cross(Vector3.UnitY,eye));var up=Vector3.Cross(eye,right);var dir=-eye;
        float theta=(float)(angle*Math.PI/180);var sun=Vector3.Normalize(new Vector3(MathF.Cos(theta),1.15f,MathF.Sin(theta)));var half=Vector3.Normalize(sun+eye);
        var center=new Vector3(0,mode==2?1:mode==1?height*.48f:0,0);float extent=mode==1?Math.Max(1.65f,height*.65f):1.65f;
        Parallel.For(0,h,new ParallelOptions{CancellationToken=cancellationToken},y=>{for(int x=0;x<w;x++){var o=center+eye*8+right*((x+.5f-w*.5f)/h*extent*2)+up*((h*.5f-y-.5f)/h*extent*2);Vector3 result=new(.067f,.078f,.098f);
            if(Hit(o,dir,mode,height,out float t,out var normal)){var p=o+dir*t;float n=Height(p,freq,clod,density,round);float eps=.006f;var grad=new Vector3(Height(p+Vector3.UnitX*eps,freq,clod,density,round)-n,Height(p+Vector3.UnitY*eps,freq,clod,density,round)-n,Height(p+Vector3.UnitZ*eps,freq,clod,density,round)-n)/eps;grad-=normal*Vector3.Dot(grad,normal);var bumped=Vector3.Normalize(normal-grad*(.018f+facet*.018f));float fine=Math.Clamp(n,0,1);var albedo=fine<.5f?Vector3.Lerp(shade,color,fine*2):Vector3.Lerp(color,light,(fine-.5f)*2);float regional=Noise(p*(3/scale));albedo=Vector3.Lerp(albedo,varyColor,vary*regional);float lump=Math.Clamp((Noise(p*freq*.24f)-(1-density*.65f))*4,0,1);albedo=Vector3.Lerp(albedo,clodColor,Math.Clamp(lump*clod*.35f,0,1));float diffuse=Math.Max(0,Vector3.Dot(bumped,sun));float spec=MathF.Pow(Math.Max(0,Vector3.Dot(bumped,half)),24+shine*12)*(.025f+shine*.065f)*(float)power;result=albedo*(.48f+diffuse*.75f*(float)power)+new Vector3(spec);}
            else if(dir.Y<-.001f){float ground=(-.04f-o.Y)/dir.Y;if(ground>0){var p=o+dir*ground;float r=MathF.Sqrt(p.X*p.X+p.Z*p.Z);float shadow=MathF.Exp(-r*r*1.7f)*.65f; if(mode!=0&&Hit(p+Vector3.UnitY*.002f,sun,mode,height,out _,out _))shadow=Math.Max(shadow,.72f);result*=1-shadow;}}
            result=Vector3.Clamp(result,Vector3.Zero,Vector3.One);int i=(y*w+x)*4;pixels[i]=(byte)(result.Z*255);pixels[i+1]=(byte)(result.Y*255);pixels[i+2]=(byte)(result.X*255);pixels[i+3]=255;
        }});
        return BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
    }
}
