using System;
using System.IO;
using System.Text;
namespace ZMultiTool;
// Enforce the byte limit while reading, even for a stream without a length or a growing file.
internal static class BoundedText
{
    internal static string Read(Stream input,int maxBytes)
    {
        if(maxBytes<=0)throw new ArgumentOutOfRangeException(nameof(maxBytes));
        if(input.CanSeek&&input.Length-input.Position>maxBytes)throw new InvalidDataException("Index exceeds 8 MiB.");
        using var bytes=new MemoryStream();
        var buffer=new byte[16384];int count;
        while((count=input.Read(buffer,0,buffer.Length))!=0){if(count>maxBytes-bytes.Length)throw new InvalidDataException("Index exceeds 8 MiB.");bytes.Write(buffer,0,count);}
        bytes.Position=0;
        // Match File.ReadAllText's BOM detection for existing local imports.
        using var reader=new StreamReader(bytes,Encoding.UTF8,true);
        return reader.ReadToEnd();
    }
}
