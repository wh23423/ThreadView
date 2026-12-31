using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace ThreadView;

public partial class Shell
{
    readonly DispatcherTimer volumeTimer=new(){Interval=TimeSpan.FromMilliseconds(650)};
    int audioRevision;
    bool readingAudio;
    void StartAudio(){
        volumeTimer.Tick+=(_,_)=>{
            CheckQueue();
            if(!readingAudio&&playing&&mediaReady&&!native&&CanSee&&Browser.IsVisible)
                ReadVolume();
        };
        volumeTimer.Start();
    }
    // Temporary suppression never changes the user's choice. Use the host mute gate first.
    void SuppressAudio(){
        if(web!=null)web.IsMuted=true;
    }
    string AudioArguments=>
        (preferences.Mute?"true":"false")+","+(preferences.Volume/100d).ToString("0.00",CultureInfo.InvariantCulture);
    async void ReadVolume(){
        if(web==null||closed||!mediaReady||native||!Site.IsContent(web.Source))return;
        int stamp=generation,revision=audioRevision;
        readingAudio=true;
        try{
            var value=await web.ExecuteScriptAsync("(()=>{let a=window.__tvAudioChange;window.__tvAudioChange=null;return a||null})()");
            if(closed||stamp!=generation||revision!=audioRevision||value=="null")return;
            using var doc=JsonDocument.Parse(value);
            var data=doc.RootElement;
            var level=data[0].GetInt32();
            if(level is <0 or >100)return;
            bool muted=data[1].GetBoolean()||level==0;
            if(level==preferences.Volume&&muted==preferences.Mute)return;
            preferences.Volume=level;preferences.Mute=muted;
            if(!preferences.Save())Info("声音偏好未能保存");
            if(playing&&!native&&CanSee&&Browser.IsVisible){web.IsMuted=muted;Header();}
        }catch(Exception ex) when(ex is JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException or FormatException or IndexOutOfRangeException){}
        finally{readingAudio=false;}
    }
    void ToggleSound(object s,RoutedEventArgs e){
        if(web==null||covered||!Browser.IsVisible)return;
        if(native){web.IsMuted=!web.IsMuted;Header();return;}
        preferences.Mute=!preferences.Mute;
        if(!preferences.Mute&&preferences.Volume==0)preferences.Volume=60;
        if(!preferences.Save())Info("声音偏好未能保存");
        audioRevision++;
        if(preferences.Mute)SuppressAudio();
        ApplyMedia(false);
    }
    async void ConfirmPause(int epoch){
        await Task.Delay(200);
        if(epoch!=previewEpoch||closed||web==null||!mediaReady||!CompactPlayer||CanSee||!Site.IsContent(web.Source))return;
        try{
            string result=await web.ExecuteScriptAsync(PageScripts.Pause).WaitAsync(TimeSpan.FromSeconds(2));
            if(result=="true")return;
        }catch{}
        if(epoch!=previewEpoch||closed||!CompactPlayer||CanSee)return;
        HideWeb();mediaReady=false;web.Navigate("about:blank");
        if(!covered)Fail("已停止播放","请重试。");
    }
}
