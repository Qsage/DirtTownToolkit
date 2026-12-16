using System.Buffers.Binary;
using System.IO.Compression;
namespace DirtTown.Imaging;
public static class PngDecoder
{
    // Non-interlaced grayscale, gray+alpha, RGB and RGBA PNG, 8/16 bits. Raw samples, no gamma conversion.
    public static ImageBuffer Load(string path, CancellationToken ct=default)
    { using var stream=File.OpenRead(path); return Read(stream,ct); }
    public static ImageBuffer Read(Stream stream,CancellationToken ct=default)
    {
        Span<byte> signature=stackalloc byte[8]; stream.ReadExactly(signature);
        if(!signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})) throw new InvalidDataException("Invalid PNG signature");
        int w=0,h=0,bits=0,channels=0; bool header=false, ended=false, dataSeen=false;
        using var idat=new MemoryStream();
        Span<byte> chunkHeader=stackalloc byte[8]; Span<byte> crcBytes=stackalloc byte[4];
        while(!ended){
            ct.ThrowIfCancellationRequested(); stream.ReadExactly(chunkHeader);
            uint n=BinaryPrimitives.ReadUInt32BigEndian(chunkHeader); if(n>128*1024*1024)throw new InvalidDataException("PNG chunk too large");
            string type=System.Text.Encoding.ASCII.GetString(chunkHeader[4..]);
            byte[] data=new byte[(int)n]; stream.ReadExactly(data); stream.ReadExactly(crcBytes);
            uint crc=0xffffffff; foreach(byte b in chunkHeader[4..])crc=Update(crc,b); foreach(byte b in data)crc=Update(crc,b);
            if((crc^0xffffffff)!=BinaryPrimitives.ReadUInt32BigEndian(crcBytes)) throw new InvalidDataException("PNG CRC mismatch: "+type);
            if(!header && type!="IHDR")throw new InvalidDataException("Missing IHDR");
            switch(type){
                case "IHDR":
                    if(header||data.Length!=13)throw new InvalidDataException("Invalid IHDR");
                    w=BinaryPrimitives.ReadInt32BigEndian(data);h=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(4));bits=data[8];
                    channels=data[9] switch {0=>1,2=>3,4=>2,6=>4,_=>throw new NotSupportedException("Indexed PNG not supported")};
                    if(w<=0||h<=0||w>16384||h>16384|| (long)w*h*channels>134217728 || bits is not (8 or 16)||data[10]!=0||data[11]!=0||data[12]!=0)throw new NotSupportedException("Unsupported PNG dimensions, bit depth or interlace");
                    header=true;break;
                case "IDAT": if(idat.Length+n>512L*1024*1024)throw new InvalidDataException("Compressed image too large");idat.Write(data);dataSeen=true;break;
                case "IEND": if(n!=0||!dataSeen)throw new InvalidDataException("Invalid IEND");ended=true;break;
                case "PLTE":break;
                case "tRNS":throw new NotSupportedException("PNG tRNS transparency is not supported; use RGBA");
                default: if((chunkHeader[4]&32)==0)throw new NotSupportedException("Unknown critical chunk: "+type);break;
            }
        }
        int bpp=channels*(bits/8), stride=checked(w*bpp);
        var samples=new ushort[checked(w*h*channels)]; var prev=new byte[stride]; var row=new byte[stride];
        idat.Position=0; using var z=new ZLibStream(idat,CompressionMode.Decompress);
        for(int y=0;y<h;y++){
            ct.ThrowIfCancellationRequested(); int filter=z.ReadByte(); if(filter<0||filter>4)throw new InvalidDataException("Invalid PNG filter"); z.ReadExactly(row);
            for(int i=0;i<stride;i++){
                int a=i>=bpp?row[i-bpp]:0, b=prev[i], c=i>=bpp?prev[i-bpp]:0;
                int delta=filter switch {0=>0,1=>a,2=>b,3=>(a+b)/2,4=>Paeth(a,b,c),_=>0}; row[i]=unchecked((byte)(row[i]+delta));
            }
            int offset=y*w*channels;
            for(int i=0;i<w*channels;i++)samples[offset+i]=bits==8?row[i]:BinaryPrimitives.ReadUInt16BigEndian(row.AsSpan(i*2,2));
            (prev,row)=(row,prev);
        }
        if(z.ReadByte()!=-1)throw new InvalidDataException("Unexpected trailing decompressed data");
        return new(w,h,bits,channels,samples);
    }
    static int Paeth(int a,int b,int c){int p=a+b-c,pa=Math.Abs(p-a),pb=Math.Abs(p-b),pc=Math.Abs(p-c);return pa<=pb&&pa<=pc?a:pb<=pc?b:c;}
    static readonly uint[] CrcTable=MakeTable();
    static uint[] MakeTable(){var t=new uint[256];for(int i=0;i<256;i++){uint c=(uint)i;for(int j=0;j<8;j++)c=(c&1)!=0?0xedb88320u^(c>>1):c>>1;t[i]=c;}return t;}
    static uint Update(uint crc,byte b)=>CrcTable[(int)((crc^b)&255)]^(crc>>8);
}
