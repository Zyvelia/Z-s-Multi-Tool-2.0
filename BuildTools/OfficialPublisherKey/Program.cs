using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using ZMultiTool;
try
{
    if(args.Length!=3)throw new ArgumentException("Expected public PEM path, publisher ID and resource output path, or --verify DLL resource.");
    if(args[0]=="--verify")
    {
        using var expectedStream=File.OpenRead(args[2]);var expected=OfficialPublisher.Read(expectedStream);
        using var assembly=File.OpenRead(args[1]);using var pe=new PEReader(assembly);
        var metadata=pe.GetMetadataReader();var header=pe.PEHeaders.CorHeader??throw new InvalidDataException("Missing CLR header.");
        var matches=metadata.ManifestResources.Select(h=>metadata.GetManifestResource(h)).Where(r=>metadata.GetString(r.Name)==OfficialPublisher.ResourceName).ToArray();
        if(matches.Length!=1||!matches[0].Implementation.IsNil)throw new InvalidDataException("Official public key resource missing or not embedded.");
        var data=pe.GetSectionData(header.ResourcesDirectory.RelativeVirtualAddress).GetReader();
        data.Offset=checked((int)matches[0].Offset);int length=data.ReadInt32();
        if(length<=0||length>8192||length>data.RemainingBytes)throw new InvalidDataException("Invalid embedded resource length.");
        using var actualStream=new MemoryStream(data.ReadBytes(length));
        if(OfficialPublisher.Read(actualStream)!=expected)throw new InvalidDataException("Published key does not match selected public key.");
        Console.WriteLine("Verified embedded publisher key: "+expected.Fingerprint);return 0;
    }
    var source=new FileInfo(args[0]);
    if(!source.Exists||source.Length>4096)throw new InvalidDataException("Public PEM missing or too large.");
    var official=OfficialPublisher.Create(args[1],File.ReadAllText(source.FullName));
    using(var output=new FileStream(args[2],FileMode.CreateNew,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(output,official);
    Console.WriteLine($"Embedded publisher: {official.Publisher}\nPublic key SHA-256: {official.Fingerprint}");
    return 0;
}
catch(Exception ex){Console.Error.WriteLine("Official public key rejected: "+ex.Message);return 1;}
