using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PetitKitchen {
    partial class Kitchen {
        const string Scan="M2,7V5Q2,2 5,2H7 M13,2H15Q18,2 18,5V7 M18,13V15Q18,18 15,18H13 M7,18H5Q2,18 2,15V13 M5,10H15";
        const string Seafoam="#A5ECD2";
        const double CardHeight=170;
        LensSession session;
        Dish seenDish;
        Border lensResult;
        string lensState="";
        Button lensSwitch;
        DispatcherTimer lensHint,deferred;
        bool LensActive {get{return live && saved.autoLens && mode=="pill" && WindowState!=WindowState.Minimized;}}
        bool LensError {get{return lensState=="unsupported" || lensState=="blocked" || lensState=="language";}}
        double LensHeight {get{return seenDish!=null?CardHeight:LensMessage!=""?42:0;}}
        string LensMessage {
            get{
                if(!LensActive || seenDish!=null)return "";
                switch(lensState){
                    case "language":return "没看清这道菜，可安装简体中文 OCR";
                    case "blocked":return "无法读取游戏窗口，点此重试";
                    case "unsupported":return "当前系统不支持窗口识别";
                    case "small":return "游戏窗口太小，请稍微放大";
                    case "uncertain":return "没看清菜名，可以手动查菜谱";
                    default:return lensHint!=null?"回到烹饪台，选一道菜试试":"";
                }
            }
        }
        void StopHint(){
            if(lensHint==null)return;
            lensHint.Stop();lensHint=null;
        }
        void StopLens(){
            StopHint();
            if(deferred!=null){deferred.Stop();deferred=null;}
            if(session!=null)session.Dispose();
            session=null;seenDish=null;lensState="";lensResult=null;
        }
        void SyncLens(){
            if(!LensActive){StopLens();return;}
            if(session!=null)return;
            session=new LensSession(saveFile,(sender,status)=>{
                if(!Dispatcher.HasShutdownStarted)
                    Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>ReceiveLens(sender,status)));
            });
#if !TEST
            session.Start();
#endif
        }
        void ReceiveLens(LensSession sender,string value){
            if(sender==null || sender!=session || !LensActive)return;
            if(deferred!=null){deferred.Stop();deferred=null;}
            if(value==lensState)return;
            if(IsMouseCaptureWithin){
                // Never replace a button under a pressed mouse or during a drag.
                deferred=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
                deferred.Tick+=(s,e)=>{if(!IsMouseCaptureWithin)ReceiveLens(sender,value);};
                deferred.Start();return;
            }
            var previous=seenDish;
            string message=LensMessage;
            lensState=value;
            seenDish=book.Dishes.FirstOrDefault(d=>d.id==value);
            if(seenDish!=null || LensError)StopHint();
            if(previous!=null && seenDish!=null && lensResult!=null){
                // A dish change only replaces the recipe, preserving the bar,
                // input focus, hit targets and current window geometry.
                lensResult.Child=LensCard(seenDish);
            }else if(previous!=seenDish || message!=LensMessage){
                // Make the ingredients readable on the first render.
                Draw(animate:seenDish==null);
            }
        }
        void ToggleLens(){
            saved.autoLens=!saved.autoLens;
            Persist();
            if(lensSwitch!=null)RefreshLensSwitch();
            if(mode!="pill")return;
            if(saved.autoLens){
                lensHint=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
                lensHint.Tick+=(s,e)=>{StopHint();if(LensActive)Draw();};
                lensHint.Start();
            }
            Draw();
        }
        Button LensButton(){
            bool on=saved.autoLens;
            string fill=!on?Clear:LensError?"#FFCFAB":Seafoam;
            string ink=!on?Milk:LensError?Ink:"#134F42";
            string tip=on?"关闭自动识菜\n浮条会跟随游戏中选中的菜，展开手动查询时暂停。":
                "开启自动识菜\n只识别星布谷地窗口，在本机处理，不保存画面。";
            var icon=Glyph(Scan,on?ink:Seafoam,22);
            var button=Btn(Row(icon,MarginOf(Txt("识菜",TypeSize.Name,ink,true),5)),ToggleLens,tip,fill,82,43);
            AutomationProperties.SetItemStatus(button,on?"已开启":"已关闭");
            return button;
        }
        void RefreshLensSwitch(){
            bool on=saved.autoLens;
            var dot=Box(null,White,11);
            dot.Width=dot.Height=21;dot.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
            var slide=Box(dot,on?Mint:"#AD9F8A",18,4,3);
            slide.Width=49;slide.Height=27;
            var caption=Row(Glyph(Scan,Mint,19),MarginOf(Txt("自动识菜",TypeSize.Body,Ink,true),7));
            var copy=Col(caption,MarginOf(Txt("只在浮条模式识别，不保存画面",TypeSize.Caption,Muted),0,4));
            copy.VerticalAlignment=VerticalAlignment.Center;
            slide.VerticalAlignment=VerticalAlignment.Center;
            lensSwitch.Content=Line(null,copy,slide);
            lensSwitch.Background=B(on?"#DEF3E5":"#F5F2E9");
            AutomationProperties.SetItemStatus(lensSwitch,on?"已开启":"已关闭");
        }
        FrameworkElement LensSetting(){
            lensSwitch=Surface(Btn(null,ToggleLens,"自动识菜\n只在本机识别星布谷地窗口",Clear,0,63),18);
            lensSwitch.Padding=Pad(13);
            lensSwitch.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            RefreshLensSwitch();
            return lensSwitch;
        }
        FrameworkElement LensPill(FrameworkElement bar){
            lensResult=null;
            if(LensHeight==0)return bar;
            FrameworkElement result;
            if(seenDish!=null)result=LensCard(seenDish);
            else if(lensState=="blocked"){
                result=Btn(Label(LensMessage,TypeSize.Caption,Coral),()=>{StopLens();Draw();},"重试窗口识别",Clear,SmallW-18,37);
            }else result=Label(LensMessage,TypeSize.Caption,LensError?Coral:Mint);
            lensResult=new Border{Child=result,Height=LensHeight};
            return above?Col(lensResult,bar):Col(bar,lensResult);
        }
        void OpenSeen(Dish d){
            if(!LensActive || seenDish!=d)return;
            Capture();mode="browse";tab=Cards;side="";dish=null;
            inArchive=saved.learned.Contains(d.id);
            if(inArchive){archive=new DishFilter();archiveOrder=4;resumeQuery="";resumeY=0;}
            query="";browseY=matchY=0;quality=-1;filter="全部";readyOnly=false;
            Pick(d);
        }
        FrameworkElement LensCard(Dish d){
            var plan=book.Match(d,saved.bag);
            var plate=Box(Pic(d.icon,63),"#FFF6D8",34);
            plate.Width=plate.Height=65;
            var glint=Layer(plate,Corner(Glyph(Spark,"#E8A437",12,true),false,false,2,6),
                Corner(Glyph(Spark,"#E8A437",8,true),true,true,2,9));
            glint.Width=70;
            var name=Txt(d.name,TypeSize.Heading,Ink,true);
            bool inventory=saved.bag.Count>0 && plan.Verified;
            var meta=Row(d.tool=="通用"?null:Cooker(d.tool,22),MarginOf(Txt(d.tool+"  ·  "+(inventory?"1 份":d.seconds+" 秒"),TypeSize.Caption,Muted),3));
            if(inventory)meta.Children.Add(MarginOf(Txt(plan.Ready?"已齐":"缺 "+plan.Gap+" 件",TypeSize.Caption,plan.Ready?Mint:Coral,true),10));
            else if(plan.Verified)meta.Children.Add(Txt("  ·  1 份",TypeSize.Caption,Muted));
            else if(plan.Parts.Length>0)meta.Children.Add(Txt("  ·  待核实",TypeSize.Caption,Coral,true));
            var fitMeta=new Viewbox{Child=meta,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left};
            var title=Col(name,MarginOf(fitMeta,0,4));title.VerticalAlignment=VerticalAlignment.Center;
            var arrow=Box(Glyph(Chevron,Mint,16),"#E2F1E3",16);
            arrow.Width=arrow.Height=29;arrow.VerticalAlignment=VerticalAlignment.Center;
            var header=Line(MarginOf(glint,0,0,8),title,arrow);
            var materials=plan.Parts.Length==0?MarginOf(Wrap(d.Hint,TypeSize.Caption),14,0,14):LensIngredients(plan);
            var content=Col(MarginOf(header,14,0,19,5),MarginOf(AboutRule(),21,0,21,5),MarginOf(materials,9,0,9));
            var face=Surface(Btn(content,()=>OpenSeen(d),"查看做法 · "+d.name,White,SmallW-14,CardHeight-10),31);
            var paint=new LinearGradientBrush();
            paint.StartPoint=new Point(.12,0);paint.EndPoint=new Point(.54,.82);
            paint.GradientStops.Add(new GradientStop(Color.FromRgb(255,246,220),0));
            paint.GradientStops.Add(new GradientStop(Color.FromRgb(255,254,249),.68));
            paint.Freeze();face.Background=paint;
            face.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            return MarginOf(face,0,above?3:0,0,above?0:3);
        }
        FrameworkElement LensIngredients(Plan plan){
            var strip=Row();
            int n=plan.Parts.Length;
            int width=n==4?72:n==3?91:110;
            for(int i=0;i<n;i++){
                var part=plan.Parts[i];
                int grade=RequiredGrade(part.Key);
                string label=SlotName(part.Key);
                string example=Suggested(part,false);
                FrameworkElement art=example.Length>0?ItemArt(example,42):Label("?",TypeSize.Heading,Muted);
                var tile=Layer(art);tile.Width=60;tile.Height=46;
                if(grade>=2)tile.Children.Add(Corner(Seal(Marks[grade],GradeSeal[grade]),false,false,-1,0));
                if(part.Need>1)tile.Children.Add(Corner(Seal("×"+part.Need,Cocoa),true,true,-5,0));
                if(part.Have>0 && part.Gap==0)
                    tile.Children.Add(Corner(Box(Glyph(Check,White,13),Mint,10,2,2),true,false,0,0));
                var caption=Label(label,label.Length*18>width?TypeSize.Caption:TypeSize.Body,grade>=2?GradeInk[grade]:Ink);
                var fit=new Viewbox{Child=caption,StretchDirection=StretchDirection.DownOnly,Height=23,MaxWidth=width};
                var cell=Col(tile,fit);
                cell.Width=width;cell.ToolTip=PartTip(part,false);
                var slot=Layer(cell);
                if(i>0)slot.Children.Add(Corner(Glyph(Plus,"#B4A383",14),false,false,-7,17));
                strip.Children.Add(slot);
            }
            strip.HorizontalAlignment=HorizontalAlignment.Center;
            return strip;
        }
    }
}
