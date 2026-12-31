using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;

namespace ThreadView;

internal sealed record UpdateRelease(Version Version,string Asset,string Url,string? Digest);

internal static class ReleaseUpdater
{
    internal const string Releases="https://github.com/wh23423/ThreadView/releases";
    const string Latest="https://api.github.com/repos/wh23423/ThreadView/releases/latest";
    internal static readonly Version Current=new(typeof(Shell).Assembly.GetName().Version!.ToString(3));
    static readonly HttpClient client=new(){Timeout=TimeSpan.FromMinutes(4)};
    static ReleaseUpdater(){
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ThreadView/"+Current);
    }
    internal static async Task<UpdateRelease?> Check(CancellationToken ct){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(18));
        using var response=await client.GetAsync(Latest,timeout.Token);
        if(response.StatusCode==HttpStatusCode.NotFound)return null;
        response.EnsureSuccessStatusCode();
        using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token));
        var root=json.RootElement;
        string? tag=root.GetProperty("tag_name").GetString();
        if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean()||
           tag==null||!tag.StartsWith('v')||!Version.TryParse(tag[1..],out var v)||v.Build<0||v.Revision!=-1||"v"+v!=tag)return null;
        string name="ThreadView-Setup-"+v+".exe";
        string url=Releases+"/download/"+tag+"/"+name;
        var assets=root.GetProperty("assets").EnumerateArray().ToArray();
        if(!assets.Any(a=>a.GetProperty("name").GetString()==name+".sig"))throw new InvalidDataException();
        var file=assets.FirstOrDefault(a=>a.GetProperty("name").GetString()==name);
        if(file.ValueKind!=JsonValueKind.Object)throw new InvalidDataException();
        string? digest=file.TryGetProperty("digest",out var prop)?prop.GetString():null;
        return new(v,name,url,digest);
    }
    static async Task Download(string url,string path,long limit,CancellationToken ct){
        using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);
        response.EnsureSuccessStatusCode();
        if(response.RequestMessage?.RequestUri?.Scheme!="https"||response.Content.Headers.ContentLength>limit)throw new InvalidDataException();
        await using var input=await response.Content.ReadAsStreamAsync(ct);
        await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);
        byte[] buffer=new byte[65536];
        int count;
        while((count=await input.ReadAsync(buffer,ct))>0){
            if(output.Length+count>limit)throw new InvalidDataException();
            await output.WriteAsync(buffer.AsMemory(0,count),ct);
        }
    }
    internal static async Task<string> Stage(UpdateRelease release,CancellationToken ct){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var dir=Path.Combine(Site.Root,"Updates",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,release.Asset);
        try{
            await Download(release.Url+".sig",path+".sig",1024,timeout.Token);
            await Download(release.Url,path,240*1024*1024,timeout.Token);
            await Task.Run(()=>{using var stream=Verify(release,path);},timeout.Token);
            return path;
        }catch{
            try{File.Delete(path);File.Delete(path+".sig");Directory.Delete(dir);}catch{}
            throw;
        }
    }
    internal static FileStream Verify(UpdateRelease release,string path){
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        try{
            using var key=RSA.Create();
            using var reader=new StreamReader(typeof(ReleaseUpdater).Assembly.GetManifestResourceStream("ThreadView.UpdateKey.pem")!);
            key.ImportFromPem(reader.ReadToEnd());
            var hash=SHA256.HashData(file);
            if(!key.VerifyHash(hash,File.ReadAllBytes(path+".sig"),HashAlgorithmName.SHA256,RSASignaturePadding.Pss))
                throw new CryptographicException("发布签名不匹配");
            if(release.Digest!=null&&!string.Equals("sha256:"+Convert.ToHexString(hash),release.Digest,StringComparison.OrdinalIgnoreCase))
                throw new CryptographicException("文件摘要不匹配");
            var v=FileVersionInfo.GetVersionInfo(path);
            if(new Version(v.FileMajorPart,v.FileMinorPart,v.FileBuildPart)!=release.Version)throw new InvalidDataException();
            return file;
        }catch{file.Dispose();throw;}
    }
    internal static void Launch(UpdateRelease release,string path,bool quiet){
        if(release.Version<=Current)throw new InvalidOperationException();
        using var file=Verify(release,path);
        var info=new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)!};
        if(quiet)info.ArgumentList.Add("/S");
        if(Process.Start(info)==null)throw new IOException();
    }
}

