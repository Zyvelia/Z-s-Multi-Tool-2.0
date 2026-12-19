using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
namespace ZRemoteHub;
internal static class PrivateEndpoint
{
    internal static bool IsTail(IPAddress? a){if(a==null)return false;var b=a.GetAddressBytes();return b.Length==4&&b[0]==100&&b[1]>=64&&b[1]<=127;}
    internal static bool IsTailV6(IPAddress? a){if(a==null)return false;var b=a.GetAddressBytes();return b.Length==16&&b[0]==0xfd&&b[1]==0x7a&&b[2]==0x11&&b[3]==0x5c&&b[4]==0xa1&&b[5]==0xe0;}
    internal static IPAddress? NormalizeAddress(IPAddress? a)=>a?.IsIPv4MappedToIPv6==true?a.MapToIPv4():a;
    internal static bool PeerAllowed(IReadOnlyCollection<IPAddress> binds,IPAddress? local,IPAddress? peer){local=NormalizeAddress(local);peer=NormalizeAddress(peer);return local!=null&&peer!=null&&binds.Contains(local)&&(IPAddress.IsLoopback(local)?IPAddress.IsLoopback(peer):IsTail(local)?IsTail(peer):IsTailV6(local)&&IsTailV6(peer));}
    internal static string NormalizeName(string input){var name=input.Trim().TrimEnd('.').ToLowerInvariant();if(name.Length>253||Uri.CheckHostName(name)!=UriHostNameType.Dns||!name.EndsWith(".ts.net",StringComparison.Ordinal)||name.Split('.').Length<4||name.Split('.').Any(label=>label.Length==0||label.Length>63||label[0]=='-'||label[^1]=='-'||label.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-')))throw new ArgumentException("Enter the full Tailscale MagicDNS name (device.tailnet.ts.net), not a URL.");return name;}
    internal static string ReadSelfName(string json,IPAddress address){using var doc=JsonDocument.Parse(json);var self=doc.RootElement.GetProperty("Self");if(!self.GetProperty("TailscaleIPs").EnumerateArray().Any(x=>x.GetString()==address.ToString()))throw new InvalidOperationException("Tailscale status does not match the selected adapter.");return NormalizeName(self.GetProperty("DNSName").GetString()??"");}
    internal static async Task<(string Name,IPAddress[] Resolved)> ResolveNameAsync(IPAddress address,string manual,bool useIp,CancellationToken ct){
        if(IPAddress.IsLoopback(address)||useIp)return (address.ToString(),new[]{address});
        if(!IsTail(address))throw new InvalidOperationException("Only a private Tailscale adapter is supported.");
        string name;
        if(!string.IsNullOrWhiteSpace(manual))name=NormalizeName(manual);
        else{
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Tailscale","tailscale.exe");
            if(!File.Exists(exe))throw new InvalidOperationException("Tailscale CLI not found. Enter your full MagicDNS name manually or explicitly choose IP mode.");
            var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};info.ArgumentList.Add("status");info.ArgumentList.Add("--json");
            using var process=Process.Start(info)??throw new InvalidOperationException("Could not start Tailscale CLI.");
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try{var output=process.StandardOutput.ReadToEndAsync(timeout.Token);var error=process.StandardError.ReadToEndAsync(timeout.Token);await process.WaitForExitAsync(timeout.Token);var json=await output;await error;if(process.ExitCode!=0)throw new InvalidOperationException("Tailscale status failed. Check that Tailscale is connected, or enter your MagicDNS name.");name=ReadSelfName(json,address);}catch(OperationCanceledException){try{if(!process.HasExited)process.Kill(true);}catch{}throw;}
        }
        using var dnsTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);dnsTimeout.CancelAfter(TimeSpan.FromSeconds(5));
        var resolved=await Dns.GetHostAddressesAsync(name,dnsTimeout.Token);if(!resolved.Contains(address))throw new InvalidOperationException("MagicDNS does not resolve to the selected Tailscale IPv4 address. Verify DNS settings or use IP mode explicitly.");
        return (name,resolved);
    }
}
