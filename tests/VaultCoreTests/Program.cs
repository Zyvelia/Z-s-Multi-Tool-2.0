using System.Security.Cryptography;
using ZSecureVault;
static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS: "+label);}
static void Reject<T>(Action f,string label) where T:Exception{try{f();}catch(T){Console.WriteLine("PASS: "+label);return;}throw new Exception("Expected rejection: "+label);}
string root=Path.Combine(Path.GetTempPath(),"zvault-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 string path=Path.Combine(root,"vault.zvault"),backup=Path.Combine(root,"backup.zvault");const string password="test-master-password-only";
 using var vault=new VaultStore(path);vault.Create(password);var entry=new VaultEntry(Guid.NewGuid(),"TEST ENTRY","test-user","secret-marker-123456","https://example.com","Test","test notes","GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ",true);
 vault.Save(new[]{entry});byte[] a=File.ReadAllBytes(path);Check(!System.Text.Encoding.UTF8.GetString(a).Contains(entry.Password),"no plaintext password marker in encrypted file");vault.Save(new[]{entry});Check(!a.AsSpan(24,12).SequenceEqual(File.ReadAllBytes(path).AsSpan(24,12)),"fresh nonce per save");vault.Export(backup);Check(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(backup)),"encrypted backup matches vault");Reject<IOException>(()=>vault.Export(backup),"backup never overwrites existing file");vault.Lock();Check(!vault.Unlocked&&vault.Entries.Count==0,"lock drops entries");Reject<CryptographicException>(()=>vault.Unlock("wrong password"),"wrong password rejected");Check(!vault.Unlocked,"wrong password leaves locked");vault.Unlock(password);Check(vault.Entries.Single()==entry,"encrypted round trip");vault.Lock();byte[] original=File.ReadAllBytes(path);var tampered=original.ToArray();tampered[^1]^=1;File.WriteAllBytes(path,tampered);Reject<CryptographicException>(()=>vault.Unlock(password),"ciphertext tampering rejected");File.WriteAllBytes(path,original);vault.Unlock(password);vault.Save(Array.Empty<VaultEntry>());vault.Lock();vault.Unlock(password);Check(vault.Entries.Count==0,"delete persists");using var restored=new VaultStore(backup);restored.Unlock(password);Check(restored.Entries.Single()==entry,"backup unlocks independently");
 vault.Save(new[]{entry});var beforeChange=File.ReadAllBytes(path);Reject<CryptographicException>(()=>vault.ChangePassword("incorrect", "replacement-password-123"),"wrong old password blocks change");Check(File.ReadAllBytes(path).SequenceEqual(beforeChange),"failed rekey leaves encrypted file unchanged");Reject<ArgumentException>(()=>vault.ChangePassword(password,"short"),"short replacement rejected");vault.ChangePassword(password,"replacement-password-123");Check(!beforeChange.AsSpan(8,16).SequenceEqual(File.ReadAllBytes(path).AsSpan(8,16)),"fresh salt after rekey");vault.Lock();Reject<CryptographicException>(()=>vault.Unlock(password),"old password rejected after rekey");vault.Unlock("replacement-password-123");Check(vault.Entries.Single()==entry,"rekey preserves entry");Check(restored.Entries.Single()==entry,"existing export unchanged");
 var weak=entry with{Id=Guid.NewGuid(),Title="weak",Password="abc",Totp=""};var reused=weak with{Id=Guid.NewGuid(),Title="reused"};var missing=entry with{Id=Guid.NewGuid(),Title="missing",Password="",Totp="invalid!"};var audit=VaultTools.Audit(new[]{weak,reused,missing,entry});Check(audit.Count==3&&audit.Take(2).All(x=>x.Flags.Contains("Reused password")&&x.Flags.Contains("Potentially weak password")),"offline weak/reuse checks");Check(audit.Single(x=>x.Id==missing.Id).Flags.Contains("Invalid authenticator secret"),"invalid authenticator detected");Check(audit.All(x=>!x.Flags.Any(f=>f.Contains(entry.Password))),"audit contains no passwords");
 Check(VaultTools.AssessPassword("").Score==0,"empty strength hint");Check(VaultTools.AssessPassword("aaaaaaaaaaaaaaaaaaaaaaaa").Score==1,"repetitive password flagged");Check(VaultTools.AssessPassword("long-unique-passphrase-for-testing").Score==4,"length heuristic");Check(VaultTools.AssessPassword("abc").Score==1,"short password flagged");
 long[] times={59,1111111109,1111111111,1234567890,2000000000,20000000000};string[] values={"94287082","07081804","14050471","89005924","69279037","65353130"};for(int i=0;i<times.Length;i++)Check(VaultTools.Totp(entry.Totp,times[i],8)==values[i],"RFC 6238 SHA1 vector "+i);
 // Countdown derives the code period and remaining time from one UTC sample.
 var boundary=DateTimeOffset.FromUnixTimeSeconds(60);
 var start=TotpCountdown.At(boundary);var before=TotpCountdown.At(boundary.AddMilliseconds(-1));
 Check(start.Seconds==30&&start.Fraction==1&&start.Period==2&&start.UnixSeconds==60,"TOTP ring refills at boundary");
 Check(before.Seconds==1&&before.Warning==2&&before.Period==1&&before.UnixSeconds==59,"TOTP ring agrees with previous code just before boundary");
 Check(TotpCountdown.At(boundary.AddSeconds(20)).Warning==1&&TotpCountdown.At(boundary.AddSeconds(25)).Warning==2,"TOTP countdown warning thresholds");
 Check(TotpCountdown.At(boundary.AddMilliseconds(500)).Remaining==29.5,"TOTP smooth fractional time");
 Check(TotpCountdown.At(boundary.ToOffset(TimeSpan.FromHours(-5)))==start,"TOTP timezone independence");
 for(int ms=0;ms<90000;ms+=37){var f=TotpCountdown.At(boundary.AddMilliseconds(ms));if(f.Period!=f.UnixSeconds/30||f.Fraction<=0||f.Fraction>1||f.Seconds<1||f.Seconds>30)throw new Exception("TOTP timeline alignment");}
 Check(true,"TOTP timeline alignment across three periods");
 Reject<FormatException>(()=>VaultTools.DecodeBase32("not a secret!"),"invalid Base32 rejected");var generated=VaultTools.Password();Check(generated.Length==24&&generated.Any(char.IsUpper)&&generated.Any(char.IsLower)&&generated.Any(char.IsDigit)&&generated.Any(c=>!char.IsLetterOrDigit(c)),"generator character classes");
 // Worker ownership and cancellation: no key is transferred until accepted.
 using(var attempt=new VaultAuthentication()){
  Check(await Task.Run(()=>attempt.Run(backup,password,false))==null,"background authentication succeeds");
  using var accepted=attempt.Take();Check(accepted!=null&&accepted.Unlocked&&accepted.Entries.Single()==entry,"verified store handed off once");
  Check(attempt.Take()==null,"verified state cannot be taken twice");
 }
 using(var rejected=new VaultAuthentication()){
  Check(await Task.Run(()=>rejected.Run(backup,"wrong password",false))!=null&&rejected.Take()==null,"wrong password produces no accepted state");
 }
 using(var discarded=new VaultAuthentication()){
  Check(await Task.Run(()=>discarded.Run(backup,password,false))==null,"worker completes before cancellation");
  discarded.Dispose();Check(discarded.Cancelled&&discarded.Take()==null,"late cancellation discards verified state");
 }
 using(var cancelled=new VaultAuthentication()){
  cancelled.Dispose();Check(await Task.Run(()=>cancelled.Run(backup,password,false))==null&&cancelled.Take()==null,"pre-cancelled worker cannot unlock");
 }
 using(var fresh=new VaultAuthentication()){
  var newPath=Path.Combine(root,"worker-created.zvault");Check(await Task.Run(()=>fresh.Run(newPath,password,true))==null,"background creation succeeds");
  using var accepted=fresh.Take();Check(accepted!=null&&accepted.Unlocked&&File.Exists(newPath),"created vault accepted");
 }
 // Password Studio: strict options, local random passphrases, and shared advisory assessment.
 for(int i=0;i<100;i++){
  string configured=PasswordStudio.Generate(new PasswordOptions(32,true,true,true,true,true,"", "Aa2!"));
  Check(configured.Length==32&&configured.Any(char.IsUpper)&&configured.Any(char.IsLower)&&configured.Any(char.IsDigit)&&configured.Any(c=>!char.IsLetterOrDigit(c))&&!configured.Any(c=>"Aa2!0O1Il|`'\"".Contains(c)),"configured random password respects all groups and exclusions");
 }
 var digitsOnly=PasswordStudio.Generate(new PasswordOptions(20,false,false,true,false,false));Check(digitsOnly.All(c=>c>='0'&&c<='9'),"digits-only mode");
 var custom=PasswordStudio.Generate(new PasswordOptions(32,false,false,false,false,false,"abc","b"));Check(custom.All(c=>c=='a'||c=='c'),"custom-only alphabet");
 Reject<ArgumentException>(()=>PasswordStudio.Generate(new PasswordOptions(12,false,false,false,false,false)),"empty alphabet rejected");
 Reject<ArgumentException>(()=>PasswordStudio.Generate(new PasswordOptions(12,false,false,true,false,false,"","0123456789")),"fully excluded required class rejected");
 Reject<ArgumentException>(()=>PasswordStudio.Generate(new PasswordOptions(7)),"invalid length rejected");
 Reject<ArgumentException>(()=>PasswordStudio.Generate(new PasswordOptions(12,Extra:"é")),"non-ASCII customization rejected");
 var phrase=PasswordStudio.Passphrase(6,"-");var phraseParts=phrase.Split('-');Check(phraseParts.Length==6&&phraseParts.All(w=>w.Length>=4&&w.Length<=8&&w.All(c=>c>='a'&&c<='z')),"six independently selected dictionary words");
 Check(PasswordStudio.Passphrase(12,"_",true).Split('_').All(w=>char.IsUpper(w[0])),"capitalized twelve-word passphrase");
 Reject<ArgumentException>(()=>PasswordStudio.Passphrase(5),"too few passphrase words rejected");
 foreach(var predictable in new[]{"Password123!","P@ssw0rd!123","abcabcabcabcabcabc","12345678901234567890","qwertyuiopasdfghjkl","AbCdEfGhIjKlMnOpQrStUvWxYz"})Check(VaultTools.AssessPassword(predictable).Score==1,"predictable password classified weak");
 Check(VaultTools.AssessPassword("R7!vT3#mQ9@wK2%zF8&sN4+x").Score==4,"long diverse password gets highest advisory tier");
 Check(VaultTools.Audit(new[]{entry with{Password="Password123!"}}).Single().Flags.Contains("Potentially weak password"),"audit uses shared strength assessment");
 // Restoration uses the original encrypted bytes; a different historical password is valid.
 vault.Lock(); restored.Lock();
 var prior=File.ReadAllBytes(path);var incoming=File.ReadAllBytes(backup);
 Reject<CryptographicException>(()=>VaultRecovery.Restore(path,backup,"wrong password"),"restore rejects incorrect backup password");
 Check(File.ReadAllBytes(path).SequenceEqual(prior),"wrong password preserves active file");
 var corrupt=Path.Combine(root,"tampered.zvault");var altered=incoming.ToArray();altered[^1]^=1;File.WriteAllBytes(corrupt,altered);
 Reject<CryptographicException>(()=>VaultRecovery.Restore(path,corrupt,password),"restore rejects tampered ciphertext");
 Check(File.ReadAllBytes(path).SequenceEqual(prior),"tampering preserves active file");
 Reject<ArgumentException>(()=>VaultRecovery.Restore(path,path,password),"active file cannot be selected directly");
 var tooShort=Path.Combine(root,"short.zvault");File.WriteAllBytes(tooShort,new byte[4]);
 Reject<InvalidDataException>(()=>VaultRecovery.Restore(path,tooShort,password),"short backup rejected");
 var tooLarge=Path.Combine(root,"large.zvault");using(var f=File.Create(tooLarge))f.SetLength(VaultStore.MaxBytes+1L);
 Reject<InvalidDataException>(()=>VaultRecovery.Restore(path,tooLarge,password),"oversized backup rejected");
 Check(!Directory.Exists(Path.Combine(root,"recovery")),"failed verification creates no recovery copies");
 var recovery=VaultRecovery.Restore(path,backup,password);
 Check(recovery!=null&&File.ReadAllBytes(recovery).SequenceEqual(prior),"pre-restore recovery preserves old bytes");
 Check(File.ReadAllBytes(path).SequenceEqual(incoming)&&File.ReadAllBytes(backup).SequenceEqual(incoming),"restored bytes match unchanged backup");
 vault.Unlock(password);Check(vault.Entries.Single()==entry,"restored entry and authenticator preserved");vault.Lock();
 using(var oldVault=new VaultStore(recovery!)){oldVault.Unlock("replacement-password-123");Check(oldVault.Entries.Single()==entry,"recovery copy retains previous master password");}
 File.WriteAllBytes(path,new byte[]{1,2,3});var damaged=VaultRecovery.Restore(path,backup,password);
 Check(damaged!=null&&File.ReadAllBytes(damaged).SequenceEqual(new byte[]{1,2,3}),"damaged current file preserved before recovery");
 var missingPath=Path.Combine(root,"missing.zvault");Check(VaultRecovery.Restore(missingPath,backup,password)==null&&File.ReadAllBytes(missingPath).SequenceEqual(incoming),"restore works when current vault is missing");
 Check(!Directory.EnumerateFiles(root,".restore-*.tmp").Any(),"temporary stages cleaned");
 // Organization metadata: old JSON payloads, nested branches, tag normalization, encrypted round trips.
 var legacyPath=Path.Combine(root,"legacy.zvault");
 var legacyPlain=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new[]{new {entry.Id,entry.Title,entry.User,entry.Password,entry.Url,entry.Category,entry.Notes,entry.Totp,entry.Favorite}});
 var legacyBlob=new byte[52+legacyPlain.Length];System.Text.Encoding.ASCII.GetBytes("ZVAULT01").CopyTo(legacyBlob,0);RandomNumberGenerator.Fill(legacyBlob.AsSpan(8,28));
 var legacyKey=Rfc2898DeriveBytes.Pbkdf2(password,legacyBlob.AsSpan(8,16).ToArray(),VaultStore.Iterations,HashAlgorithmName.SHA256,32);
 using(var aes=new AesGcm(legacyKey,16))aes.Encrypt(legacyBlob.AsSpan(24,12),legacyPlain,legacyBlob.AsSpan(52),legacyBlob.AsSpan(36,16),legacyBlob.AsSpan(0,36));
 CryptographicOperations.ZeroMemory(legacyKey);CryptographicOperations.ZeroMemory(legacyPlain);File.WriteAllBytes(legacyPath,legacyBlob);
 using var organized=new VaultStore(legacyPath);organized.Unlock(password);Check(organized.Entries.Single()==entry,"legacy payload loads with empty organization fields");
 var nested=entry with{FolderPath=" Gaming / Steam ",Tags=" Main, main, Gaming "};var sibling=entry with{Id=Guid.NewGuid(),FolderPath="Gaming/Steam2",Tags="Gaming"};var unfiled=entry with{Id=Guid.NewGuid()};
 organized.Save(new[]{nested,sibling,unfiled});organized.Lock();organized.Unlock(password);var loaded=organized.Entries.Single(e=>e.Id==entry.Id);
 Check(loaded.FolderPath=="Gaming/Steam"&&loaded.Tags=="Main, Gaming"&&loaded.Password==entry.Password&&loaded.Totp==entry.Totp,"normalized metadata round trip preserves secrets");
 Check(VaultOrganization.FolderNames(organized.Entries).SequenceEqual(new[]{"Gaming","Gaming/Steam","Gaming/Steam2"}),"folder ancestors generated");
 Check(VaultOrganization.Matches(loaded,"gaming","MAIN")&&!VaultOrganization.Matches(sibling,"Gaming/Steam",null)&&VaultOrganization.Matches(unfiled,"",null),"case-insensitive filters and branch boundaries");
 var moved=VaultOrganization.RenameFolder(organized.Entries,"Gaming/Steam","Accounts/Steam");Check(moved[0].FolderPath=="Accounts/Steam"&&moved[1].FolderPath==sibling.FolderPath,"rename respects segment boundaries");
 Reject<ArgumentException>(()=>VaultOrganization.RenameFolder(organized.Entries,"Gaming","Gaming/Sub"),"reject moving folder into own branch");
 var removed=VaultOrganization.RemoveFolder(moved,"Accounts");Check(removed.Length==3&&removed[0].FolderPath==""&&removed[0].Password==entry.Password,"remove branch retains all credentials");
 var renamed=VaultOrganization.RenameTag(removed,"Main","Gaming");Check(renamed[0].Tags=="Gaming","tag rename deduplicates");
 var noTag=VaultOrganization.RenameTag(renamed,"Gaming","");Check(noTag.All(e=>e.Tags==""),"tag removal retains entries");
 Reject<ArgumentException>(()=>VaultOrganization.Folder("Gaming/../Test"),"reject invalid path segments");
 var beforeInvalid=File.ReadAllBytes(legacyPath);Reject<ArgumentException>(()=>organized.Save(new[]{entry with{FolderPath="Gaming//Steam"}}),"invalid organization save rejected");Check(File.ReadAllBytes(legacyPath).SequenceEqual(beforeInvalid),"invalid save leaves file unchanged");
 var organizedBackup=Path.Combine(root,"organized-backup.zvault");organized.Export(organizedBackup);using var organizedCopy=new VaultStore(organizedBackup);organizedCopy.Unlock(password);Check(organizedCopy.Entries.Single(e=>e.Id==entry.Id)==loaded,"encrypted backup retains organization metadata");
}finally{Directory.Delete(root,true);}