public partial class Shell
{
    readonly CancellationTokenSource updateCancellation=new();
    SettingsWindow? settings;
    internal UpdateRelease? Available;
    internal string? Prepared;
    internal bool InstallRequested,UpdateBusy;
    bool installerStarted;
    internal string UpdateStatus="可手动检查 GitHub 正式版。";
    void SettingsClick(object s,RoutedEventArgs e)=>OpenSettings(0);
    void OpenSettings(int page){
        if(covered||closed||settings!=null)return;
        bool oldAuto=preferences.AutoInstall,oldCheck=preferences.CheckUpdates;
        InstallRequested=false;
        settings=new SettingsWindow(this,preferences,page);
        var saved=settings.ShowDialog()==true;settings=null;
        if(!saved||closed)return;
        RefreshBindings();audioRevision++;Header();
        if(playing&&mediaReady&&!native&&CanSee)ApplyMedia(false);
        if(InstallRequested)InstallUpdate(true);
        else if(preferences.AutoInstall&&!oldAuto||preferences.CheckUpdates&&!oldCheck)CheckForRelease(false);
        else if(!preferences.AutoInstall&&Prepared!=null)StatusUpdate("已下载新版，可手动安装。");
    }
    async void OnReadyForUpdates(object sender,RoutedEventArgs e){
        await Task.Delay(3500);
        if(!closed&&preferences.CheckUpdates&&!UpdateBusy&&Available==null)CheckForRelease(true);
    }
    void StatusUpdate(string message){
        UpdateStatus=message;settings?.ShowUpdateState();
        Gear.ToolTip=Available==null?"设置 · 快捷键、声音与更新":message;
        Gear.SetResourceReference(ForegroundProperty,Available==null?"Soft":"Link");
    }
    internal async void CheckForRelease(bool background){
        if(closed||UpdateBusy)return;
        UpdateBusy=true;StatusUpdate("正在检查正式版…");
        try{
            var found=await ReleaseUpdater.Check(updateCancellation.Token);
            if(closed)return;
            if(found==null||found.Version<=ReleaseUpdater.Current){
                Available=null;Prepared=null;
                StatusUpdate(found==null?"暂未发现可用的正式版。":"已是最新正式版。");return;
            }
            if(Available?.Version!=found.Version)Prepared=null;
            Available=found;
            StatusUpdate("发现新版本 "+found.Version+"，可下载更新。");
            if(preferences.AutoInstall){
                UpdateBusy=false;
                InstallUpdate(false);
            }
        }catch(Exception){if(!closed)StatusUpdate("未能检查更新，请检查网络或打开发布页。");}
        finally{if(!closed&&!downloading){UpdateBusy=false;settings?.ShowUpdateState();}}
    }
    bool downloading;
    async void InstallUpdate(bool now){
        if(Available is not { } release||closed||UpdateBusy)return;
        UpdateBusy=downloading=true;StatusUpdate("正在下载并验证 "+release.Version+" …");
        try{
            Prepared??=await ReleaseUpdater.Stage(release,updateCancellation.Token);
            if(closed)return;
            if(now){
                ReleaseUpdater.Launch(release,Prepared,false);
                installerStarted=true;Close();return;
            }
            StatusUpdate(preferences.AutoInstall?"新版已验证，将在退出时安装。":"新版已验证，可手动安装。");
        }catch(Exception){
            Prepared=null;
            if(!closed){
                StatusUpdate("下载或签名校验失败，未安装。请重试或查看发布页。");
                if(now)ShowPanelDialog("未能更新",UpdateStatus);
            }
        }finally{UpdateBusy=downloading=false;if(!closed)settings?.ShowUpdateState();}
    }
    void StopUpdates(){
        updateCancellation.Cancel();
        if(installerStarted||!preferences.AutoInstall||Available==null||Prepared==null||downloading)return;
        try{ReleaseUpdater.Launch(Available,Prepared,true);}catch{ /* Leave the installed build intact. */ }
    }
}
