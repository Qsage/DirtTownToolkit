using DirtTown.Imaging;
using DirtTown.Core;
using System.Globalization;
static void Check(bool ok,string name){if(!ok)throw new Exception("Failed: "+name);Console.WriteLine("PASS "+name);}
static bool Near(float a,float b)=>Math.Abs(a-b)<0.000002f;
string PathTo(string name)=>Path.Combine(AppContext.BaseDirectory,"Fixtures",name);
var g=PngDecoder.Load(PathTo("gray16.png"));
Check(g.Bits==16&&g.Width==3&&g.Height==2&&g.Samples.SequenceEqual(new ushort[]{0,1,255,256,32768,65535}),"16-bit exact samples");
var h=Heightmap.Sample(g,3,2,-10,90);Check(Near(h[0],-10)&&Near(h[^1],90)&&Math.Abs(h[1]-(-10+100.0/65535))<1e-5,"height range and precision");
var g8=PngDecoder.Load(PathTo("gray8.png"));Check(g8.Bits==8&&g8.Samples.SequenceEqual(new ushort[]{0,64,255,128,192,32}),"8-bit exact samples");
var r=PngDecoder.Load(PathTo("rgba.png"));Check(r.Channels==4&&Near(r.Extract(Channel.Red)[0],1)&&Near(r.Extract(Channel.Alpha)[0],128f/255)&&Near(r.Extract(Channel.Blue)[2],1),"RGBA extraction");
var f=PngDecoder.Load(PathTo("filters.png"));Check(f.Samples.SequenceEqual(new ushort[]{11,92,17,255,22,4,91,9,201,7,33,45,8,250,6,222,123,5,96,81}),"all PNG filters");
Check(ImageTransforms.Orient(g,90).Samples.SequenceEqual(new ushort[]{256,0,32768,1,65535,255}),"clockwise rotation");
Check(ImageTransforms.Orient(g,90,true,true).Samples.SequenceEqual(new ushort[]{255,65535,1,32768,0,256}),"rotation then flips");
var expected=File.ReadAllText(PathTo("expected.txt")).Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
var resized=ImageTransforms.Resize(f.Extract(),4,5,3,2);Check(resized.Zip(expected,Near).All(x=>x),"Pillow bilinear reference");
Check(ImageTransforms.Resize(new float[]{0,1},2,1,4,1,Interpolation.Nearest).SequenceEqual(new float[]{0,0,1,1}),"nearest");
Check(MaskProcessor.Threshold(MaskProcessor.Sample(g8,3,2,invert:true),.5f).SequenceEqual(new bool[]{true,true,false,false,false,true}),"invert and threshold");
Check(MaskProcessor.SmoothEdge(new float[]{0,.5f,1},.25f,.75f).SequenceEqual(new float[]{0,.5f,1}),"soft edge curve");
var coords=new CoordinateMapper(4096,4096,1024,1024);Check(coords.PixelToWorld(0,0)==(.125,.125)&&coords.WorldToPixel(1023.9,1023.9)==(4095,4095),"map coordinates");
var mask=MaskProcessor.Threshold(MaskProcessor.Sample(g8,64,64),.25f);var result=DiscEngine.Generate(mask,64,64,.25,.25,2);Check(result.Stamps.Count>0,"imaging to DiscEngine");
var bytes=File.ReadAllBytes(PathTo("gray8.png"));bytes[29]^=1;try{PngDecoder.Read(new MemoryStream(bytes));throw new Exception("CRC accepted");}catch(InvalidDataException){Check(true,"reject corrupt PNG");}
using var cts=new CancellationTokenSource();cts.Cancel();try{PngDecoder.Load(PathTo("gray8.png"),cts.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Check(true,"cancellation");}
Console.WriteLine("Imaging checks passed.");
