using System.Runtime.InteropServices;
namespace ZProcessCommander;
internal static class CpuTopology {
 [DllImport("kernel32.dll")]static extern ushort GetActiveProcessorGroupCount();
 [DllImport("kernel32.dll")]static extern uint GetActiveProcessorCount(ushort groupNumber);
 public static uint[] ReadGroups(){var n=GetActiveProcessorGroupCount();if(n==0||n>64)throw new InvalidOperationException("Processor topology unavailable.");var groups=Enumerable.Range(0,n).Select(i=>GetActiveProcessorCount((ushort)i)).ToArray();if(groups.Any(x=>x==0||x>64))throw new InvalidOperationException("Invalid processor group topology.");return groups;}
 public static string Describe(){var g=ReadGroups();return $"{g.Sum(x=>(long)x)} logical CPUs · {g.Length} Windows processor group(s) · "+string.Join(", ",g.Select((n,i)=>$"Group {i}: {n}"));}
 public static void ValidateMask(ulong mask,uint[] groups){if(groups.Length!=1)throw new InvalidOperationException("Affinity changes are disabled on multi-group systems until group-aware controls are available.");var count=groups[0];if(count==0||count>64||mask==0||(count<64&&(mask>>((int)count))!=0))throw new ArgumentException("Affinity mask selects unavailable logical CPUs.");}
}
