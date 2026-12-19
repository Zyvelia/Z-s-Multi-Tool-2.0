using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMultiTool;

public partial class MainWindow
{
    private readonly DiscordPresenceService discordPresence=new();
    private readonly DiscordWebhookService discordWebhook=new();
    private string WebhookFile=>Path.Combine(dataDir,"security","discord-webhook.dpapi");
    private string? webhookSecret;
    private readonly HashSet<string> notifiedModuleVersions=new(StringComparer.Ordinal);
    private string DiscordFile=>Path.Combine(dataDir,"settings","discord-presence.json");
    internal DiscordPresenceService.Lease PresenceFor(string id)=>discordPresence.For(id);
    private readonly Dictionary<int,CheckBox> discordPermissionChecks=new();
    private void InitializeDiscord(){
        var prefs=DiscordPreferences.Load(DiscordFile);
        DiscordIdBox.Text=string.IsNullOrWhiteSpace(prefs.ApplicationId)?DiscordPreferences.BundledApplicationId:prefs.ApplicationId;DiscordEnabledCheck.IsChecked=prefs.Enabled&&!App.SafeMode;
        DiscordModuleCheck.IsChecked=prefs.ShareModule;DiscordElapsedCheck.IsChecked=prefs.ShareElapsed;
        DiscordEmulatorNamesCheck.IsChecked=(prefs.GameTitlePermissions&1)!=0;DiscordGamingNamesCheck.IsChecked=(prefs.GameTitlePermissions&2)!=0;DiscordMediaTitleCheck.IsChecked=(prefs.MediaPermissions&1)!=0;DiscordMediaArtistCheck.IsChecked=(prefs.MediaPermissions&2)!=0;DiscordMediaAlbumCheck.IsChecked=(prefs.MediaPermissions&4)!=0;DiscordMediaProgressCheck.IsChecked=(prefs.MediaPermissions&8)!=0;DiscordIdleCheck.IsChecked=prefs.ShareIdle;DiscordPrivacyCheck.IsChecked=prefs.PrivacyMode;
        DiscordDownloadStageCheck.IsChecked=(prefs.DownloadPermissions&1)!=0;DiscordDownloadTitleCheck.IsChecked=(prefs.DownloadPermissions&2)!=0;DiscordDownloadQueueCheck.IsChecked=(prefs.DownloadPermissions&4)!=0;DiscordDownloadProgressCheck.IsChecked=(prefs.DownloadPermissions&8)!=0;DiscordDownloadSpeedCheck.IsChecked=(prefs.DownloadPermissions&16)!=0;
        DiscordMonitorActivityCheck.IsChecked=(prefs.UtilityPermissions&1)!=0;DiscordImageActivityCheck.IsChecked=(prefs.UtilityPermissions&2)!=0;DiscordConverterActivityCheck.IsChecked=(prefs.UtilityPermissions&4)!=0;
        foreach(var module in PresencePolicy.Modules){var check=new CheckBox{Content=module.Name,IsChecked=(prefs.AllowedModules&module.Bit)!=0,Margin=new Thickness(0,0,18,8),IsEnabled=!App.SafeMode};discordPermissionChecks[module.Bit]=check;DiscordModulePermissions.Children.Add(check);}
        foreach(var id in PresencePolicy.PriorityIds(prefs.PriorityOrder))DiscordPriorityList.Items.Add(PriorityItem(id));
        DiscordRecentCheck.IsChecked=prefs.MostRecentActivity;
        DiscordArtworkCheck.IsChecked=(prefs.ArtworkPermissions&1)!=0;DiscordModuleArtworkCheck.IsChecked=(prefs.ArtworkPermissions&2)!=0;
        DiscordAlbumArtworkCheck.IsChecked=(prefs.ArtworkPermissions&4)!=0;DiscordGameArtworkCheck.IsChecked=(prefs.ArtworkPermissions&8)!=0;
        DiscordBrandAsset.Text=prefs.BrandAsset??"";DiscordModuleAssets.Text=prefs.ModuleAssets??"";DiscordCoverAssets.Text=prefs.CoverAssets??"";
        DiscordArtworkPanel.IsEnabled=!App.SafeMode;
        DiscordManualChoice.Items.Add(new ComboBoxItem{Content="Automatic",Tag=""});
        foreach(var module in PresencePolicy.Modules)DiscordManualChoice.Items.Add(new ComboBoxItem{Content=module.Name,Tag=module.Id});
        DiscordManualChoice.SelectedIndex=0;
        DiscordPriorityList.SelectedIndex=0;
        DiscordPriorityList.IsEnabled=DiscordRecentCheck.IsEnabled=DiscordManualChoice.IsEnabled=DiscordPriorityUp.IsEnabled=DiscordPriorityDown.IsEnabled=DiscordManualApply.IsEnabled=!App.SafeMode;
        DiscordApplyButton.IsEnabled=DiscordAdvancedApplyButton.IsEnabled=DiscordBundledIdButton.IsEnabled=!App.SafeMode;DiscordDisableButton.IsEnabled=!App.SafeMode;
        DiscordCommunityInvite.Text=prefs.CommunityInvite??"";DiscordCommunityButtonCheck.IsChecked=prefs.ShareCommunityButton;
        DiscordWebhookCheck.IsChecked=prefs.WebhookEnabled;DiscordNotifyDownloadsCheck.IsChecked=(prefs.NotificationPermissions&1)!=0;DiscordNotifyUpdatesCheck.IsChecked=(prefs.NotificationPermissions&2)!=0;
        DiscordNotifyCooldown.Text=DiscordCommunityPolicy.Cooldown(prefs.NotificationCooldown).ToString();DiscordCommunityPanel.IsEnabled=!App.SafeMode;
        if(!App.SafeMode){webhookSecret=DiscordWebhookSecret.Load(WebhookFile);taskCenter.ModuleNotice+=OnDiscordModuleNotice;}
        discordPresence.Configure(App.SafeMode?new():prefs);SyncDiscordWebhook();
        DiscordIdBox.TextChanged+=(_,_)=>RefreshDiscordSettings();
        foreach(var check in new[]{DiscordEnabledCheck,DiscordPrivacyCheck}){check.Checked+=(_,_)=>RefreshDiscordSettings();check.Unchecked+=(_,_)=>RefreshDiscordSettings();}
        RefreshDiscordSettings();
    }
    private void LoadDiscordBrandingDefaults(object sender,RoutedEventArgs e){
        if(App.SafeMode)return;
        if(MessageBox.Show(this,"Replace the branding and module asset keys with the bundled pack names? Existing cover mappings and permissions will be kept.","Discord branding",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        DiscordBrandAsset.Text="zmt_brand";DiscordModuleAssets.Text=PresencePolicy.DefaultModuleAssets;
    }
    private static ListBoxItem PriorityItem(string id)=>new(){Content=PresencePolicy.Modules.First(x=>x.Id==id).Name,Tag=id};
    private void MoveDiscordPriority(int offset){
        if(App.SafeMode)return;
        var index=DiscordPriorityList.SelectedIndex;var target=index+offset;
        if(index<0||target<0||target>=DiscordPriorityList.Items.Count)return;
        var item=DiscordPriorityList.Items[index];DiscordPriorityList.Items.RemoveAt(index);DiscordPriorityList.Items.Insert(target,item);DiscordPriorityList.SelectedIndex=target;
    }
    private void DiscordPriorityMoveUp(object sender,RoutedEventArgs e)=>MoveDiscordPriority(-1);
    private void DiscordPriorityMoveDown(object sender,RoutedEventArgs e)=>MoveDiscordPriority(1);
    private void ApplyDiscordManual(object sender,RoutedEventArgs e){
        if(App.SafeMode)return;
        var id=(DiscordManualChoice.SelectedItem as ComboBoxItem)?.Tag as string;
        if(!discordPresence.SetManualModule(string.IsNullOrEmpty(id)?null:id))MessageBox.Show(this,"Apply module-sharing permission for this module first.","Discord activity priority");
        RefreshDiscordSettings();
    }
    private void UpdateDiscordForeground(){if(WorkspaceHost==null||WorkspaceTabs==null)return;string? id=null;if(WorkspaceHost.Visibility==Visibility.Visible){foreach(var pair in workspace){if(pair.Value.Popup==null&&ReferenceEquals(pair.Value.Tab,WorkspaceTabs.SelectedItem)&&ReferenceEquals(pair.Value.Tab.Content,pair.Value.View)){id=pair.Key;break;}}}discordPresence.Foreground(id);}
    private void SyncDiscordWebhook()=>discordWebhook.Configure(discordPresence.Preferences,webhookSecret,discordPresence.Paused,App.SafeMode);
    private void OnDiscordModuleNotice(string source,string title,string detail){if(DiscordCommunityPolicy.DownloadNotice(source,title,detail)!=null)discordWebhook.TrySendDownload();}
    private void NotifyDiscordModuleUpdates(){
        if(App.SafeMode||!discordWebhook.AcceptsUpdates)return;
        try{
            var pending=(from module in native.Installed() where Version.TryParse(module.DisplayVersion,out _)
                let installed=Version.Parse(module.DisplayVersion!)
                let latest=signedReleases.Where(r=>r.Id==module.Id&&r.Channel=="stable"&&r.Version>installed).OrderByDescending(r=>r.Version).FirstOrDefault()
                where latest!=null select module.Id+"|"+latest.Version).Distinct().Take(2048).ToArray();
            if(pending.Any(key=>!notifiedModuleVersions.Contains(key))&&discordWebhook.TrySendUpdate()){
                if(notifiedModuleVersions.Count+pending.Length>4096)notifiedModuleVersions.Clear();foreach(var key in pending)notifiedModuleVersions.Add(key);
            }
        }catch{/* Catalog notifications never affect marketplace operations. */}
    }
    private void OpenDiscordCommunity(object sender,RoutedEventArgs e){
        var invite=discordPresence.Preferences.CommunityInvite;if(!DiscordCommunityPolicy.ValidInvite(invite)){MessageBox.Show(this,"Save a valid public Discord invite first.","Discord community");return;}
        try{using var process=Process.Start(new ProcessStartInfo(invite){UseShellExecute=true});}catch{MessageBox.Show(this,"Could not open the saved community invite.","Discord community");}
    }
    private void TestDiscordWebhook(object sender,RoutedEventArgs e){if(App.SafeMode)return;if(MessageBox.Show(this,"Send a real test message to the saved Discord webhook channel?","Discord webhook",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;if(!discordWebhook.TryTest())MessageBox.Show(this,"Apply enabled settings first, resume sharing if paused, and wait for any current request or cooldown to finish.","Discord webhook");RefreshDiscordSettings();}
    private void RemoveDiscordWebhook(object sender,RoutedEventArgs e){if(App.SafeMode)return;if(MessageBox.Show(this,"Disable notifications and remove the locally stored webhook credential? This does not delete the webhook on Discord.","Discord webhook",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        webhookSecret=null;DiscordWebhookPassword.Clear();DiscordWebhookCheck.IsChecked=false;
        var value=discordPresence.Preferences with {WebhookEnabled=false};discordPresence.Configure(value);SyncDiscordWebhook();
        bool removed=true;try{value.Save(DiscordFile);}catch{removed=false;}try{File.Delete(WebhookFile);}catch{removed=false;}if(!removed){discordPresence.SetPaused(true);SyncDiscordWebhook();MessageBox.Show(this,"Notifications stopped for this session. Credential deletion or settings save failed; check local data permissions before restarting.","Discord webhook");}RefreshDiscordSettings();
    }
    private bool discordDesktopChecked;
    private void UseBundledDiscordId(object sender,RoutedEventArgs e){if(App.SafeMode)return;DiscordIdBox.Text=DiscordPreferences.BundledApplicationId;RefreshDiscordSettings();}
    private void CheckDiscordDesktop(object sender,RoutedEventArgs e)=>RefreshDiscordDesktop();
    private void RefreshDiscordDesktop(){
        discordDesktopChecked=true;
        try{
            bool found=false;
            foreach(var name in new[]{"Discord","DiscordPTB","DiscordCanary","DiscordDevelopment"}){
                var processes=Process.GetProcessesByName(name);
                try{found|=processes.Length>0;}finally{foreach(var process in processes)process.Dispose();}
                if(found)break;
            }
            DiscordDesktopText.Text=found?"Discord desktop process detected. A successful presence test is still required.":"Discord desktop not detected. Launch the installed desktop client (not the browser), then check again.";
        }catch{DiscordDesktopText.Text="Unable to check Discord desktop. Confirm it is running manually.";}
    }
    private string? DiscordTestBlockReason()=>DiscordPreferences.TestBlockReason(discordPresence.Preferences,App.SafeMode,discordPresence.Paused,discordPresence.Testing,DiscordEnabledCheck.IsChecked==true,DiscordPrivacyCheck.IsChecked==true,DiscordIdBox.Text.Trim());
    private void RefreshDiscordSettings(){
        if(DiscordStatusText==null||SettingsPanel.Visibility!=Visibility.Visible)return;
        var prefs=discordPresence.Preferences;var preview=discordPresence.EffectivePreview;
        if(!discordDesktopChecked&&!App.SafeMode)RefreshDiscordDesktop();
        DiscordWebhookStatus.Text=App.SafeMode?"Unavailable in safe mode":(discordWebhook.Configured?"Saved credential present":"No saved credential")+" · "+discordWebhook.Status;
        DiscordStatusText.Text=App.SafeMode?"Unavailable in safe mode":discordPresence.Status;
        DiscordPreviewText.Text=preview!=null?preview.Details+(preview.State!=null?" · "+preview.State:"")+(preview.Start.HasValue?" · elapsed time":"")+(preview.Artwork is {} art?"\nArtwork keys: "+art.LargeImage+(art.SmallImage!=null?" / "+art.SmallImage:""):"\nNo custom artwork")+(preview.CommunityUrl!=null?"\nCommunity button enabled":""):"No activity sharing enabled for the current selection.";
        DiscordPauseButton.Content=discordPresence.Paused?"Resume this session":"Pause this session";
        DiscordPauseButton.IsEnabled=!App.SafeMode&&prefs.Enabled&&!prefs.PrivacyMode;
        DiscordRetryButton.IsEnabled=!App.SafeMode&&prefs.CanConnect&&!discordPresence.Paused&&discordPresence.WaitingToRetry;
        DiscordDashboardText.Text=App.SafeMode?"Safe mode — sharing blocked":$"Presence: {discordPresence.Status}\nNotifications: {discordWebhook.Status}\nPrivacy: {(prefs.PrivacyMode||discordPresence.Paused?"Blocked":"Configured permissions")}";
        var reason=DiscordTestBlockReason();
        var pending=(DiscordEnabledCheck.IsChecked==true)!=prefs.Enabled||(DiscordPrivacyCheck.IsChecked==true)!=prefs.PrivacyMode||DiscordIdBox.Text.Trim()!=prefs.ApplicationId;
        DiscordDraftText.Text=pending?"Connection edits not applied — the saved configuration still controls sharing.":"Connection fields match saved settings.";
        DiscordTestHelp.Text=reason??"Ready to test. Discord must be running; check your profile from another account if needed. A test does not change saved permissions.";
        DiscordTestButton.IsEnabled=!discordPresence.Testing;
        DiscordTestButton.ToolTip=reason??"Send a temporary generic activity for 30 seconds.";
        DiscordRetryButton.ToolTip=reason??(discordPresence.WaitingToRetry?"Skip the current reconnect delay.":"Retry becomes available during a reconnect delay.");
        ToolTipService.SetShowOnDisabled(DiscordRetryButton,true);ToolTipService.SetShowOnDisabled(DiscordTestButton,true);
        var selected=discordPresence.SelectedModule;var manual=discordPresence.ManualModule;
        string Name(string? id)=>PresencePolicy.Modules.FirstOrDefault(x=>x.Id==id).Name??"None";
        DiscordPriorityStatus.Text=App.SafeMode?"Unavailable in safe mode":$"Mode: {(manual!=null?"Manual preference — "+Name(manual):prefs.MostRecentActivity?"Most recent":"Configured priority")}\nSelected module: {Name(selected)}";
        var last=discordPresence.LastAcceptedUnix;
        DiscordDiagnosticText.Text=App.SafeMode?"Safe mode prevents connection.":$"Last result: {discordPresence.LastResult}\nLast acknowledged update: {(last>0?DateTimeOffset.FromUnixTimeSeconds(last).ToLocalTime().ToString("g"):"None")}\nTransport: local Windows named pipe; no account token required.\n{discordPresence.Diagnostics}\n{discordWebhook.Diagnostics}";
    }
    private void ApplyDiscordSettings(object sender,RoutedEventArgs e){
        if(App.SafeMode)return;
        int mask=discordPermissionChecks.Where(p=>p.Value.IsChecked==true).Aggregate(0,(bits,p)=>bits|p.Key);
        var value=new DiscordPreferences(DiscordEnabledCheck.IsChecked==true,DiscordIdBox.Text.Trim(),DiscordModuleCheck.IsChecked==true,DiscordElapsedCheck.IsChecked==true,mask,DiscordPrivacyCheck.IsChecked==true,DiscordIdleCheck.IsChecked==true,(DiscordEmulatorNamesCheck.IsChecked==true?1:0)|(DiscordGamingNamesCheck.IsChecked==true?2:0),(DiscordMediaTitleCheck.IsChecked==true?1:0)|(DiscordMediaArtistCheck.IsChecked==true?2:0)|(DiscordMediaAlbumCheck.IsChecked==true?4:0)|(DiscordMediaProgressCheck.IsChecked==true?8:0),(DiscordDownloadStageCheck.IsChecked==true?1:0)|(DiscordDownloadTitleCheck.IsChecked==true?2:0)|(DiscordDownloadQueueCheck.IsChecked==true?4:0)|(DiscordDownloadProgressCheck.IsChecked==true?8:0)|(DiscordDownloadSpeedCheck.IsChecked==true?16:0),(DiscordMonitorActivityCheck.IsChecked==true?1:0)|(DiscordImageActivityCheck.IsChecked==true?2:0)|(DiscordConverterActivityCheck.IsChecked==true?4:0),string.Join(",",DiscordPriorityList.Items.Cast<ListBoxItem>().Select(item=>(string)item.Tag)),DiscordRecentCheck.IsChecked==true,(DiscordArtworkCheck.IsChecked==true?1:0)|(DiscordModuleArtworkCheck.IsChecked==true?2:0)|(DiscordAlbumArtworkCheck.IsChecked==true?4:0)|(DiscordGameArtworkCheck.IsChecked==true?8:0),DiscordBrandAsset.Text.Trim(),DiscordModuleAssets.Text.Trim(),DiscordCoverAssets.Text.Trim());
        value=value with {CommunityInvite=DiscordCommunityInvite.Text.Trim(),ShareCommunityButton=DiscordCommunityButtonCheck.IsChecked==true,WebhookEnabled=DiscordWebhookCheck.IsChecked==true,NotificationPermissions=(DiscordNotifyDownloadsCheck.IsChecked==true?1:0)|(DiscordNotifyUpdatesCheck.IsChecked==true?2:0)};
        if(!int.TryParse(DiscordNotifyCooldown.Text,out int cooldown)||cooldown<30||cooldown>3600||(!string.IsNullOrEmpty(value.CommunityInvite)&&!DiscordCommunityPolicy.ValidInvite(value.CommunityInvite))||(value.ShareCommunityButton&&!DiscordCommunityPolicy.ValidInvite(value.CommunityInvite))){discordPresence.SetPaused(true);SyncDiscordWebhook();RefreshDiscordSettings();MessageBox.Show(this,"Enter a public https://discord.gg/ or https://discord.com/invite/ link and a cooldown from 30 to 3600 seconds. Sharing paused until corrected and resumed.","Discord community");return;}
        value=value with {NotificationCooldown=cooldown};
        var replacement=DiscordWebhookPassword.Password.Trim();
        if((replacement.Length>0&&!DiscordCommunityPolicy.ValidWebhook(replacement))||(value.WebhookEnabled&&replacement.Length==0&&webhookSecret==null)){discordPresence.SetPaused(true);SyncDiscordWebhook();RefreshDiscordSettings();MessageBox.Show(this,"Enter a valid Discord webhook URL, or disable webhook notifications. Sharing paused until corrected and resumed.","Discord webhook");return;}

        if((value.BrandAsset.Length>0&&!PresencePolicy.ValidAsset(value.BrandAsset))||!PresencePolicy.TryAssetMap(value.ModuleAssets,false,out _)||!PresencePolicy.TryAssetMap(value.CoverAssets,true,out _)){
            discordPresence.SetPaused(true);SyncDiscordWebhook();
            RefreshDiscordSettings();MessageBox.Show(this,"Invalid artwork settings. Sharing is paused for this session. Use lowercase asset keys, one unique mapping per line, and no URLs or paths. Correct the settings, apply, then resume.","Discord artwork");return;
        }
        if((value.Enabled&&!value.PrivacyMode||!string.IsNullOrEmpty(value.ApplicationId))&&!DiscordPreferences.ValidId(value.ApplicationId)){if(!value.Enabled||value.PrivacyMode){discordPresence.SetPaused(true);SyncDiscordWebhook();}RefreshDiscordSettings();MessageBox.Show(this,"Enter the numeric Application ID from your own Discord application. Do not enter a bot token or secret.","Discord settings");return;}
        try{
            // Pause outgoing webhook requests during credential replacement, then commit applied settings.
            if(replacement.Length>0){discordWebhook.Configure(value,null,true,App.SafeMode);(value with {WebhookEnabled=false}).Save(DiscordFile);DiscordWebhookSecret.Save(WebhookFile,replacement);webhookSecret=replacement;DiscordWebhookPassword.Clear();}
            value.Save(DiscordFile);discordPresence.Configure(value);SyncDiscordWebhook();RefreshDiscordSettings();
        }
        catch(Exception){discordPresence.SetPaused(true);SyncDiscordWebhook();RefreshDiscordSettings();MessageBox.Show(this,"Discord settings could not be saved. Sharing has been paused for this session to protect your privacy. Old settings may return on restart.","Discord settings");}
    }
    private void DisableDiscord(object sender,RoutedEventArgs e){if(App.SafeMode)return;DiscordEnabledCheck.IsChecked=false;DiscordWebhookCheck.IsChecked=false;DiscordCommunityButtonCheck.IsChecked=false;DiscordPrivacyCheck.IsChecked=true;DiscordWebhookPassword.Clear();var value=discordPresence.Preferences.EmergencyDisabled();discordPresence.Configure(value);SyncDiscordWebhook();try{value.Save(DiscordFile);}catch{MessageBox.Show(this,"Sharing stopped for this session, but the disabled setting could not be saved. Check local data permissions before restarting.","Discord settings");}RefreshDiscordSettings();}
    private void RetryDiscordConnection(object sender,RoutedEventArgs e){if(App.SafeMode)return;discordPresence.RetryNow();RefreshDiscordSettings();}
    private void CopyDiscordSummary(object sender,RoutedEventArgs e){
        // Fixed status and counters only. No title, IDs, asset keys, URL, credential, or paths.
        var summary=$"Z Multi Tool Discord diagnostics ({App.ClientVersion})\n"+DiscordDashboardText.Text+"\n"+discordPresence.LastResult+"\n"+discordPresence.Diagnostics+"\n"+discordWebhook.Diagnostics;
        try{Clipboard.SetText(summary);}catch{MessageBox.Show(this,"Could not copy the diagnostic summary.","Discord diagnostics");}
    }
    private void ToggleDiscordPause(object sender,RoutedEventArgs e){if(App.SafeMode)return;discordPresence.SetPaused(!discordPresence.Paused);SyncDiscordWebhook();RefreshDiscordSettings();}
    private void TestDiscordPresence(object sender,RoutedEventArgs e){
        var reason=DiscordTestBlockReason();if(reason!=null){MessageBox.Show(this,reason,"Discord test");return;}
        if(!discordPresence.TestPresence())MessageBox.Show(this,"Sharing is unavailable. Review the applied connection status and privacy settings.","Discord test");RefreshDiscordSettings();
    }
    private void OpenDiscordPortal(object sender,RoutedEventArgs e){try{using var process=Process.Start(new ProcessStartInfo("https://discord.com/developers/applications"){UseShellExecute=true});}catch{MessageBox.Show(this,"Open https://discord.com/developers/applications in your browser.","Discord Developer Portal");}}
}
