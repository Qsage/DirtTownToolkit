namespace DirtTown.Imaging;
public enum Channel { Gray, Red, Green, Blue, Alpha }
public sealed class ImageBuffer
{
    public int Width { get; }
    public int Height { get; }
    public int Bits { get; }
    public int Channels { get; }
    public ushort[] Samples { get; }
    public int MaxValue => Bits == 8 ? 255 : 65535;
    public ImageBuffer(int width, int height, int bits, int channels, ushort[] samples)
    {
        if(width<=0 || height<=0 || bits is not (8 or 16) || channels is not (1 or 2 or 3 or 4) || samples.Length != checked(width*height*channels)) throw new ArgumentException("Invalid image dimensions or format");
        if(bits==8 && Array.Exists(samples,v=>v>255)) throw new ArgumentException("Sample out of range");
        Width=width; Height=height; Bits=bits; Channels=channels; Samples=samples;
    }
    public float[] Extract(Channel channel=Channel.Gray, CancellationToken ct=default)
    {
        var result=new float[checked(Width*Height)];
        Parallel.For(0,Height,new ParallelOptions{CancellationToken=ct},y=>{
            for(int x=0;x<Width;x++){
                int p=y*Width+x, i=p*Channels;
                float r=Samples[i], g=Channels>=3?Samples[i+1]:r, b=Channels>=3?Samples[i+2]:r;
                float v=channel switch { Channel.Red=>r, Channel.Green=>g, Channel.Blue=>b, Channel.Alpha=>Channels is 2 or 4?Samples[i+Channels-1]:MaxValue, Channel.Gray=>Channels>=3?.299f*r+.587f*g+.114f*b:r, _=>throw new ArgumentOutOfRangeException(nameof(channel))};
                result[p]=v/MaxValue;
            }
        });
        return result;
    }
}
