using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZSecureVault;

internal sealed partial class VaultWindow
{
    private TreeView? folderTree;
    private ComboBox? tagPicker;
    private Button? manageOrganization;
    private string? folderFilter,tagFilter;
    private IReadOnlyList<VaultEntry>? organizationSnapshot;
    private bool organizationWasHidden;
    private sealed record TagChoice(string? Value,string Label);
    private void ResetOrganization()
    {
        if(folderTree!=null)folderTree.Items.Clear();if(tagPicker!=null)tagPicker.ItemsSource=null;
        folderTree=null;tagPicker=null;manageOrganization=null;folderFilter=tagFilter=null;organizationSnapshot=null;
    }
    private void SetOrganizationEnabled(bool enabled)
    {
        if(folderTree!=null)folderTree.IsEnabled=enabled;
        if(tagPicker!=null)tagPicker.IsEnabled=enabled;
        if(manageOrganization!=null)manageOrganization.IsEnabled=enabled;
    }
    private void ClearOrganizationFilters()
    {
        folderFilter=tagFilter=null;organizationSnapshot=null;
        if(tagPicker!=null){tagPicker.IsDropDownOpen=false;tagPicker.ItemsSource=null;}
        if(folderTree!=null)folderTree.Items.Clear();
        SetOrganizationEnabled(!privacyHidden&&!editing);
    }
    private Expander BuildOrganizationFilters()
    {
        folderTree=new TreeView{MaxHeight=150,Margin=new Thickness(0,0,0,5),Background=BackgroundBrush,Foreground=Ink,BorderThickness=new Thickness(0)};
        tagPicker=new ComboBox{DisplayMemberPath="Label",MinHeight=30,Margin=new Thickness(0,0,0,5)};
        folderTree.SelectedItemChanged+=(_,_)=>{if(refreshing||editing||privacyHidden)return;folderFilter=(folderTree.SelectedItem as TreeViewItem)?.Tag as string;Refresh();};
        tagPicker.SelectionChanged+=(_,_)=>{if(refreshing||editing||privacyHidden)return;tagFilter=(tagPicker.SelectedItem as TagChoice)?.Value;Refresh();};
        manageOrganization=Action("Manage folders / tags",ShowOrganizationManager);
        var body=Stack();Add(body,folderTree,tagPicker,manageOrganization);
        var expander=new Expander{Header="Folders & tags",IsExpanded=false,Content=body,Margin=new Thickness(0,0,0,5),Foreground=Ink};
        SetOrganizationEnabled(!privacyHidden&&!editing);return expander;
    }
    private void RefreshOrganization()
    {
        if(folderTree==null||tagPicker==null)return;
        if(ReferenceEquals(organizationSnapshot,store.Entries)&&organizationWasHidden==privacyHidden)return;
        organizationSnapshot=store.Entries;organizationWasHidden=privacyHidden;
        folderTree.Items.Clear();
        if(privacyHidden){folderFilter=tagFilter=null;folderTree.Items.Add(new TreeViewItem{Header="Private folders hidden"});tagPicker.ItemsSource=new[]{new TagChoice(null,"Private tags hidden")};tagPicker.SelectedIndex=0;SetOrganizationEnabled(false);return;}
        var paths=VaultOrganization.FolderNames(store.Entries).ToArray();
        var tagNames=store.Entries.SelectMany(e=>VaultOrganization.TagNames(e.Tags)).Distinct(VaultOrganization.Names).OrderBy(t=>t,VaultOrganization.Names).ToArray();
        if(folderFilter!=null&&folderFilter.Length>0&&!paths.Contains(folderFilter,VaultOrganization.Names))folderFilter=null;
        if(tagFilter!=null&&!tagNames.Contains(tagFilter,VaultOrganization.Names))tagFilter=null;
        var all=new TreeViewItem{Header="All folders"};var unfiled=new TreeViewItem{Header="Unfiled",Tag=""};folderTree.Items.Add(all);folderTree.Items.Add(unfiled);
        var nodes=new Dictionary<string,TreeViewItem>(VaultOrganization.Names);
        foreach(var path in paths.OrderBy(p=>p.Count(c=>c=='/')).ThenBy(p=>p,VaultOrganization.Names))
        {
            int split=path.LastIndexOf('/');var node=new TreeViewItem{Header=path[(split+1)..],Tag=path,Foreground=Ink};nodes.Add(path,node);
            if(split<0)folderTree.Items.Add(node);else nodes[path[..split]].Items.Add(node);
            if(folderFilter!=null&&VaultOrganization.Within(folderFilter,path))node.IsExpanded=true;
        }
        var selectedNode=folderFilter==null?all:folderFilter.Length==0?unfiled:nodes[folderFilter];selectedNode.IsSelected=true;
        var tags=new[]{new TagChoice(null,"All tags")}.Concat(tagNames.Select(t=>new TagChoice(t,t))).ToArray();tagPicker.ItemsSource=tags;tagPicker.SelectedItem=tags.FirstOrDefault(t=>VaultOrganization.Names.Equals(t.Value,tagFilter))??tags[0];
        SetOrganizationEnabled(!editing);
    }
    private void AddOrganizationEditor(StackPanel identity,TextBox folder,TextBox tags)
    {
        EntryField(identity,"Folder","Optional. Use Gaming/Steam to create nested folders, or leave blank for Unfiled.",folder);
        var paths=VaultOrganization.FolderNames(store.Entries).ToArray();
        if(paths.Length>0){var picker=new ComboBox{ItemsSource=paths,MinHeight=32,Margin=new Thickness(0,0,0,8)};System.Windows.Automation.AutomationProperties.SetName(picker,"Existing folders");picker.SelectionChanged+=(_,_)=>{if(!privacyHidden&&picker.SelectedItem is string value)folder.Text=value;};identity.Children.Add(PrivateControl(picker));}
        EntryField(identity,"Tags","Comma-separated, for example Gaming, Main, Recovery.",tags);
    }
    private void ShowOrganizationManager()
    {
        if(!store.Unlocked||privacyHidden||editing||detail==null||editorToolbar==null)return;
        ClearDetail();SetEditing(true);
        var folders=new ComboBox{ItemsSource=VaultOrganization.FolderNames(store.Entries).ToArray(),MinHeight=32,Margin=new Thickness(0,0,0,8)};
        var tags=new ComboBox{ItemsSource=store.Entries.SelectMany(e=>VaultOrganization.TagNames(e.Tags)).Distinct(VaultOrganization.Names).OrderBy(t=>t,VaultOrganization.Names).ToArray(),MinHeight=32,Margin=new Thickness(0,0,0,8)};
        folders.SelectedItem=folderFilter;tags.SelectedItem=tagFilter;
        var newFolder=Field();var newTag=Field();editorFields.AddRange(new[]{newFolder,newTag});
        var message=Text("",12,Accent);editorMessage=message;
        void Commit(Func<VaultEntry[]> change){if(!store.Unlocked||privacyHidden||!editing||closing)return;try{var id=selected?.Id;store.Save(change());ClearEditor();refreshing=true;try{ClearOrganizationFilters();}finally{refreshing=false;}Refresh(id);if(status!=null)status.Text="Vault organization saved.";}catch(ArgumentException ex){message.Text=ex.Message;}catch{message.Text="Save failed. Existing encrypted data retained.";}}
        string Chosen(ComboBox picker)=>picker.SelectedItem as string??throw new ArgumentException("Select an existing name first.");
        var folderCard=Stack();Add(folderCard,Text("Folders",18,Ink,true),Text("Rename or move an entire branch by entering a new path. Removing a branch moves its entries to Unfiled; credentials are never deleted.",12,Muted));
        EntryField(folderCard,"Existing folder","",folders);EntryField(folderCard,"New folder path","Existing destination folders will be merged.",newFolder);
        var renameFolder=Action("Rename / move branch",()=>Commit(()=>VaultOrganization.RenameFolder(store.Entries,Chosen(folders),newFolder.Text)));
        var removeFolder=Action("Remove branch (keep entries)",()=>Commit(()=>VaultOrganization.RemoveFolder(store.Entries,Chosen(folders))));Add(folderCard,renameFolder,removeFolder);
        var tagCard=Stack();Add(tagCard,Text("Tags",18,Ink,true),Text("Rename or remove a tag across all entries. Duplicate destination tags are merged.",12,Muted));
        EntryField(tagCard,"Existing tag","",tags);EntryField(tagCard,"New tag name","",newTag);
        var renameTag=Action("Rename tag",()=>Commit(()=>{if(string.IsNullOrWhiteSpace(newTag.Text))throw new ArgumentException("Enter a new tag name.");return VaultOrganization.RenameTag(store.Entries,Chosen(tags),newTag.Text);}));
        var removeTag=Action("Remove tag",()=>Commit(()=>VaultOrganization.RenameTag(store.Entries,Chosen(tags),"")));Add(tagCard,renameTag,removeTag);
        privateActions.AddRange(new[]{renameFolder,removeFolder,renameTag,removeTag});ApplyEditorPrivacy();
        Add(detail,Text("Create folders and tags by assigning them in New entry or Edit entry. Empty folders are not stored.",13,Muted),ResponsiveColumns(Panel(folderCard),Panel(tagCard)));
        Add(editorToolbar,Text("Manage folders & tags",20,Ink,true),Action("Back to library",ShowDetail),message);editorToolbar.Visibility=Visibility.Visible;
    }
}
