using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using ZQuickSend;
static void Check(bool result,string message){if(!result)throw new Exception(message);}
static void Reject(string name){try{TransferRules.Name(name);}catch(InvalidDataException){return;}throw new Exception("Unsafe name accepted: "+name);}
foreach(var invalid in new[]{"../file","..\\file","C:secret","CON.txt","LPT1","COM¹.txt","bad.","bad ",".","", "bad\nfile", "foo/bar"})Reject(invalid);
Check(TransferRules.Name("hello 世界.zip")=="hello 世界.zip","Unicode filename");
var token=TransferRules.Token();Check(token.Length==48&&TransferRules.Matches(token,token)&&!TransferRules.Matches(token,TransferRules.Token()),"Token matching");
byte[] bytes=Enumerable.Range(0,400000).Select(i=>(byte)i).ToArray();using var output=new MemoryStream();long progress=0;
await TransferRules.Copy(new MemoryStream(bytes),output,bytes.Length,n=>progress=n,CancellationToken.None);Check(output.ToArray().SequenceEqual(bytes)&&progress==bytes.Length,"Exact streamed bytes and progress");
try{await TransferRules.Copy(new MemoryStream(new byte[1]),new MemoryStream(),2,_=>{},CancellationToken.None);throw new Exception("Incomplete accepted");}catch(EndOfStreamException){}
using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();try{await TransferRules.Copy(new MemoryStream(bytes),new MemoryStream(),bytes.Length,_=>{},cancelled.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}}
var sample=new ActiveTransfer("Sent","test.bin",100);sample.Update(50);var reading=sample.Reading();Check(reading.Percent==50&&reading.Bytes==50&&reading.Rate>=0,"Progress snapshot");sample.Update(100);Check(sample.Reading().Label.Contains("Finishing"),"Full bytes is not completed");
string dir=Path.Combine(Path.GetTempPath(),"zqs-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{string first=Path.Combine(dir,"same.txt"),tmp=Path.Combine(dir,"temp.part");File.WriteAllText(first,"original");File.WriteAllText(tmp,"new");var final=TransferRules.Commit(tmp,dir,"same.txt");Check(final!=first&&File.ReadAllText(first)=="original"&&File.ReadAllText(final)=="new","Duplicate preserved");var history=new TransferHistory(Path.Combine(dir,"history.json"));history.Add(new(DateTimeOffset.Now,"Received","same.txt",3,"Completed"));Check(new TransferHistory(Path.Combine(dir,"history.json")).Snapshot().Length==1,"History persisted");
    if(args.Contains("--http")){
        // Explicit opt-in: HttpListener loopback may need a Windows URL reservation.
        var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        using var server=new TransferServer(IPAddress.Loopback,port,dir,history,"<!doctype html><title>Test</title>");
        using var client=new HttpClient(new HttpClientHandler{UseProxy=false,CookieContainer=new CookieContainer()}){BaseAddress=new Uri(server.BaseUrl)};
        Check((await client.GetAsync("files")).StatusCode==HttpStatusCode.Unauthorized,"Unauthenticated list denied");
        using(var auth=new HttpRequestMessage(HttpMethod.Post,"auth")){auth.Headers.Add("X-QuickSend","1");auth.Headers.Add("X-Pair-Token",server.PairUrl.Split('#')[1]);Check((await client.SendAsync(auth)).IsSuccessStatusCode,"Pairing");}
        using(var upload=new HttpRequestMessage(HttpMethod.Post,"upload")){upload.Headers.Add("X-QuickSend","1");upload.Headers.Add("X-File-Name","payload.bin");upload.Content=new ByteArrayContent(bytes);Check((await client.SendAsync(upload)).IsSuccessStatusCode,"Upload success");}
        Check(File.ReadAllBytes(Path.Combine(dir,"payload.bin")).SequenceEqual(bytes),"Upload integrity");
        Check(server.Share(Path.Combine(dir,"payload.bin")),"First share");Check(!server.Share(Path.Combine(dir,"payload.bin")),"Duplicate share not added");using var list=JsonDocument.Parse(await client.GetStringAsync("files"));var id=list.RootElement[0].GetProperty("id").GetString();Check((await client.GetByteArrayAsync("download/"+id)).SequenceEqual(bytes),"Download integrity");
        server.Remove(id!);Check((await client.GetAsync("download/"+id)).StatusCode==HttpStatusCode.NotFound,"Unshare revokes download");
        using(var bad=new HttpRequestMessage(HttpMethod.Post,"upload")){bad.Headers.Add("X-QuickSend","1");bad.Headers.Add("X-File-Name","..%2Fescape.txt");bad.Content=new ByteArrayContent(bytes);Check((await client.SendAsync(bad)).StatusCode==HttpStatusCode.BadRequest,"Traversal rejected");}
        server.Dispose();Check(!server.Running,"Session stopped");Console.WriteLine("PASS: HTTP authentication, upload/download round-trip, traversal rejection, unsharing and stop.");
    }
    Console.WriteLine("PASS: filename validation, pairing secret, streamed copy, cancellation, duplicate preservation and history.");
}finally{Directory.Delete(dir,true);}
