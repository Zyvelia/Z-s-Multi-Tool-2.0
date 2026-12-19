using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
namespace ZAiChat;
public sealed record ChatMessage(string Role,string Content);
public sealed class Conversation
{
    public string Id{get;set;}=Guid.NewGuid().ToString("N");
    public string Title{get;set;}="New conversation";
    public List<ChatMessage> Messages{get;set;}=new();
    public override string ToString()=>Title;
}
public sealed class ChatData
{
    public string Provider{get;set;}="Ollama";
    public string Endpoint{get;set;}="http://127.0.0.1:11434";
    public string Model{get;set;}="";
    public string SystemPrompt{get;set;}="";
    public int MaxTokens{get;set;}=2048;
    public List<Conversation> Chats{get;set;}=new();
}
public sealed class ChatStore
{
    public const long MaxBytes=16*1024*1024;
    private readonly string path;
    public bool Writable{get;private set;}=true;
    public string Warning{get;private set;}="";
    public ChatStore(string path)=>this.path=path;
    public ChatData Load(){try{if(!File.Exists(path))return new();if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException();var data=JsonSerializer.Deserialize<ChatData>(File.ReadAllText(path))??throw new InvalidDataException();if(data.Chats==null||data.Chats.Count>100||data.Chats.Any(c=>c==null||string.IsNullOrWhiteSpace(c.Id)||c.Title==null||c.Messages==null||c.Messages.Count>200||c.Messages.Any(m=>m==null||m.Content==null||m.Content.Length>120000||m.Role is not ("user" or "assistant"))))throw new InvalidDataException();if(data.Chats.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()!=data.Chats.Count)throw new InvalidDataException();return data;}catch{Writable=false;Warning="Chat history could not be loaded. Original file preserved; this session will not overwrite it.";return new();}}
    public void Save(ChatData data){if(!Writable)return;var bytes=JsonSerializer.SerializeToUtf8Bytes(data);if(bytes.Length>MaxBytes)throw new InvalidDataException("History limit reached. Export or delete older chats.");Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}
// Request-only image data. Never serialize this into ChatData or ChatMessage.
public sealed class ChatImage
{
    public const int MaxFileBytes=2*1024*1024,MaxRequestBytes=4*1024*1024,MaxImages=4,MaxDraftBytes=16*1024*1024;
    public string MimeType{get;} public string Base64{get;} public int ByteCount{get;} public int Width{get;} public int Height{get;}
    private ChatImage(byte[] bytes,string mime,int width,int height){MimeType=mime;Base64=Convert.ToBase64String(bytes);ByteCount=bytes.Length;Width=width;Height=height;}
    public static ChatImage FromBytes(byte[] bytes){
        if(bytes.Length<24||bytes.Length>MaxFileBytes)throw new ArgumentException("Image must be a PNG or JPEG up to 2 MiB.");
        int w=0,h=0;string mime;
        if(bytes.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})&&bytes.AsSpan(8,8).SequenceEqual(new byte[]{0,0,0,13,73,72,68,82})){
            mime="image/png";w=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16,4));h=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20,4));
        }else if(bytes[0]==255&&bytes[1]==216){
            mime="image/jpeg";int i=2;
            while(i<bytes.Length){if(bytes[i++]!=255)break;while(i<bytes.Length&&bytes[i]==255)i++;if(i>=bytes.Length)break;int marker=bytes[i++];if(marker==0xDA||marker==0xD9)break;if(marker==0x01||marker is >=0xD0 and <=0xD7)continue;if(i+2>bytes.Length)break;int length=(bytes[i]<<8)|bytes[i+1];if(length<2||length>bytes.Length-i)break;
                if(marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF){if(length>=8){h=(bytes[i+3]<<8)|bytes[i+4];w=(bytes[i+5]<<8)|bytes[i+6];}break;}i+=length;}
        }else throw new ArgumentException("Only PNG and JPEG images are supported.");
        if(w<=0||h<=0||w>4096||h>4096||(long)w*h>12_000_000)throw new ArgumentException("Image dimensions must be valid, at most 4096 per side and 12 megapixels.");
        return new(bytes,mime,w,h);
    }
    public static void ValidateBatch(IReadOnlyList<ChatImage> images){if(images.Count>MaxImages||images.Any(i=>i==null)||images.Sum(i=>(long)i.ByteCount)>MaxRequestBytes)throw new ArgumentException("Attach up to four images, 4 MiB total.");}
}
public sealed class ChatApi : IDisposable
{
    public const int MaxContext=120000,MaxResponse=100000;
    private readonly HttpClient http;
    public ChatApi(HttpMessageHandler? handler=null){http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan};}
    public static Uri ValidateEndpoint(string endpoint){if(!Uri.TryCreate(endpoint.Trim().TrimEnd('/')+"/",UriKind.Absolute,out var u)||u.Scheme is not ("http" or "https")||!string.IsNullOrEmpty(u.UserInfo)||!string.IsNullOrEmpty(u.Query)||!string.IsNullOrEmpty(u.Fragment)||(!u.IsLoopback&&u.Scheme!="https"))throw new ArgumentException("Use HTTPS for remote providers or HTTP on localhost only. No URL credentials, query or fragment.");return u;}
    private static HttpRequestMessage Request(HttpMethod method,Uri root,string route,string key){var r=new HttpRequestMessage(method,new Uri(root,route));if(!string.IsNullOrWhiteSpace(key))r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key.Trim());return r;}
    private static void Check(HttpResponseMessage r){if(!r.IsSuccessStatusCode)throw new InvalidOperationException($"Provider returned HTTP {(int)r.StatusCode}. Check endpoint, model and API key.");}
    public async Task<string[]> ModelsAsync(string provider,string endpoint,string key,CancellationToken token){var root=ValidateEndpoint(endpoint);using var r=Request(HttpMethod.Get,root,provider=="Ollama"?"api/tags":"models",key);using var response=await http.SendAsync(r,HttpCompletionOption.ResponseHeadersRead,token);Check(response);using var stream=await response.Content.ReadAsStreamAsync(token);using var buf=new MemoryStream();var block=new byte[8192];int n;while((n=await stream.ReadAsync(block.AsMemory(),token))>0){if(buf.Length+n>2*1024*1024)throw new InvalidDataException("Model list too large.");buf.Write(block,0,n);}using var doc=JsonDocument.Parse(buf.ToArray());var field=provider=="Ollama"?"models":"data";if(!doc.RootElement.TryGetProperty(field,out var models)||models.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Unexpected model list.");return models.EnumerateArray().Select(m=>m.TryGetProperty(provider=="Ollama"?"name":"id",out var name)&&name.ValueKind==JsonValueKind.String?name.GetString():null).Where(m=>!string.IsNullOrWhiteSpace(m)&&m.Length<=200).Select(m=>m!).Distinct().OrderBy(m=>m).Take(1000).ToArray();}
    public static List<ChatMessage> Context(IEnumerable<ChatMessage> history,string system){var result=new List<ChatMessage>();int used=system.Length;if(used>8000)throw new ArgumentException("System prompt is limited to 8,000 characters.");foreach(var m in history.Reverse()){if(m.Content.Length+used>MaxContext){if(result.Count==0)throw new ArgumentException("Message exceeds context limit.");break;}result.Add(m);used+=m.Content.Length;if(result.Count>=80)break;}result.Reverse();if(result.Count>1&&result[0].Role=="assistant")result.RemoveAt(0);if(system.Length>0)result.Insert(0,new("system",system));return result;}
    private static object[] BuildMessages(bool local,List<ChatMessage> context,IReadOnlyList<ChatImage>? images){
        var messages=context.Select(m=>(object)new{role=m.Role,content=m.Content}).ToArray();
        if(images==null||images.Count==0)return messages;
        ChatImage.ValidateBatch(images);
        if(context.Count==0||context[^1].Role!="user")throw new ArgumentException("Images must accompany the latest user message.");
        var last=context[^1];
        if(local)messages[^1]=new{role=last.Role,content=last.Content,images=images.Select(i=>i.Base64).ToArray()};
        else{
            var parts=new List<object>{new{type="text",text=last.Content}};
            parts.AddRange(images.Select(i=>(object)new{type="image_url",image_url=new{url="data:"+i.MimeType+";base64,"+i.Base64}}));
            messages[^1]=new{role=last.Role,content=parts};
        }
        return messages;
    }
    public async Task StreamAsync(string provider,string endpoint,string model,string key,string system,IEnumerable<ChatMessage> history,int maxTokens,Action<string> onDelta,CancellationToken token,IReadOnlyList<ChatImage>? images=null){var root=ValidateEndpoint(endpoint);if(string.IsNullOrWhiteSpace(model)||model.Length>200)throw new ArgumentException("Enter or select a model.");if(maxTokens<128||maxTokens>8192)throw new ArgumentException("Output token limit must be 128–8192.");bool local=provider=="Ollama";var messages=BuildMessages(local,Context(history,system),images);object payload=local?new{model,messages,stream=true,options=new{num_predict=maxTokens}}:new{model,messages,stream=true,max_tokens=maxTokens};using var req=Request(HttpMethod.Post,root,local?"api/chat":"chat/completions",key);req.Content=new StringContent(JsonSerializer.Serialize(payload),Encoding.UTF8,"application/json");using var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token);if(images is {Count:>0}&&((int)res.StatusCode is 400 or 415 or 422))throw new InvalidOperationException($"Provider rejected image request (HTTP {(int)res.StatusCode}). Check that the selected model and endpoint support vision, and reattach images to retry.");Check(res);using var stream=await res.Content.ReadAsStreamAsync(token);using var reader=new StreamReader(stream,Encoding.UTF8);int count=0;bool finished=false;while(true){var line=await reader.ReadLineAsync(token);if(line==null)break;if(line.Length>MaxResponse*2)throw new InvalidDataException("Provider returned an oversized stream event.");if(string.IsNullOrWhiteSpace(line))continue;if(!local){if(!line.StartsWith("data:",StringComparison.Ordinal))continue;line=line[5..].Trim();if(line=="[DONE]"){finished=true;break;}}using var doc=JsonDocument.Parse(line);var j=doc.RootElement;if(j.TryGetProperty("error",out _))throw new InvalidOperationException("Provider reported a streaming error.");string? delta=null;if(local){if(j.TryGetProperty("message",out var msg)&&msg.TryGetProperty("content",out var text)&&text.ValueKind==JsonValueKind.String)delta=text.GetString();finished=j.TryGetProperty("done",out var done)&&done.ValueKind==JsonValueKind.True;}else if(j.TryGetProperty("choices",out var choices)&&choices.ValueKind==JsonValueKind.Array&&choices.GetArrayLength()>0){var c=choices[0];if(c.TryGetProperty("delta",out var d)&&d.TryGetProperty("content",out var text)&&text.ValueKind==JsonValueKind.String)delta=text.GetString();if(c.TryGetProperty("finish_reason",out var reason)&&reason.ValueKind==JsonValueKind.String)finished=true;}if(!string.IsNullOrEmpty(delta)){count+=delta.Length;if(count>MaxResponse)throw new InvalidDataException("Response length limit reached.");onDelta(delta);}if(local&&finished)break;}if(!finished)throw new InvalidDataException("Provider stream ended before completion. Partial response retained.");}
    public void Dispose()=>http.Dispose();
}
