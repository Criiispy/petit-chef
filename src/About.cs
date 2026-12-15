using System;
using System.IO;
using System.Reflection;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PetitKitchen {
    partial class Kitchen {
        static string ReadNotice(string file){
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(file)))
                return reader.ReadToEnd();
        }
        static Border AboutRule(){
            var rule=Box(null,"#EDE4D2",0);
            rule.Height=1;rule.VerticalAlignment=VerticalAlignment.Center;
            return rule;
        }
        static FrameworkElement AboutSection(string title,string detail=null){
            var caption=detail==null?null:Txt(detail,TypeSize.Caption,Muted);
            return Line(Txt(title,TypeSize.Body,Mint,true),MarginOf(AboutRule(),13,0,caption==null?0:13),caption);
        }
        static Button SettingsLink(string label,Action open){
            var text=MarginOf(Label(label,TypeSize.Body,Mint),15,0,15);
            var row=Layer();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var right=AboutRule();
            Grid.SetColumn(text,1);Grid.SetColumn(right,2);
            row.Children.Add(AboutRule());row.Children.Add(text);row.Children.Add(right);
            // Keep the whole row clickable while its caption and rules move down.
            var link=Btn(row,open,label,Clear,0,44,pressContentOnly:true);
            link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            link.ToolTip=null;
            return Surface(link,16);
        }
        void ShowSettingsContent(FrameworkElement page,Button returningTo=null){
            page.Focusable=true;
            KeyboardNavigation.SetIsTabStop(page,false);
            settingsCard.Child=page;
            if(returningTo!=null && InputManager.Current.MostRecentInputDevice is KeyboardDevice)
                returningTo.Focus();
            else page.Focus();
        }
        FrameworkElement SettingsPage(string title,string backName,FrameworkElement content){
            var page=SettingsLayout(title,content,backName);
            ShowSettingsContent(page);
            return page;
        }
        void BackInSettings(){
            if(settingsCard.Child==settingsRoot){CloseSettings();return;}
            if(settingsCard.Child==aboutPage){
                ShowSettingsContent(settingsRoot,aboutLink);
                aboutPage=null;noticeLink=null;
            }else if(settingsCard.Child==sourcesPage){
                ShowSettingsContent(aboutPage,noticeLink);
                sourcesPage=null;fullNoticeLink=null;
            }else ShowSettingsContent(sourcesPage,fullNoticeLink);
        }
        static FrameworkElement Credit(string kind,string source){
            var value=Txt(source,TypeSize.Caption,Ink);
            value.TextAlignment=TextAlignment.Right;
            return MarginOf(Line(Txt(kind,TypeSize.Caption,Muted),value,null),0,9);
        }
        void OpenAbout(){
            var version=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            var reviewed=ReadNotice("review.txt").Trim().Replace('-','.');
            var title=Txt("星布小厨",TypeSize.Display,Ink,true);
            var accent=Box(null,"#FFE5A3",6);
            accent.Height=10;accent.VerticalAlignment=VerticalAlignment.Bottom;
            var name=Row(Layer(MarginOf(accent,0,0,0,2),MarginOf(title,4,0,4)),
                MarginOf(Badge("v"+version,Mint,"#E3F3E7"),8));
            name.HorizontalAlignment=HorizontalAlignment.Center;
            var intro=Wrap("希望小厨能帮助您做出更多的奇迹盛宴！");
            intro.TextAlignment=TextAlignment.Center;
            var stamp=AboutSection("资料复核",reviewed);
            var count=Txt(book.Dishes.Count+" 道菜谱  ·  "+book.Items.Count+" 种食材",TypeSize.Body,Ink,true);
            var credits=AboutSection("资料与致谢");
            var note=Wrap("小厨是非官方工具，免费分享，不以营利为目的。\n游戏名称和美术素材归原权利人所有。",TypeSize.Caption);
            note.TextAlignment=TextAlignment.Center;
            noticeLink=SettingsLink("完整来源与许可",OpenNotices);
            var body=Col(name,MarginOf(intro,0,10),
                MarginOf(Txt("Criiispy",TypeSize.Body,Mint,true),0,5),MarginOf(stamp,0,15),MarginOf(count,0,9),
                MarginOf(Txt("配方如有变动，请以游戏内为准。",TypeSize.Caption,Muted),0,5),
                MarginOf(Txt("离线也能用，图鉴进度只保存在这台电脑上。",TypeSize.Caption,Muted),0,5),
                MarginOf(credits,0,16),
                Credit("菜谱、食材与配图","木木攻略"),
                Credit("厨具图标","Starcove"),
                Credit("资料核对","星布谷星笺 · CozyGameData"),
                Credit("内置字体","资源圆体 CN · Cyano Hao"),
                MarginOf(note,0,13),MarginOf(noticeLink,0,5));
            aboutPage=SettingsPage("关于小厨","返回设置",Scroll(body));
        }
        void OpenNotices(){
            // Both views use the exact NOTICE shipped in the ZIP. Keep links and the
            // unmodified OFL appendix selectable in the full text.
            var notice=ReadNotice("NOTICE.txt");
            var body=Col();
            using(var reader=new StringReader(notice)){
                reader.ReadLine(); // standalone document title
                string line;
                while((line=reader.ReadLine())!=null && line!="【字体许可原文】"){
                    if(line.Length==0 || line.StartsWith("https://",StringComparison.Ordinal))continue;
                    int end=line.IndexOf('】'),split=line.IndexOf(" · ",StringComparison.Ordinal);
                    if(line[0]=='【' && end>0){
                        var detail=line.Substring(end+1);
                        var section=AboutSection(line.Substring(1,end-1),detail.Length>0?detail:null);
                        body.Children.Add(MarginOf(section,0,body.Children.Count==0?0:16));
                    }else if(split>0){
                        var source=Txt(line.Substring(0,split),TypeSize.Caption,Ink,true);
                        var use=Txt(line.Substring(split+3),TypeSize.Caption,Muted);
                        body.Children.Add(MarginOf(Line(source,null,use),0,9));
                    }else body.Children.Add(MarginOf(Wrap(line,TypeSize.Caption),0,7));
                }
            }
            fullNoticeLink=SettingsLink("查看链接与许可原文",()=>OpenFullNotice(notice));
            sourcesPage=SettingsPage("完整来源与许可","返回关于小厨",
                Stack(null,Scroll(body),MarginOf(fullNoticeLink,0,7)));
        }
        void OpenFullNotice(string notice){
            var text=new TextBox{Text=notice,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                Background=B(Clear),BorderThickness=new Thickness(0),Foreground=B(Ink),Padding=new Thickness(0,0,7,0)};
            text.SetResourceReference(FontSizeProperty,TypeSize.Caption);
            TextBlock.SetLineHeight(text,24);
            SettingsPage("来源链接与许可原文","返回完整来源与许可",text);
        }
    }
}
