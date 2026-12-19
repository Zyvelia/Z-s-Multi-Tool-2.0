using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace ZSystemMonitor;

internal record ProcessReading(int Pid,string Name,double? Cpu,long? Bytes,long? Started=null);
internal record DriveReading(string Name,long Total,long Free);
internal record NetworkAdapterReading(string Name,string Description,string Status,string Type,long Speed,double? Receive,double? Send,string IPv4,string Gateway,string Dns);
internal record GpuReading(string Name,double? Usage,double? Temperature,double? UsedMiB,double? TotalMiB);
internal record ConnectionReading(string Protocol,string Process,int Pid,string LocalAddress,int LocalPort,string RemoteAddress,int RemotePort,string State);
internal record AppTrafficReading(string Process,int Pid,double ReceiveBytesPerSecond,double SendBytesPerSecond,long TotalBytes);
internal record Sample(DateTimeOffset At,double? Cpu,double? Ram,ulong? RamUsed,ulong? RamTotal,double? Receive,double? Send,DriveReading[] Drives,ProcessReading[] Processes,GpuReading[] Gpus,string GpuStatus,NetworkAdapterReading[] Adapters,ConnectionReading[] Connections,AppTrafficReading[] AppTraffic,string TrafficStatus,HardwareSensorReading[] Sensors,string SensorStatus);
internal static class MonitorMath
{
    internal static double? Cpu(long previousIdle,long previousTotal,long idle,long total){var dt=total-previousTotal;var di=idle-previousIdle;return dt>0&&di>=0&&di<=dt?100.0*(dt-di)/dt:null;}
    internal static double? Rate(long previous,long current,double seconds)=>seconds>0&&previous>=0&&current>=previous?(current-previous)/seconds:null;
    internal static double? ProcessCpu(double previous,double current,double seconds,int logical)=>seconds>0&&logical>0&&current>=previous?Math.Clamp((current-previous)*100/(seconds*logical),0,100):null;
    internal static double? Number(string s)=>double.TryParse(s.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>=0?n:null;
    internal static GpuReading? ParseGpu(string line){var a=line.Split(',');if(a.Length<5)return null;var usage=Number(a[^4]);return new(string.Join(",",a.Take(a.Length-4)).Trim(),usage is <=100?usage:null,Number(a[^3]),Number(a[^2]),Number(a[^1]));}
    internal static string Bytes(double? n){if(n is not double d)return "—";string[] u={"B","KiB","MiB","GiB","TiB"};int i=0;while(d>=1024&&i<u.Length-1){d/=1024;i++;}return $"{d:0.0} {u[i]}";}
}
internal sealed class Sampler
{
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus{public uint Length,Load;public ulong TotalPhys,AvailPhys,TotalPage,AvailPage,TotalVirtual,AvailVirtual,AvailExtended;}
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus state);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    private (long Idle,long Total)? previousCpu;
    private Dictionary<string,(long Rx,long Tx)> network=new();
    private Dictionary<(int,long),double> processes=new();
    private double? netTime,processTime;
    private readonly EtwNetworkTraffic traffic = new();
    private readonly HardwareSensors sensors = new();
    private GpuReading[] gpu=Array.Empty<GpuReading>();private string gpuStatus="NVIDIA probe disabled";private double gpuAt=-1000;
    internal void Dispose(){traffic.Dispose();sensors.Dispose();}
    internal void RefreshSensors()=>sensors.Invalidate();
    internal static string Hardware(){string cpu="CPU name unavailable";try{cpu=Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",cpu)?.ToString()?.Trim()??cpu;}catch{}return $"{cpu}  ·  {Environment.ProcessorCount} logical processors  ·  {RuntimeInformation.OSDescription}  ·  {RuntimeInformation.OSArchitecture}";}
    private static double Clock()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
    internal async Task<Sample> Read(bool probe,CancellationToken ct,bool includeProcesses=true,bool includeConnections=false,bool includeSensors=false){
        ct.ThrowIfCancellationRequested();double? cpu=null,ram=null,rx=null,tx=null;ulong? used=null,total=null;
        try{if(GetSystemTimes(out var idle,out var kernel,out var user)){long t=kernel+user;if(previousCpu is {} p)cpu=MonitorMath.Cpu(p.Idle,p.Total,idle,t);previousCpu=(idle,t);}else previousCpu=null;}catch{previousCpu=null;}
        try{var m=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref m)&&m.TotalPhys>0&&m.AvailPhys<=m.TotalPhys){total=m.TotalPhys;used=m.TotalPhys-m.AvailPhys;ram=100.0*used.Value/total.Value;}}catch{}
        var drives=new List<DriveReading>();try{foreach(var d in DriveInfo.GetDrives()){ct.ThrowIfCancellationRequested();try{if(d.DriveType==DriveType.Fixed&&d.IsReady&&d.TotalSize>0)drives.Add(new(d.Name,d.TotalSize,d.TotalFreeSpace));}catch{}}}catch(OperationCanceledException){throw;}catch{}
        double now=Clock();var nextNet=new Dictionary<string,(long Rx,long Tx)>();var adapters=new List<NetworkAdapterReading>();try{foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;try{var v=n.GetIPStatistics();if(n.OperationalStatus==OperationalStatus.Up)nextNet[n.Id]=(v.BytesReceived,v.BytesSent);double? ar=null,at=null;if(n.OperationalStatus==OperationalStatus.Up&&netTime is double previousNetTime&&now>previousNetTime&&network.TryGetValue(n.Id,out var prev)){ar=MonitorMath.Rate(prev.Rx,v.BytesReceived,now-previousNetTime);at=MonitorMath.Rate(prev.Tx,v.BytesSent,now-previousNetTime);}var ip=n.GetIPProperties();string ipv4=string.Join(", ",ip.UnicastAddresses.Where(a=>a.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).Select(a=>a.Address.ToString()));string gateway=string.Join(", ",ip.GatewayAddresses.Select(a=>a.Address.ToString()).Where(a=>!string.IsNullOrWhiteSpace(a)));string dns=string.Join(", ",ip.DnsAddresses.Select(a=>a.ToString()));adapters.Add(new(n.Name,n.Description,n.OperationalStatus.ToString(),n.NetworkInterfaceType.ToString(),n.Speed,ar,at,ipv4,gateway,dns));}catch{}}if(netTime is double nt&&now>nt){double r=0,s=0;int count=0;foreach(var (id,v) in nextNet){if(network.TryGetValue(id,out var prev)&&MonitorMath.Rate(prev.Rx,v.Rx,now-nt) is double a&&MonitorMath.Rate(prev.Tx,v.Tx,now-nt) is double b){r+=a;s+=b;count++;}}if(count>0){rx=r;tx=s;}}}catch{}network=nextNet;netTime=now;
        var rows=new List<ProcessReading>();if(includeProcesses){var nextProcesses=new Dictionary<(int,long),double>();now=Clock();Process[] all;try{all=Process.GetProcesses();}catch{all=Array.Empty<Process>();}
        try{foreach(var p in all){ct.ThrowIfCancellationRequested();int id;string name;try{id=p.Id;name=p.ProcessName;}catch{continue;}if(id==0)continue;long? bytes=null,started=null;double? pc=null;try{bytes=p.WorkingSet64;}catch{}try{var key=(id,p.StartTime.ToUniversalTime().Ticks);started=key.Item2;double seconds=p.TotalProcessorTime.TotalSeconds;nextProcesses[key]=seconds;if(processTime is double pt&&processes.TryGetValue(key,out var old))pc=MonitorMath.ProcessCpu(old,seconds,now-pt,Environment.ProcessorCount);}catch{}rows.Add(new(id,name,pc,bytes,started));}}finally{foreach(var p in all)p.Dispose();}processes=nextProcesses;processTime=now;}else{processes.Clear();processTime=null;}
        if(!probe){gpu=Array.Empty<GpuReading>();gpuStatus="NVIDIA probe disabled";gpuAt=-1000;}else if(Clock()-gpuAt>=5){(gpu,gpuStatus)=await ProbeGpu(ct).ConfigureAwait(false);gpuAt=Clock();}
        var connections=includeConnections?await Task.Run(ReadConnections,ct).ConfigureAwait(false):Array.Empty<ConnectionReading>();
        if(includeConnections) traffic.Start();
        var appTraffic=includeConnections?traffic.Snapshot():Array.Empty<AppTrafficReading>();
        var sensorSnapshot=includeSensors?sensors.Read():new HardwareSensorSnapshot(Array.Empty<HardwareSensorReading>(),"Open Sensors to collect live hardware readings.");
        return new(DateTimeOffset.Now,cpu,ram,used,total,rx,tx,drives.ToArray(),rows.ToArray(),gpu,gpuStatus,adapters.ToArray(),connections,appTraffic,traffic.Status,sensorSnapshot.Readings,sensorSnapshot.Status);
    }
    [StructLayout(LayoutKind.Sequential)] private struct TcpOwnerPidRow{public uint State,LocalAddress,LocalPort,RemoteAddress,RemotePort,Pid;}
    [StructLayout(LayoutKind.Sequential)] private struct UdpOwnerPidRow{public uint LocalAddress,LocalPort,Pid;}
    [DllImport("iphlpapi.dll",SetLastError=true)] private static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int tableClass,uint reserved);
    [DllImport("iphlpapi.dll",SetLastError=true)] private static extern uint GetExtendedUdpTable(IntPtr table,ref int size,bool order,int family,int tableClass,uint reserved);
    private static int Port(uint value)=>System.Net.IPAddress.NetworkToHostOrder(unchecked((short)(value&0xffff)))&0xffff;
    private static string Address(uint value)=>new System.Net.IPAddress(BitConverter.GetBytes(value)).ToString();
    private static ConnectionReading[] ReadConnections(){
        var rows=new List<ConnectionReading>();var names=new Dictionary<int,string>();
        string Name(uint pid){int id=unchecked((int)pid);if(names.TryGetValue(id,out var n))return n;try{using var p=Process.GetProcessById(id);n=p.ProcessName;}catch{n="Unknown process";}names[id]=n;return n;}
        IntPtr buffer=IntPtr.Zero;
        try{int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,5,0);if(size>0&&size<16*1024*1024){buffer=Marshal.AllocHGlobal(size);if(GetExtendedTcpTable(buffer,ref size,false,2,5,0)==0){int count=Marshal.ReadInt32(buffer);int stride=Marshal.SizeOf<TcpOwnerPidRow>();IntPtr row=IntPtr.Add(buffer,4);for(int i=0;i<Math.Min(count,65536);i++,row=IntPtr.Add(row,stride)){var r=Marshal.PtrToStructure<TcpOwnerPidRow>(row);rows.Add(new("TCP",Name(r.Pid),unchecked((int)r.Pid),Address(r.LocalAddress),Port(r.LocalPort),Address(r.RemoteAddress),Port(r.RemotePort),r.State switch{1=>"Closed",2=>"Listen",3=>"Syn sent",4=>"Syn received",5=>"Established",6=>"Fin wait 1",7=>"Fin wait 2",8=>"Close wait",9=>"Closing",10=>"Last ACK",11=>"Time wait",12=>"Delete TCB",_=>"Unknown"}));}}}}catch{}finally{if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);buffer=IntPtr.Zero;}
        try{int size=0;GetExtendedUdpTable(IntPtr.Zero,ref size,false,2,1,0);if(size>0&&size<16*1024*1024){buffer=Marshal.AllocHGlobal(size);if(GetExtendedUdpTable(buffer,ref size,false,2,1,0)==0){int count=Marshal.ReadInt32(buffer);int stride=Marshal.SizeOf<UdpOwnerPidRow>();IntPtr row=IntPtr.Add(buffer,4);for(int i=0;i<Math.Min(count,65536);i++,row=IntPtr.Add(row,stride)){var r=Marshal.PtrToStructure<UdpOwnerPidRow>(row);rows.Add(new("UDP",Name(r.Pid),unchecked((int)r.Pid),Address(r.LocalAddress),Port(r.LocalPort),"—",0,"Listening"));}}}}catch{}finally{if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);}
        return rows.OrderBy(x=>x.Protocol).ThenBy(x=>x.Process,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.LocalPort).Take(2000).ToArray();
    }
    private static async Task<(GpuReading[],string)> ProbeGpu(CancellationToken ct){
        string[] candidates={Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"NVIDIA Corporation","NVSMI","nvidia-smi.exe")};
        string? exe=candidates.FirstOrDefault(p=>Path.IsPathFullyQualified(p)&&File.Exists(p));if(exe==null)return (Array.Empty<GpuReading>(),"NVIDIA driver tool not found in standard locations");
        try{var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};info.ArgumentList.Add("--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total");info.ArgumentList.Add("--format=csv,noheader,nounits");using var p=Process.Start(info);if(p==null)return (Array.Empty<GpuReading>(),"NVIDIA probe unavailable");using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(2));var output=p.StandardOutput.ReadToEndAsync(timeout.Token);var error=p.StandardError.ReadToEndAsync(timeout.Token);try{await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false);var raw=await output.ConfigureAwait(false);await error.ConfigureAwait(false);if(p.ExitCode!=0)return (Array.Empty<GpuReading>(),"NVIDIA driver query failed");var list=raw.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(MonitorMath.ParseGpu).OfType<GpuReading>().Where(g=>g.Name.Length>0).Take(16).ToArray();return (list,list.Length>0?"NVIDIA driver telemetry · refreshed about every 5 seconds":"No NVIDIA telemetry returned");}catch(OperationCanceledException){try{if(!p.HasExited)p.Kill();}catch{}ct.ThrowIfCancellationRequested();return (Array.Empty<GpuReading>(),"NVIDIA probe timed out");}}
        catch(OperationCanceledException){throw;}catch{return (Array.Empty<GpuReading>(),"NVIDIA telemetry unavailable");}
    }
}
