using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMultiTool;

// Build input is an independently selected public PEM, never catalog data.
internal sealed record OfficialPublisher(string Publisher,string PublicKey,string Fingerprint)
{
    internal const string ResourceName="ZMultiTool.OfficialPublisher.json";
    internal static OfficialPublisher Create(string publisher,string pem)
    {
        if(!Regex.IsMatch(publisher??"",@"\A[a-z0-9][a-z0-9._-]{0,63}\z"))throw new InvalidDataException("Invalid official publisher ID.");
        if(pem.Length>4096||!Regex.IsMatch(pem.Trim(),@"\A-----BEGIN PUBLIC KEY-----\s+[A-Za-z0-9+/=\s]+-----END PUBLIC KEY-----\z"))throw new InvalidDataException("Only a single PUBLIC KEY PEM is allowed. Never select a private key.");
        using var key=ECDsa.Create();key.ImportFromPem(pem);
        if(key.ExportParameters(false).Curve.Oid.Value!="1.2.840.10045.3.1.7")throw new CryptographicException("Official publisher must use ECDSA P-256.");
        return new(publisher!,key.ExportSubjectPublicKeyInfoPem(),Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo())).ToLowerInvariant());
    }
    internal static OfficialPublisher Read(Stream stream)
    {
        if(stream.Length>8192)throw new InvalidDataException("Official publisher resource too large.");
        var stored=JsonSerializer.Deserialize<OfficialPublisher>(stream)??throw new InvalidDataException("Invalid official publisher resource.");
        var validated=Create(stored.Publisher,stored.PublicKey);
        if(validated!=stored)throw new InvalidDataException("Official publisher resource failed validation.");
        return validated;
    }
    internal static OfficialPublisher? Embedded()
    {
        using var stream=typeof(OfficialPublisher).Assembly.GetManifestResourceStream(ResourceName);
        return stream==null?null:Read(stream);
    }
}
