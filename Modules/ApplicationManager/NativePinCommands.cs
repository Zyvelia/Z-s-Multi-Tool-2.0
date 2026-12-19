namespace ZApplicationManager;
// Native pins are deliberately independent of ZMT's policy. Never force or reset pins.
internal static class NativePinCommands {
 public static string[] Args(string operation,string id="",string source="winget",string? version=null){
  if(operation=="list")return new[]{"pin","list","--disable-interactivity"};
  if(operation is not ("freeze" or "gate" or "remove")||!WingetCatalog.ValidId(id)||id.Contains("...")||source!="winget")throw new ArgumentException("Select an exact community WinGet package ID.");
  var args=new List<string>{"pin",operation=="remove"?"remove":"add","--id",id,"--exact","--source",source,"--disable-interactivity"};
  if(operation=="freeze")args.Add("--blocking");
  if(operation=="gate"){
   if(!UpdatePolicy.ValidExact(version))throw new ArgumentException("Enter an exact package version, without wildcards.");
   args.AddRange(new[]{"--version",version!});
  }
  return args.ToArray();
 }
 public static string[] ExactUpgrade(string id,string version){
  if(!UpdatePolicy.ValidExact(version))throw new ArgumentException("Enter an exact version.");
  return AppInventory.Args("upgrade",id,"winget").Concat(new[]{"--version",version}).ToArray();
 }
}
