using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ThreadView;
public partial class Shell {
    static readonly HttpClient avatars=new(new HttpClientHandler{AllowAutoRedirect=false}){
        Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=256*1024
    };
    static async void LoadAvatar(Ellipse avatar,string address){
        if(!Uri.TryCreate(address.Split('@')[0],UriKind.Absolute,out var u)||u.Scheme!="https"||!u.IsDefaultPort||
           !u.Host.EndsWith(".hdslb.com",StringComparison.OrdinalIgnoreCase)||!u.AbsolutePath.StartsWith("/bfs/face/")||u.UserInfo!="")return;
        try{
            var bytes=await avatars.GetByteArrayAsync(u.GetLeftPart(UriPartial.Path)+"@96w_96h_1c.jpg");
            using var stream=new MemoryStream(bytes);
            var image=new BitmapImage();
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=96;
            image.StreamSource=stream;image.EndInit();image.Freeze();
            avatar.Fill=new ImageBrush(image){Stretch=Stretch.UniformToFill};
        }catch(Exception){ /* Keep the monogram if the public avatar is unavailable. */ }
    }
    void DrawCreator(bool reset){
        if(!CreatorActive)return;
        double offset=reset?0:CreatorScroll.VerticalOffset;
        ForgetStats(CreatorScroll);CreatorRows.Children.Clear();
        var items=creatorPage.Items;
        if(creatorLocal)items=items.OrderByDescending(ViewCount).ToArray();
        CreatorStatus.Text=items.Length==0?(creatorMode=="posts"?"暂无可见动态，可登录后刷新。":"没有找到内容。"):CreatorSearching?$"{items.Length} 个匹配账号":
            creatorMode=="posts"?$"{items.Length} 条动态":creatorLocal?$"仅按已加载的 {items.Length} 条排序":
            (creatorPopular?"最多播放":"最新发布")+"  ·  "+(creatorHome?"主页 ":"")+items.Length+" 条";
        int index=0;
        foreach(var item in items){
            var row=new DockPanel();
            var button=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(7,6,5,6)};
            var lines=new StackPanel();
            var content=new DockPanel();
            button.Content=content;
            var title=Text(item.Title,"Ink",13);title.FontFamily=FontFamily;
            var meta=Text(item.Meta,"Muted",12);meta.FontFamily=FontFamily;meta.Margin=new(0,3,0,0);
            if(CreatorSearching){
                if(!CreatorId(item.Id))continue;
                var monogram=new Grid{Width=36,Height=36,Margin=new(0,0,10,0)};
                var initial=Text(item.Title.Length>0?System.Globalization.StringInfo.GetNextTextElement(item.Title):"U","Blue",14);
                initial.HorizontalAlignment=HorizontalAlignment.Center;
                var circle=new Ellipse();circle.SetResourceReference(Shape.FillProperty,"AvatarBg");
                monogram.Children.Add(circle);monogram.Children.Add(initial);
                var picture=new Ellipse();monogram.Children.Add(picture);
                LoadAvatar(picture,item.Image);content.Children.Add(monogram);
                title.FontWeight=FontWeights.SemiBold;
                lines.Children.Add(title);lines.Children.Add(meta);
                var bio=Text(item.Body.Length>0?item.Body:"UID "+item.Id,"Muted",12);bio.FontFamily=FontFamily;
                lines.Children.Add(bio);
                button.ToolTip=item.Title+"  ·  UID "+item.Id+"\n"+item.Body;
                button.Click+=(_,_)=>{
                    creatorFromSearch=true;
                    _=LoadCreator("videos",item.Id);
                    creatorName=item.Title;LayoutCreator();
                };
            }else{
                string? url=MediaLink.Clean(item.Url);
                var num=Text((++index).ToString("00"),"Gutter",11);num.Margin=new(0,0,9,0);content.Children.Add(num);
                if(url!=null){
                    var copy=new Button{Style=(Style)Resources["Glyph"],Content="\uE8C8",ToolTip="复制视频链接",Width=26,FontSize=12};
                    copy.Click+=(_,_)=>CopyValue(url);
                    DockPanel.SetDock(copy,Dock.Right);row.Children.Add(copy);
                    button.ToolTip=item.Title+"\n"+url;
                    button.Click+=(_,_)=>Open(new Clip(item.Title,creatorName,item.Duration,url),true);
                }else{
                    button.ToolTip="展开或收起动态正文";
                    var body=Text(item.Body.Length>0?item.Body:item.Title,"Soft");
                    body.FontFamily=FontFamily;body.TextWrapping=TextWrapping.Wrap;body.Visibility=No;
                    body.Margin=new(29,4,9,12);DockPanel.SetDock(body,Dock.Bottom);row.Children.Add(body);
                    button.Click+=(_,_)=>body.Visibility=body.Visibility==Yes?No:Yes;
                }
                if(Masked){
                    string id=url==null?"post_"+index:ShortTitle(item.Title);
                    var line=Text("");Token(line,url==null?"read":"open","Method");Token(line,"(");
                    Token(line,Quote(id),"Literal");Token(line,")");
                    lines.Children.Add(line);title.Visibility=No;
                    button.MouseEnter+=(_,_)=>{line.Visibility=No;title.Visibility=Yes;};
                    button.MouseLeave+=(_,_)=>{title.Visibility=No;line.Visibility=Yes;};
                }
                lines.Children.Add(title);
                if(item.Views!="")meta.Text=string.Join("  ·  ",new[]{item.Views+" 播放",item.Meta,item.Duration}.Where(x=>x.Length>0));
                if(url!=null){
                    var label=Masked?"// "+(item.Meta.Length>0?item.Meta:"–")+"  "+(item.Views.Length>0?item.Views:"–")+"  –  –":meta.Text;meta.FontFamily=Mono;meta.FontSize=11.5;
                    AttachStats(CreatorScroll,button,url,item.Title,m=>{
                        meta.Text=m?.Views==null?label:"// "+Summary(m);
                    });
                }
                lines.Children.Add(meta);
            }
            content.Children.Add(lines);row.Children.Add(button);
            CreatorRows.Children.Add(row);
        }
        CreatorScroll.ScrollToVerticalOffset(offset);
    }
}
