using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using DirtTown.Imaging;
namespace DirtTown.Export;
public static class PngEncoder
{
 public static void Write16(Stream output,ImageBuffer image,CancellationToken ct=default){if(image.Channels!=1)throw new ArgumentException("Grayscale required");output.Write(new byte[]{137,80,78,71,13,10,26,10});var header=new byte[13];BinaryPrimitives.WriteInt32BigEndian(header,image.Width);BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),image.Height);header[8]=16;Chunk(output,"IHDR",header);using var compressed=new MemoryStream();using(var z=new ZLibStream(compressed,CompressionLevel.Optimal,true)){var row=new byte[checked(1+2*image.Width)];for(int y=0;y<image.Height;y++){ct.ThrowIfCancellationRequested();row[0]=1;ushort prev=0;for(int x=0;x<image.Width;x++){ushort v=image.Samples[y*image.Width+x];if(image.Bits==8)v=(ushort)(v*257);row[1+x*2]=unchecked((byte)((v>>8)-(prev>>8)));row[2+x*2]=unchecked((byte)((v&255)-(prev&255)));prev=v;}z.Write(row);}}var data=compressed.GetBuffer();for(int pos=0;pos<compressed.Length;){int len=(int)Math.Min(1024*1024,compressed.Length-pos);Chunk(output,"IDAT",data.AsSpan(pos,len));pos+=len;}Chunk(output,"IEND",ReadOnlySpan<byte>.Empty);}
 static void Chunk(Stream s,string type,ReadOnlySpan<byte> data){Span<byte> b=stackalloc byte[4];BinaryPrimitives.WriteInt32BigEndian(b,data.Length);s.Write(b);var t=Encoding.ASCII.GetBytes(type);s.Write(t);s.Write(data);uint crc=0xffffffff;foreach(byte v in t)crc=Update(crc,v);foreach(byte v in data)crc=Update(crc,v);BinaryPrimitives.WriteUInt32BigEndian(b,~crc);s.Write(b);}
 static uint Update(uint c,byte b){c^=b;for(int j=0;j<8;j++)c=(c&1)!=0?0xedb88320u^(c>>1):c>>1;return c;}
}
