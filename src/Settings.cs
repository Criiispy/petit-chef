using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace PetitKitchen {
    partial class Kitchen {
        const string Adjustments="M2,6H4 M10,6H18 M2,14H10 M16,14H18 M10,6 A3,3 0 1 1 4,6 A3,3 0 1 1 10,6 M16,14 A3,3 0 1 1 10,14 A3,3 0 1 1 16,14";
        const double OptionsInset=13,OptionsWidth=Pane-2*OptionsInset;
        static readonly double OptionsRadius=Contour.Inset(OuterRadius,OptionsInset);
        readonly Dictionary<int,Button> sizes=new Dictionary<int,Button>();
        readonly Dictionary<int,Button> chefChoices=new Dictionary<int,Button>();
        readonly Dictionary<bool,Button> textChoices=new Dictionary<bool,Button>();
        bool chefChanged;
        Canvas settingsLayer;
        Border settingsCard;
        Slider transparency;
        TextBlock percentLabel;
        FrameworkElement settingsRoot,aboutPage,sourcesPage;
        Button aboutLink,noticeLink,fullNoticeLink;
        bool returnToPill;
        bool settingsOpen {get{return settingsLayer!=null;}}

        FrameworkElement SettingsLayout(string title,FrameworkElement body,string backName=null){
            // The round controls share the panel's corner centers. Inset text separately.
            const double side=36,bodyPad=34;
            double gap=OptionsRadius-1-side/2; // 1px panel border
            var close=IconBtn(X,CloseSettings,"关闭设置",Muted,"#F6EFDD",side);
            close.ToolTip=null;
            Button back=null;
            if(backName!=null){
                back=MarginOf(IconBtn(Back,BackInSettings,backName,Ink,"#F6EFDD",side),0,0,10);
                back.ToolTip=null;
            }
            var header=Line(back,Txt(title,back==null?TypeSize.Heading:TypeSize.Name,Ink,true),close);
            return Stack(MarginOf(header,back==null?bodyPad:gap,gap,gap,gap),MarginOf(body,bodyPad,0,bodyPad));
        }

        Button SettingsButton(){
            string ink=singleDetail?Mint:Milk;
            return Btn(Row(Glyph(Adjustments,singleDetail?Mint:Honey,21),MarginOf(Txt("设置",TypeSize.Name,ink,true),6)),
                       OpenSettings,"设置",singleDetail?Pale:Clear,85,43);
        }
        static FrameworkElement WindowSample(int choice){
            double width=choice==Saved.Small?29:choice==Saved.Medium?37:45;
            var top=Box(null,Cocoa,9);
            top.Height=5;top.VerticalAlignment=VerticalAlignment.Top;
            var mark=Box(null,Honey,9);
            mark.Width=width*.31;mark.Height=3;mark.HorizontalAlignment=HorizontalAlignment.Left;
            mark.VerticalAlignment=VerticalAlignment.Top;mark.Margin=new Thickness(2,1,0,0);
            var motif=Glyph(Spark,Mint,Math.Round(width*.27),true);
            motif.Margin=new Thickness(0,5,0,0);
            var frame=Box(Layer(top,mark,motif),White,6,2,2);
            frame.BorderThickness=new Thickness(1.5);frame.BorderBrush=B(Cocoa);
            frame.Width=width;frame.Height=width*.69;
            frame.VerticalAlignment=VerticalAlignment.Center;
            var slot=Layer(frame);slot.Height=33;return slot;
        }
        void RefreshSizeChoice(){
            foreach(var option in sizes){
                bool on=option.Key==saved.zoom;
                var button=option.Value;
                button.Background=B(on?Pale:"#F6EFDD");
                button.BorderBrush=B(on?Mint:Clear);
                button.BorderThickness=new Thickness(on?2:0);
                AutomationProperties.SetItemStatus(button,on?"已选择":"");
            }
        }
        void UpdateChefChoices(){
            foreach(var item in chefChoices){
                bool active=item.Key==saved.myChef;
                item.Value.Background=B(active?Mint:"#F6EFDD");
                ((TextBlock)item.Value.Content).Foreground=B(active?White:Ink);
                AutomationProperties.SetItemStatus(item.Value,active?"已选择":"");
            }
        }
        FrameworkElement ChefSetting(){
            var row=Row();
            for(int n=0;n<ChefLevels.Length;n++){
                int level=n;
                string label=n==0?"不限":n.ToString();
                var button=Btn(Label(label,TypeSize.Body),()=>{
                    ChooseChefLevel(level);chefChoices[level].Focus();
                },"我的厨艺 · "+ChefLevels[n],Clear,n==0?49:32,35);
                chefChoices.Add(n,button);
                row.Children.Add(MarginOf(button,n==0?0:4));
            }
            UpdateChefChoices();
            var caption=Line(Txt("我的厨艺",TypeSize.Body,Ink,true),null,Txt("自动包含低等级菜品",TypeSize.Caption,Muted));
            return Col(caption,MarginOf(row,0,9));
        }
        void UpdateTextChoices(){
            foreach(var item in textChoices){
                bool on=item.Key==saved.largeText;
                item.Value.Background=B(on?Mint:Clear);
                ((TextBlock)item.Value.Content).Foreground=B(on?White:Muted);
                AutomationProperties.SetItemStatus(item.Value,on?"已选择":"");
            }
        }
        FrameworkElement TextSetting(){
            var row=Row();
            foreach(bool large in new[]{false,true}){
                string name=large?"大字":"标准";
                var button=Btn(Label(name,TypeSize.Body),()=>{
                    if(saved.largeText==large)return;
                    saved.largeText=large;
                    SetTypeScale(Resources,large);
                    UpdateTextChoices();textChoices[large].Focus();Persist();
                },"文字大小 · "+name,Clear,89,35);
                row.Children.Add(button);textChoices.Add(large,button);
            }
            UpdateTextChoices();
            var choices=Box(row,"#F3ECD9",21,3,3);
            return Line(null,Txt("文字大小",TypeSize.Body,Ink,true),choices);
        }
        void OpenSettings(){
            if(settingsOpen)return;
            chefChanged=false;returnToPill=mode=="pill";
            if(returnToPill){
                mode="browse";side="";Draw(false);
            }
            Finish();
            var choices=Row();
            foreach(int size in new[]{Saved.Small,Saved.Medium,Saved.Large}){
                string title=size==Saved.Small?"小":size==Saved.Medium?"中":"大";
                var face=Col(WindowSample(size),MarginOf(Label(title,TypeSize.Body),0,5));
                var button=Surface(Btn(face,()=>SetSize(size),"窗口大小 · "+title,Clear,118,72),17);
                sizes.Add(size,button);
                choices.Children.Add(MarginOf(button,size==Saved.Small?0:11));
            }
            RefreshSizeChoice();
            percentLabel=Label(saved.transparency+"%",TypeSize.Body,Mint);
            var transparencyRow=Line(null,Txt("透明度",TypeSize.Body,Ink,true),percentLabel);
            transparency=new Slider{Minimum=0,Maximum=75,TickFrequency=5,SmallChange=5,LargeChange=10,
                Value=saved.transparency,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
                Height=37,Cursor=Cursors.Hand};
            transparency.SetResourceReference(StyleProperty,"OpacitySlider");
            AutomationProperties.SetName(transparency,"窗口透明度");
            transparency.ValueChanged+=(s,e)=>{
                saved.transparency=(int)Math.Round(e.NewValue);
                percentLabel.Text=saved.transparency+"%";
                // The slider and settings stay legible, only the live widget changes.
                shell.Opacity=1-saved.transparency/100.0;
                Persist();
            };
            var legend=Line(Txt("不透明",TypeSize.Caption,Muted),null,Txt("更透明",TypeSize.Caption,Muted));
            aboutLink=SettingsLink("关于小厨",OpenAbout);
            var body=Col(MarginOf(LensSetting(),0,6),MarginOf(ChefSetting(),0,14),MarginOf(Txt("窗口大小",TypeSize.Body,Ink,true),0,12,0,8),choices,
                         MarginOf(TextSetting(),0,14),MarginOf(transparencyRow,0,12),transparency,legend,MarginOf(aboutLink,0,8));
            settingsRoot=SettingsLayout("挂件设置",Scroll(body));
            settingsCard=Box(settingsRoot,White,OptionsRadius);
            settingsCard.Padding=new Thickness(0,0,0,16);
            settingsCard.Width=OptionsWidth;
            settingsCard.BorderThickness=new Thickness(1);settingsCard.BorderBrush=B(Outline);
            settingsCard.Effect=new DropShadowEffect{BlurRadius=24,ShadowDepth=5,Direction=270,Opacity=.26,Color=Color.FromRgb(72,46,20)};
            settingsCard.RenderTransform=presentation;
            KeyboardNavigation.SetTabNavigation(settingsCard,KeyboardNavigationMode.Cycle);
            settingsLayer=new Canvas{Background=Brushes.Transparent};
            settingsLayer.Children.Add(settingsCard);
            settingsLayer.MouseLeftButtonDown+=(s,e)=>{
                if(e.OriginalSource==settingsLayer){e.Handled=true;CloseSettings();}
            };
            shell.IsHitTestVisible=false;
            stage.Children.Add(settingsLayer);PositionSettings(Current());
            sizes[saved.zoom].Focus();
        }
        void PositionSettings(Rect r){
            Canvas.SetLeft(settingsLayer,r.Left-Left);Canvas.SetTop(settingsLayer,r.Top-Top);
            settingsLayer.Width=r.Width;settingsLayer.Height=r.Height;
            double x=(Pane-OptionsWidth)*.5*shown;
            Canvas.SetLeft(settingsCard,toLeft?r.Width-OptionsWidth*shown-x:x);
            // Keep the last row reachable on short displays, including the large text preset.
            double height=r.Height/shown;
            double top=Math.Max(12,Math.Min(76,height-565));
            settingsCard.MaxHeight=Math.Max(0,height-top-12);
            Canvas.SetTop(settingsCard,top*shown);
        }
        void CloseSettings(){
            if(!settingsOpen)return;
            stage.Children.Remove(settingsLayer);
            lensSwitch=null;
            shell.IsHitTestVisible=true;
            chefChoices.Clear();textChoices.Clear();sizes.Clear();settingsLayer=null;settingsCard=null;transparency=null;percentLabel=null;
            settingsRoot=aboutPage=sourcesPage=null;aboutLink=noticeLink=fullNoticeLink=null;
            if(returnToPill){mode="pill";side="";Draw();}
            else if(chefChanged && !inArchive)DishFilterChanged();
            Flush();
        }
    }
}
