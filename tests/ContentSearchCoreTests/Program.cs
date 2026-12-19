using ZMultiTool;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"zmt-search-test-"+Guid.NewGuid().ToString("N"));
try{
    var notes=Path.Combine(root,"module-data","notes");Directory.CreateDirectory(notes);
    File.WriteAllText(Path.Combine(notes,"notes.json"),"[{\"Title\":\"Release notes\",\"Body\":\"secret private body\"}]");
    var games=Path.Combine(root,"module-data","gaming-hub");Directory.CreateDirectory(games);
    File.WriteAllText(Path.Combine(games,"library.json"),"{\"Games\":[{\"Name\":\"Release game\"}],\"Collections\":[\"Release collection\"]}");
    var vault=Path.Combine(root,"module-data","secure-vault");Directory.CreateDirectory(vault);File.WriteAllText(Path.Combine(vault,"notes.json"),"[{\"Title\":\"Release password\"}]");
    ContentSearchResult Search(string q,params string[] ids)=>ContentSearch.Run(root,ids,q,CancellationToken.None);
    Check(Search("release","notes").Hits.Length==1,"selected provider");
    Check(Search("private","notes").Hits.Length==0,"note body excluded");
    Check(Search("release","gaming-hub").Hits.Length==2,"games and collections");
    Check(Search("release","secure-vault").Hits.Length==0,"vault excluded");
    Check(Search("release").Hits.Length==0,"no default selection");
    Check(Search("NOTES RELEASE","notes").Hits.Length==1,"multiword match");
    File.WriteAllText(Path.Combine(notes,"notes.json"),"broken");
    var partial=Search("release","notes","gaming-hub");Check(partial.Hits.Length==2&&partial.Warnings.Length==1,"isolated provider failure");
    using var cts=new CancellationTokenSource();cts.Cancel();try{ContentSearch.Run(root,["notes"],"release",cts.Token);throw new Exception("Cancellation missing");}catch(OperationCanceledException){}
    Console.WriteLine("PASS: local content search core fixtures");
}finally{Directory.Delete(root,true);}
