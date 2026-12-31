using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ThreadView;
public partial class Shell {
    static readonly HttpClient photos=new(new HttpClientHandler{
        AllowAutoRedirect=false,UseCookies=false,MaxConnectionsPerServer=4
    }){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=10*1024*1024};
    static async Task<BitmapSource?> LoadPicture(string address,int width,CancellationToken token,bool transparent=false){
        if(!Uri.TryCreate(address,UriKind.Absolute,out var u)||u.Scheme!="https"||!u.IsDefaultPort||
           !u.Host.EndsWith(".hdslb.com",StringComparison.OrdinalIgnoreCase)||!u.AbsolutePath.StartsWith("/bfs/")||
           u.UserInfo!=""||u.Query!=""||u.Fragment!="")return null;
        try{
            string url=u.GetLeftPart(UriPartial.Path)+"@"+width+"w_"+width+"h"+(transparent?".png":".jpg");
            using var request=new HttpRequestMessage(HttpMethod.Get,url);
            request.Headers.Referrer=new Uri(Site.Home);
            using var response=await photos.SendAsync(request,token);
            response.EnsureSuccessStatusCode();
            var bytes=await response.Content.ReadAsByteArrayAsync(token);
            return await Task.Run(()=>{
                using var stream=new MemoryStream(bytes);
                var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(frame.PixelWidth<1||frame.PixelHeight<1||frame.PixelWidth>8192||frame.PixelHeight>8192)
                    throw new InvalidDataException();
                stream.Position=0;
                var image=new BitmapImage();
                image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                if(frame.PixelWidth>=frame.PixelHeight)image.DecodePixelWidth=Math.Min(width,frame.PixelWidth);
                else image.DecodePixelHeight=Math.Min(width,frame.PixelHeight);
                image.StreamSource=stream;image.EndInit();
                image.Freeze();return image;
            },token);
        }catch(Exception){return null;}
    }
    StackPanel PostDetail(string body,string[]? pictures,int indent){
        var panel=new StackPanel{Visibility=No,Margin=new(indent,4,9,12)};
        if(body.Length>0){
            var prose=Text(body,"Soft");prose.FontFamily=FontFamily;prose.TextWrapping=TextWrapping.Wrap;
            panel.Children.Add(prose);
        }
        if(pictures is not {Length:>0})return panel;
        var gallery=new WrapPanel{Margin=new(0,6,0,0)};panel.Children.Add(gallery);
        CancellationTokenSource? loading=null;
        panel.IsVisibleChanged+=(_,_)=>{
            loading?.Cancel();loading?.Dispose();loading=null;gallery.Children.Clear();
            if(!panel.IsVisible)return;
            loading=new();
            var token=loading.Token;
            foreach(int i in Enumerable.Range(0,pictures.Length)){
                var tile=new Button{Width=88,Height=88,Padding=new(1),Margin=new(0,0,5,5),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
                    ToolTip="查看图片 "+(i+1)+" / "+pictures.Length};
                gallery.Children.Add(tile);
                async void Fetch(){
                    tile.Content="…";tile.IsEnabled=false;
                    var img=await LoadPicture(pictures[i],320,token);
                    if(token.IsCancellationRequested)return;
                    tile.Content=img==null?"点击重试":new Image{Source=img,Stretch=Stretch.UniformToFill};
                    tile.IsEnabled=true;
                }
                tile.Click+=(_,_)=>{
                    if(tile.Content is Image){album=pictures;ShowPhoto(i);}
                    else Fetch();
                };
                Fetch();
            }
        };
        return panel;
    }
    bool showingEmote;
    int photoIndex;
    string[] album=[];
    CancellationTokenSource? photoLoad;
    bool ViewingPhotos=>PhotoOverlay.Visibility==Yes;
    void ClosePhotos(){
        if(!ViewingPhotos)return;
        photoLoad?.Cancel();photoLoad?.Dispose();photoLoad=null;
        PhotoOverlay.Visibility=No;LargePhoto.Source=null;album=[];showingEmote=false;UpdateTravel();
        if(threadOpen)ThreadScroll.Focus();
        else if(CreatorActive)CreatorScroll.Focus();
        else Feed.Focus();
    }
    void PhotoCloseClick(object s,RoutedEventArgs e)=>ClosePhotos();
    void PrevPhoto(object s,RoutedEventArgs e)=>ShowPhoto(photoIndex-1);
    void NextPhoto(object s,RoutedEventArgs e)=>ShowPhoto(photoIndex+1);
    void RetryPhoto(object s,RoutedEventArgs e)=>ShowPhoto(photoIndex);
    async void ShowPhoto(int index){
        if(index<0||index>=album.Length||closed||covered)return;
        photoLoad?.Cancel();photoLoad?.Dispose();photoLoad=new();
        var token=photoLoad.Token;
        photoIndex=index;PhotoOverlay.Visibility=Yes;PhotoClose.Focus();UpdateTravel();
        PhotoPrev.Visibility=index>0?Yes:No;PhotoNext.Visibility=index+1<album.Length?Yes:No;
        PhotoPosition.Text=$"{index+1}  /  {album.Length}";
        LargePhoto.MaxHeight=LargePhoto.MaxWidth=showingEmote?320:double.PositiveInfinity;
        LargePhoto.Source=null;PhotoMessage.Text="正在加载…";PhotoRetry.Visibility=No;
        var image=await LoadPicture(album[index],showingEmote?384:1920,token,showingEmote);
        if(token.IsCancellationRequested||closed)return;
        LargePhoto.Source=image;PhotoMessage.Text=image==null?"图片暂时无法加载":"";
        PhotoRetry.Visibility=image==null?Yes:No;
    }
}
