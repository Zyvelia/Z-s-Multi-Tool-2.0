using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using ZMultiTool;
using ZPublisherStudio;
string root=Path.Combine(Path.GetTempPath(),"zmarket-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
void Assert(bool value,string message){if(!value)throw new Exception(message);}
void Reject(Action action){try{action();}catch(Exception e) when(e is IOException or InvalidDataException or CryptographicException or ArgumentException or JsonException or InvalidOperationException or KeyNotFoundException){return;}throw new Exception("Invalid operation accepted.");}
try{
 string path=Path.Combine(root,"emulator-1.0.0.zmod");byte[] data=System.Text.Encoding.UTF8.GetBytes("not an executable, test fixture only");
 using(var z=ZipFile.Open(path,ZipArchiveMode.Create)){var m=new{id="emulator",name="Emulator",category="Gaming",version="1.0.0",sdk=1,runtime="dotnet-wpf",entry="ZEmulator.dll",type="ZEmulator.EmulatorModule",package_format="zmod-dotnet-1",files=new Dictionary<string,string>{{"ZEmulator.dll",Convert.ToHexString(SHA256.HashData(data))}}};using(var s=z.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(s,m);using(var s=z.CreateEntry("payload/ZEmulator.dll").Open())s.Write(data);}
 string priv=Path.Combine(root,"private.pem"),pub=Path.Combine(root,"public.pem"),pass="test-only-passphrase";PublisherCore.Generate(priv,pub,pass);PublisherCore.Sign(path,priv,pass,"official");var p=PublisherCore.Verify(path,pub,"official");string url="https://github.com/example/repo/releases/download/emulator-v1.0.0/emulator-1.0.0.zmod";string index=Path.Combine(root,"index.json");PublisherCore.UpdateIndex(index,p,"official","stable",1,"test",url,url+".sig.json");string json=File.ReadAllText(index);var r=OnlineMarketplace.Parse(json).Single();var pin=OnlineMarketplace.CreatePin(r.Id,r.Publisher,File.ReadAllText(pub));var packages=new ModulePackages(root);var online=new OnlineMarketplace(root,packages);Assert(online.PinFor(r.Id)==null,"Unexpected trust");online.SetPin(pin);Assert(online.PinFor(r.Id)==pin,"Trust persistence");string sig=File.ReadAllText(path+".sig.json");OnlineMarketplace.Verify(r,pin,sig,p.Digest,p.Size);
 using(var other=ECDsa.Create(ECCurve.NamedCurves.nistP256)){var wrong=OnlineMarketplace.CreatePin(r.Id,r.Publisher,other.ExportSubjectPublicKeyInfoPem());Reject(()=>OnlineMarketplace.Verify(r,wrong,sig,p.Digest,p.Size));}
 Reject(()=>OnlineMarketplace.Verify(r,pin,sig,new string('0',64),p.Size));Reject(()=>OnlineMarketplace.Verify(r,pin,sig,p.Digest,p.Size+1));Reject(()=>OnlineMarketplace.Verify(r with{Version=new Version(2,0,0)},pin,sig,p.Digest,p.Size));Reject(()=>OnlineMarketplace.Verify(r,pin,sig.Replace("official","forged"),p.Digest,p.Size));Reject(()=>OnlineMarketplace.CreatePin(r.Id,r.Publisher,File.ReadAllText(priv)));Reject(()=>OnlineMarketplace.Parse(json.Replace("https://github.com/","http://github.com/")));Reject(()=>OnlineMarketplace.Parse(json.Replace("https://github.com/","https://example.invalid/")));Reject(()=>OnlineMarketplace.Parse(json.Replace("emulator-v1.0.0","emulator-v2.0.0")));Reject(()=>OnlineMarketplace.Parse("{\"modules\":[]}"));
 // Official key is independent of locally imported module pins.
 var official=OfficialPublisher.Create("official",File.ReadAllText(pub));
 using(var resource=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(official)))Assert(OfficialPublisher.Read(resource)==official,"Embedded resource round trip");
 Reject(()=>OfficialPublisher.Create("official",File.ReadAllText(priv)));
 using(var other=ECDsa.Create(ECCurve.NamedCurves.nistP384))Reject(()=>OfficialPublisher.Create("official",other.ExportSubjectPublicKeyInfoPem()));
 using(var resource=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(official with{Fingerprint=new string('0',64)})))Reject(()=>OfficialPublisher.Read(resource));
 string officialRoot=Path.Combine(root,"official-client");Directory.CreateDirectory(officialRoot);
 var bundled=new OnlineMarketplace(officialRoot,packages,official);
 Assert(bundled.ResolvePin(r)==pin,"Fresh client must trust official publisher without a PEM");
 Assert(bundled.ResolvePin(r with{Publisher="third-party"})==null,"Official trust cannot leak to third party");
 OnlineMarketplace.Verify(r,bundled.ResolvePin(r)!,sig,p.Digest,p.Size);
 using(var other=ECDsa.Create(ECCurve.NamedCurves.nistP256)){
   var conflicting=OnlineMarketplace.CreatePin(r.Id,r.Publisher,other.ExportSubjectPublicKeyInfoPem());bundled.SetPin(conflicting);
   Assert(bundled.ResolvePin(r)==pin,"Local pin cannot override embedded official key");
 }
 bundled.SetOfficialEnabled(r,false);Assert(bundled.ResolvePin(r)==null,"Official trust revocation must not fall back to local pin");
 var restarted=new OnlineMarketplace(officialRoot,packages,official);Assert(restarted.ResolvePin(r)==null,"Opt-out must persist");
 restarted.SetOfficialEnabled(r,true);Assert(restarted.ResolvePin(r)==pin,"Restore embedded official trust");
 Assert(restarted.ResolvePin(r with{Id="gaming-hub"})?.Fingerprint==official.Fingerprint,"New official modules require no import");
 // One approved public key can be reused for several explicitly selected modules.
 var extra=OnlineMarketplace.CreatePin("gaming-hub","official",pin.PublicKey);
 using(var another=ECDsa.Create(ECCurve.NamedCurves.nistP256)){
  var existing=OnlineMarketplace.CreatePin("notes","official",another.ExportSubjectPublicKeyInfoPem());
  online.SetPin(existing);Assert(online.ReusablePin("official")==null,"Conflicting publisher keys must not be silently reused");
  Assert(online.SetPins(pin,new[]{"gaming-hub","notes","gaming-hub"})==2,"Additional approval count");
  Assert(online.PinFor("gaming-hub")==extra&&online.PinFor("notes")==existing,"Additional approval overwrote existing trust");
  online.Revoke("notes");Assert(online.ReusablePin("official")?.Fingerprint==pin.Fingerprint,"Reuse saved key without PEM file");
  Assert(online.ReusablePin("other-publisher")==null,"Cross-publisher key reuse");
  Reject(()=>online.SetPins(pin,new[]{"../unsafe"}));Assert(online.PinFor("gaming-hub")==extra,"Invalid batch changed trust");
  online.Revoke("gaming-hub");Assert(online.PinFor("gaming-hub")==null&&online.PinFor(r.Id)==pin,"Independent module revocation");
 }
 var presentation=new ListingPresentation("https://raw.githubusercontent.com/example/repo/main/cover.png",new[]{"https://raw.githubusercontent.com/example/repo/main/screen.jpg"},"Example publisher",true,"New features");
 PublisherCore.EditListing(index,p.Id,"official","Updated description",presentation);var display=OnlineMarketplace.Parse(File.ReadAllText(index)).Single();Assert(display.Featured&&display.Description=="Updated description"&&display.Cover==presentation.Cover&&display.Screenshots.Count==1&&display.Category=="Gaming","Listing metadata round trip");Assert(display.Hash==r.Hash&&display.Url==r.Url&&display.SignatureUrl==r.SignatureUrl&&display.Version==r.Version,"Listing edit altered release identity");OnlineMarketplace.Verify(display,pin,sig,p.Digest,p.Size);
 Reject(()=>PublisherCore.EditListing(index,p.Id,"forged","test",presentation));Reject(()=>PublisherCore.EditListing(index,p.Id,"official","test",presentation with{Cover="http://localhost/cover.png"}));Assert(!OnlineMarketplace.ArtworkUrl("https://example.invalid/cover.png")&&!OnlineMarketplace.ArtworkUrl("https://raw.githubusercontent.com/example/repo/main/cover.svg"),"Unapproved artwork accepted");
 var malformed=File.ReadAllText(index).Replace(presentation.Cover,"https://example.invalid/cover.png");Assert(OnlineMarketplace.Parse(malformed).Single().Cover=="","Invalid cover should be ignored");
 var next=p with{Version="1.0.1"};string nextUrl="https://github.com/example/repo/releases/download/emulator-v1.0.1/emulator-1.0.1.zmod";PublisherCore.UpdateIndex(index,next,"official","beta",2,"test",nextUrl,nextUrl+".sig.json",presentation);Assert(OnlineMarketplace.Parse(File.ReadAllText(index)).Single(x=>x.Build==2).Changelog=="New features","Missing changelog");
 var catalog=OnlineMarketplace.Parse(File.ReadAllText(index));
 Assert(StorefrontBrowse.Latest(catalog,false).Single().Version==new Version(1,0,0),"Stable channel selection");
 Assert(StorefrontBrowse.Latest(catalog,true).Single().Version==new Version(1,0,1),"Beta channel selection");
 Assert(StorefrontBrowse.Matches(display,"OFFICIAL gaming")&&!StorefrontBrowse.Matches(display,"gaming missing-word"),"Multi-term matching");
 Assert(StorefrontBrowse.State(display,"0.9.0")=="Updates"&&StorefrontBrowse.State(display,"1.0.0")=="Installed"&&StorefrontBrowse.State(display,"Invalid / repair needed")=="Repair needed"&&StorefrontBrowse.State(display,"Checking inventory")=="Unknown"&&StorefrontBrowse.State(display,"Not installed")=="Available","Inventory classification");
 var browse=new[]{display with{Name="Zulu",PublishedAt="2026-11-20T00:00:00Z",Size=200},display with{Name="Alpha",PublishedAt="invalid",Size=100}};
 Assert(StorefrontBrowse.Sort(browse,"Newest release").First().Name=="Zulu"&&StorefrontBrowse.Sort(browse,"Smallest download").First().Name=="Alpha"&&StorefrontBrowse.Sort(browse,"Name A–Z").First().Name=="Alpha","Sort order");
 using(var prepared=packages.Prepare(path)){Assert(prepared.Digest==r.Hash&&prepared.Version==r.Version,"Prepared identity");packages.Commit(prepared);}Assert(packages.VersionOf(r.Id)=="1.0.0","Fixture installation");online.Revoke(r.Id);Assert(online.PinFor(r.Id)==null,"Revocation");Assert(packages.HasInstalled(r.Id),"Revocation removed installed files");Console.WriteLine("PASS: publisher/client signature interoperability, trusted key persistence, tampering and URL rejection, fixture installation and revocation.");
}finally{Directory.Delete(root,true);}
