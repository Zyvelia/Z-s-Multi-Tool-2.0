namespace ZNotes;

// Read-only graph projection. Resolve against the entire library before filtering, so
// duplicate titles never turn into false links merely because a filter hides a note.
internal sealed record GraphNode(string Id, string Title, string Folder, string Tags, bool Pinned);
internal sealed record GraphEdge(int Source, int Target);
internal sealed record GraphData(GraphNode[] Nodes, GraphEdge[] Edges, int Total, bool EdgeLimit, int Missing, int Ambiguous, string? CenterId);
internal static class NotesGraph {
    internal const int MaxNodes=240, MaxEdges=1800;
    internal static GraphData Build(IReadOnlyList<Note> notes, NotesLinkIndex index, string? centerId, string tag, string query, bool connectedOnly) {
        var titles=notes.ToLookup(n=>n.Title,StringComparer.OrdinalIgnoreCase);
        var center=notes.FirstOrDefault(n=>n.Id==centerId);
        index.Prune(notes);
        // Store at most one undirected adjacency flag per note for filtering/local scope.
        var connected=new HashSet<string>(); var neighbors=new HashSet<string>();
        int missing=0, ambiguous=0;
        foreach(var note in notes) {
            foreach(var target in index.For(note)) {
                var group=titles[target]; int count=group.Count();
                if(count==0){missing++;continue;} if(count!=1){ambiguous++;continue;}
                var other=group.First(); if(other.Id==note.Id)continue;
                connected.Add(note.Id);connected.Add(other.Id);
                if(center!=null) {if(note.Id==center.Id)neighbors.Add(other.Id);if(other.Id==center.Id)neighbors.Add(note.Id);}
            }
        }
        var terms=NotesSearch.Parse(query);
        var candidates=notes.Where(n=>n==center || ((center==null||neighbors.Contains(n.Id))&&(!connectedOnly||connected.Contains(n.Id))&&(tag.Length==0||NoteStore.SplitTags(n.Tags).Contains(tag,StringComparer.OrdinalIgnoreCase))&&NotesSearch.Matches(n,terms)))
            .OrderByDescending(n=>n==center).ThenByDescending(n=>n.Pinned).ThenByDescending(n=>connected.Contains(n.Id)).ThenByDescending(n=>n.Updated).ThenBy(n=>n.Id,StringComparer.Ordinal).ToArray();
        var chosen=candidates.Take(MaxNodes).ToArray();
        var lookup=chosen.Select((n,i)=>(n.Id,i)).ToDictionary(x=>x.Id,x=>x.i);
        var edges=new List<GraphEdge>(); bool edgeLimit=false;
        for(int i=0;i<chosen.Length;i++)foreach(var target in index.For(chosen[i]).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
            var group=titles[target]; if(group.Count()!=1||!lookup.TryGetValue(group.First().Id,out int j)||i==j)continue;
            if(edges.Count>=MaxEdges){edgeLimit=true;break;}edges.Add(new(i,j));
        }
        return new(chosen.Select(n=>new GraphNode(n.Id,n.Title,n.Folder,n.Tags,n.Pinned)).ToArray(),edges.ToArray(),candidates.Length,edgeLimit,missing,ambiguous,center?.Id);
    }
    // Deterministic, finite layout; no timer or permanent physics simulation.
    internal static (double X,double Y)[] Layout(GraphData graph) {
        int n=graph.Nodes.Length; var x=new double[n]; var y=new double[n];
        var dx=new double[n];var dy=new double[n];var radius=Math.Max(110,Math.Sqrt(n)*40);
        var order=Enumerable.Range(0,n).OrderBy(i=>graph.Nodes[i].Folder,StringComparer.OrdinalIgnoreCase).ThenBy(i=>graph.Nodes[i].Id,StringComparer.Ordinal).ToArray();
        for(int k=0;k<n;k++){int i=order[k];double a=k*2.399963229728653;double r=radius*Math.Sqrt((k+1.0)/n);x[i]=Math.Cos(a)*r;y[i]=Math.Sin(a)*r;}
        int center=Array.FindIndex(graph.Nodes,node=>node.Id==graph.CenterId);
        if(center>=0){x[center]=0;y[center]=0;}
        for(int step=0;step<48;step++){
            Array.Clear(dx);Array.Clear(dy);
            for(int i=0;i<n;i++)for(int j=i+1;j<n;j++){
                double a=x[i]-x[j],b=y[i]-y[j],d2=a*a+b*b;
                if(d2<0.01){a=0.1*(j-i);b=0.13;d2=a*a+b*b;}
                double f=Math.Min(3,2400/Math.Max(1,d2));double len=Math.Sqrt(d2);double u=a/len*f,v=b/len*f;
                dx[i]+=u;dy[i]+=v;dx[j]-=u;dy[j]-=v;
            }
            foreach(var e in graph.Edges){int i=e.Source,j=e.Target;double a=x[j]-x[i],b=y[j]-y[i],len=Math.Max(1,Math.Sqrt(a*a+b*b));double f=Math.Clamp((len-85)*0.025,-2,5);dx[i]+=a/len*f;dy[i]+=b/len*f;dx[j]-=a/len*f;dy[j]-=b/len*f;}
            for(int i=0;i<n;i++){if(i==center)continue;x[i]+=Math.Clamp(dx[i]-x[i]*0.003,-10,10);y[i]+=Math.Clamp(dy[i]-y[i]*0.003,-10,10);}
        }
        return Enumerable.Range(0,n).Select(i=>(x[i],y[i])).ToArray();
    }
}
