using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace ZSystemMonitor;

internal sealed record WifiNetworkReading(string Ssid,string Bssid,int Signal,int Channel,string Radio,string Authentication,string Encryption);

/// <summary>Best-effort Windows WLAN scan using the inbox netsh WLAN client.</summary>
internal static class WifiScanner
{
    internal static async Task<(WifiNetworkReading[] Networks,string Status)> Scan(CancellationToken cancellationToken)
    {
        if(!OperatingSystem.IsWindows()) return (Array.Empty<WifiNetworkReading>(),"Wi-Fi scanning is available on Windows only.");
        try
        {
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe"))
            {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            start.ArgumentList.Add("wlan");start.ArgumentList.Add("show");start.ArgumentList.Add("networks");start.ArgumentList.Add("mode=bssid");
            using var process=Process.Start(start);
            if(process is null)return (Array.Empty<WifiNetworkReading>(),"Windows WLAN scan could not be started.");
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(TimeSpan.FromSeconds(12));
            var outputTask=process.StandardOutput.ReadToEndAsync(timeout.Token);var errorTask=process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                var output=await outputTask.ConfigureAwait(false);var error=await errorTask.ConfigureAwait(false);
                if(process.ExitCode!=0)return (Array.Empty<WifiNetworkReading>(),string.IsNullOrWhiteSpace(error)?"Windows WLAN scan failed.":error.Trim());
            var rows=new List<WifiNetworkReading>();string ssid="",auth="",encryption="",radio="";
            foreach(var raw in output.Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries))
            {
                var line=raw.Trim();var m=Regex.Match(line,@"^SSID\s+\d+\s*:\s*(.*)$",RegexOptions.IgnoreCase);
                if(m.Success){ssid=m.Groups[1].Value.Trim();auth="";encryption="";radio="";continue;}
                m=Regex.Match(line,@"^Authentication\s*:\s*(.*)$",RegexOptions.IgnoreCase);if(m.Success){auth=m.Groups[1].Value.Trim();continue;}
                m=Regex.Match(line,@"^Encryption\s*:\s*(.*)$",RegexOptions.IgnoreCase);if(m.Success){encryption=m.Groups[1].Value.Trim();continue;}
                m=Regex.Match(line,@"^Radio type\s*:\s*(.*)$",RegexOptions.IgnoreCase);if(m.Success){radio=m.Groups[1].Value.Trim();continue;}
                m=Regex.Match(line,@"^BSSID\s+\d+\s*:\s*(.*)$",RegexOptions.IgnoreCase);if(m.Success){rows.Add(new(ssid,m.Groups[1].Value.Trim(),0,0,radio,auth,encryption));continue;}
                m=Regex.Match(line,@"^Signal\s*:\s*(\d+)%",RegexOptions.IgnoreCase);if(m.Success&&rows.Count>0){var last=rows[^1];rows[^1]=last with{Signal=int.Parse(m.Groups[1].Value)};continue;}
                m=Regex.Match(line,@"^Channel\s*:\s*(\d+)",RegexOptions.IgnoreCase);if(m.Success&&rows.Count>0){var last=rows[^1];rows[^1]=last with{Channel=int.Parse(m.Groups[1].Value)};}
            }
                if(rows.Count==0)return (rows.ToArray(),"No nearby Wi-Fi networks returned. Check that Wi-Fi is enabled and Windows WLAN AutoConfig is running. On non-English Windows, scan parsing may be unavailable.");
                return (rows.OrderByDescending(x=>x.Signal).Take(100).ToArray(),$"Found {rows.Count} access-point signals · Windows WLAN scan");
            }
            catch (OperationCanceledException)
            {
                try { if(!process.HasExited) process.Kill(entireProcessTree:true); } catch { }
                try { await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                throw;
            }
        }
        catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested){return (Array.Empty<WifiNetworkReading>(),"Wi-Fi scan timed out.");}
        catch(OperationCanceledException){throw;}
        catch(Exception ex){return (Array.Empty<WifiNetworkReading>(),"Wi-Fi scan unavailable · "+ex.Message);}
    }
}
