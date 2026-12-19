using ZSystemMonitor;
void Check(bool condition,string name){if(!condition)throw new Exception(name);}
Check(MonitorMath.Cpu(20,100,70,200)==50,"CPU delta");
Check(MonitorMath.Cpu(20,100,20,100)==null,"No elapsed CPU ticks");
Check(MonitorMath.Cpu(50,100,40,200)==null,"CPU counter reset");
Check(MonitorMath.Rate(100,300,2)==100,"Network rate");
Check(MonitorMath.Rate(300,100,2)==null,"Network reset");
Check(MonitorMath.ProcessCpu(1,3,1,4)==50,"Process machine normalization");
Check(MonitorMath.ProcessCpu(3,1,1,4)==null,"Process reset");
Check(MonitorMath.ProcessCpu(1,2,0,4)==null,"Zero time");
var g=MonitorMath.ParseGpu("NVIDIA Example, 42, 65, 1024, 8192");
Check(g?.Usage==42&&g.Temperature==65&&g.TotalMiB==8192,"NVIDIA telemetry parse");
Check(MonitorMath.ParseGpu("Example, N/A, [Not Supported], N/A, 8192")?.Temperature==null,"Unsupported telemetry");
Check(MonitorMath.ParseGpu("malformed")==null,"Malformed telemetry");
Check(MonitorMath.Bytes(null)=="—","Unavailable display");
var adapter=new NetworkAdapterReading("Ethernet","Test adapter","Up","Ethernet",1_000_000_000,125_000,64_000,"192.168.1.20","192.168.1.1","1.1.1.1");
Check(adapter.Status=="Up"&&adapter.IPv4=="192.168.1.20"&&adapter.Receive==125_000,"Network adapter telemetry model");
Console.WriteLine("PASS: CPU deltas, network rates, adapter telemetry model, normalized process readings and GPU parse fixtures");
