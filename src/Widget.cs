using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;

[assembly:AssemblyTitle("星布小厨")]
[assembly:AssemblyProduct("星布小厨")]
[assembly:AssemblyVersion("2.1.3.0")]

namespace PetitKitchen {
    public sealed class Saved {
        public bool pinned=true, recipeRows=false, itemRows=false, largeText=false, autoLens=false;
        public const int Small=70,Medium=100,Large=120;
        public int zoom=Medium,transparency=0,myChef=0,sort=0,matchSort=0;
        public static int Preset(int zoom){return zoom<=85?Small:zoom>=110?Large:Medium;}
        public double? left,top;
        public List<string> learned=new List<string>();
        public List<string> prep=new List<string>();
        public List<string> recent=new List<string>();
        public Dictionary<string,int> bag=new Dictionary<string,int>();
        public static Saved Load(string file,Book book){
            if(!File.Exists(file))return new Saved();
            try {
                var data=new JavaScriptSerializer().Deserialize<Saved>(File.ReadAllText(file));
                data.zoom=Preset(data.zoom);
                data.transparency=Math.Max(0,Math.Min(75,data.transparency));
                // The retired exact-level filter was not a player's personal level.
                if(data.myChef<0 || data.myChef>9)data.myChef=0;
                var ids=new HashSet<string>(book.Dishes.Select(d=>d.id));
                data.learned=(data.learned??new List<string>()).Where(ids.Contains).Distinct().ToList();
                var eligible=new HashSet<string>(book.Dishes.Where(book.CanPrepare).Select(d=>d.id));
                eligible.ExceptWith(data.learned);
                data.prep=(data.prep??new List<string>()).Where(eligible.Contains).Distinct().ToList();
                if(data.sort < 0 || data.sort > 4)data.sort=0;
                if(data.matchSort < 0 || data.matchSort > 4)data.matchSort=0;
                data.bag=(data.bag??new Dictionary<string,int>()).Where(x=>book.Items.ContainsKey(x.Key) && x.Value>0 && x.Value<=999).ToDictionary(x=>x.Key,x=>x.Value);
                if(data.recent==null)data.recent=new List<string>();
                data.recent.RemoveAll(id=>!ids.Contains(id));
                return data;
            } catch(Exception){ return new Saved(); }
        }
        public void Write(string file){
            string tmp=file+".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this),Encoding.UTF8);
            if(File.Exists(file))File.Replace(tmp,file,file+".bak",true);else File.Move(tmp,file);
        }
    }

    partial class Kitchen:Window {
        [STAThread] public static void Main(){
            bool first;
            using(var single=new System.Threading.Mutex(true,"Local\\PetitChefSource_1",out first)){
                if(!first){var handle=FindWindow(null,"星布小厨");if(handle!=IntPtr.Zero){ShowWindow(handle,9);SetForegroundWindow(handle);}return;}
                try {
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    app.Run(new Kitchen(new Book()));
                }catch(Exception ex){ MessageBox.Show(ex.GetBaseException().Message,"星布小厨"); }
            }
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr handle,int cmd);
        [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr handle,int flags);
        [DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [StructLayout(LayoutKind.Sequential)]struct MonitorInfo{public int size,left,top,right,bottom,wl,wt,wr,wb,flags;}
        const double Pane=472,Tall=724,SmallW=332,SmallH=60,Shadow=10;
        int quality=-1;
        double scale=1;
        bool singleDetail, shortDetail;
        double HomeWidth {get{return SmallW*scale;}}
        double HomeHeight {get{return SmallH*scale;}}
        const int Cards=0,Produce=1;
        readonly Book book;
        readonly Saved saved;
        readonly string saveFile;
        readonly Canvas stage=new Canvas(),pages=new Canvas();
        readonly Grid shell;
        readonly Border paper, shadow,edge;
        readonly Stopwatch clock=new Stopwatch();
        readonly DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
        bool toLeft=true,above=false,dirty=false;
        Rect from,to,area;
        int duration;
        string mode="pill",side="",filter="全部",query="",swapKey="";
        int tab=0,portions=1;
        bool readyOnly;
        Dish dish;
        readonly Dictionary<string,string> swaps=new Dictionary<string,string>();
        double browseY=0,matchY=0;
        ScrollViewer browsing,matching,auxiliary;
        double restoreAux;
        TextBox searchBox;
        bool live;
        public Kitchen(Book data,string file=null) {
            book=data;
            saveFile=file??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PetitChefSource","state.json");
            saved=Saved.Load(saveFile,book);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))Resources=(ResourceDictionary)XamlReader.Load(stream);
            SetTypeScale(Resources,saved.largeText);
            Title="星布小厨"; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; AllowsTransparency=true;
            Background=Brushes.Transparent;Topmost=saved.pinned;WindowStartupLocation=WindowStartupLocation.Manual;
            Icon=Bitmap("kitchen.png");FontFamily=new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#Petit Kitchen Round SC, Microsoft YaHei UI");Foreground=B(Ink);
            SetResourceReference(FontSizeProperty,TypeSize.Body);
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            // Forced grayscale can quantize strokes on a layered HWND even when
            // an off-screen RenderTargetBitmap preview looks smooth.
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Auto);
            TextOptions.SetTextHintingMode(this,TextHintingMode.Fixed);
            UseLayoutRounding=true;
            area=SystemParameters.WorkArea;
            scale=FitZoom(saved.zoom);
            Width=HomeWidth+Shadow*2;Height=HomeHeight+Shadow*2;
            Left=saved.left??area.Right-Width-24;Top=saved.top??area.Top+78;
            if(Left+Width<SystemParameters.VirtualScreenLeft+10 || Left>SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth-10 ||
                Top+Height<SystemParameters.VirtualScreenTop+10 || Top>SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight-10){
                Left=area.Right-Width-24; Top=area.Top+78;
            }
            shadow=Box(null,White,OuterRadius);
            shadow.Margin=new Thickness(3,3,3,2);
            shadow.Effect=new DropShadowEffect{ShadowDepth=2,Direction=270,BlurRadius=17,Opacity=.32,Color=Color.FromRgb(58,44,25)};
            paper=Box(null,Paper,OuterRadius);paper.Background=Stationery();
            edge=Box(null,Clear,OuterRadius);edge.BorderBrush=B("#FFFDF0");edge.BorderThickness=new Thickness(2.5);edge.IsHitTestVisible=false;
            foreach(var slot in new[]{mainSlot,detailSlot,pillSlot}){
                slot.RenderTransform=presentation;slot.ClipToBounds=true;
                slot.Visibility=Visibility.Collapsed;slot.Height=Tall;
                pages.Children.Add(slot);
            }
            pillSlot.Width=SmallW;pillSlot.Height=SmallH;
            shell=Layer(shadow,paper,pages,edge);
            shell.Opacity=1-saved.transparency/100.0;
            stage.Children.Add(shell); Content=stage;
            SourceInitialized+=(s,e)=>{
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(PassThrough);
                UpdateMonitor();scale=shown=FitZoom(saved.zoom);
                Anchor(new Rect(Left+Shadow,Top+Shadow,HomeWidth,HomeHeight));
                live=true;Draw(false);
            };
            saveTimer.Tick+=(s,e)=>Flush();
            StateChanged+=(s,e)=>{if(live && mode=="pill")Draw(false);};
            Closing+=(s,e)=>{live=false;StopLens();Finish();RememberLocation();Flush();};
            PreviewKeyDown+=KeyPress;
            PreviewMouseRightButtonUp+=(s,e)=>{if(!(e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase)) ShowMenu();};
        }
        void UpdateMonitor(){
            var info=new MonitorInfo{size=Marshal.SizeOf(typeof(MonitorInfo))};
            var handle=new WindowInteropHelper(this).Handle;
            var src=PresentationSource.FromVisual(this);
            if(src!=null && GetMonitorInfo(MonitorFromWindow(handle,2),ref info)){
                var m=src.CompositionTarget.TransformFromDevice;
                area=new Rect(m.Transform(new Point(info.wl,info.wt)),m.Transform(new Point(info.wr,info.wb)));
            }
        }
        static double Clamp(double value,double low,double high){return Math.Max(low,Math.Min(value,high));}
        void Persist(){dirty=true;saveTimer.Stop();saveTimer.Start();}
        void Flush(){
            saveTimer.Stop();if(!dirty)return;
            try{saved.Write(saveFile);dirty=false;}
            catch(IOException){Title="星布小厨 · 暂时无法保存";}
            catch(UnauthorizedAccessException){Title="星布小厨 · 无法写入偏好";}
        }
        void RememberLocation(){
            var home=Target(HomeWidth,HomeHeight);
            saved.left=home.Left-Shadow;
            saved.top=home.Top-Shadow;
            Persist();
        }
        double FitZoom(int percent){
            // Keep at least one pane and a scrollable recipe on small work areas.
            return Math.Min(percent/100.0,Math.Min((area.Width-2*Shadow)/Pane,(area.Height-2*Shadow)/490));
        }
        void SetSize(int value){
            int next=Saved.Preset(value);
            if(saved.zoom==next)return;
            saved.zoom=next;Persist();
            RefreshSizeChoice();
            if(settingsOpen)sizes[next].Focus();
            Draw(retainMain:true,resizeOnly:true);
        }
        void ShowMenu(){
            var menu=OptionsMenu();
            Action<string,Action> add=(title,fn)=>{var item=new MenuItem{Header=title};item.Click+=(s,e)=>fn();menu.Items.Add(item);};
            add(saved.pinned?"取消置顶":"始终置顶",TogglePin);
            add(saved.autoLens?"关闭自动识菜":"开启自动识菜",ToggleLens);
            add("挂件设置",OpenSettings);
            menu.Items.Add(new Separator());
            add("使用说明",()=>{CloseSettings();mode="browse";side="help";Draw();});
            add("最小化",()=>WindowState=WindowState.Minimized);
            add("退出星布小厨",Close);menu.PlacementTarget=this;menu.IsOpen=true;
        }
        void KeyPress(object sender,KeyEventArgs e){
            if(settingsOpen){
                if(e.Key==Key.Escape){BackInSettings();e.Handled=true;}
                return;
            }
            if(e.Key==Key.Escape){
                if(mode=="browse" && side=="swap"){side="dish";Draw(retainMain:true);}
                else if(mode=="browse" && side=="dish")BackToList();
                else if(mode=="browse" && side!=""){side="";Draw();}
                else if(mode=="browse" && inArchive)ToggleArchive();
                else if(mode!="pill")Minify();else WindowState=WindowState.Minimized;
                e.Handled=true;
            }
            if((e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control) || (e.Key==Key.OemQuestion && !(Keyboard.FocusedElement is TextBox))){
                if(mode!="browse")Switch(Cards);
                else if(singleDetail){side="";Draw();}
                if(searchBox!=null){searchBox.Focus();searchBox.SelectAll();}e.Handled=true;
            }
        }
        void TogglePin(){Topmost=saved.pinned=!saved.pinned;Persist();Draw(false);}
        Button PinBtn(){return IconBtn(Pin,TogglePin,saved.pinned?"取消置顶":"始终置顶",saved.pinned?Mint:Muted,saved.pinned?Pale:Clear,36,saved.pinned);}
        FrameworkElement Handle(double w=18){
            var el=Box(Glyph(Grip,"#B3A487",16));el.Cursor=Cursors.SizeAll;el.Width=w;el.Height=33;
            el.ToolTip="拖动挂件 · 右键更多";el.MouseLeftButtonDown+=(s,e)=>{
                e.Handled=true;Finish();
                if(e.ButtonState==MouseButtonState.Pressed)DragMove();
                var visible=Current();
                UpdateMonitor();Anchor(visible);Draw(false,true);RememberLocation();
            };
            return el;
        }
        void Capture(){
            if(browsing!=null) browseY=browsing.VerticalOffset;
            if(matching!=null) matchY=matching.VerticalOffset;
            browsing=null;matching=null;searchBox=null;gridHost=null;refreshPrepHeader=null;
        }
        void Switch(int t){
            if(settingsOpen)CloseSettings();
            Capture();mode="browse";tab=t;filter="全部";quality=-1;query="";browseY=matchY=0;readyOnly=false;
            side=t==Produce && saved.bag.Count>0?"matches":"";
            if(t==Cards) dish=null;
            inArchive=false;
            Draw();
        }
        void Minify(){CloseSettings();mode="pill";side="";Draw();}
        void Pick(Dish d){
            fromPrep=side=="prep" && saved.prep.Contains(d.id);
            if(dish!=d || fromPrep){portions=1;swaps.Clear();}
            dish=d; side="dish";
            saved.recent.Remove(d.id); saved.recent.Insert(0,d.id);
            if(saved.recent.Count>12)saved.recent.RemoveAt(12);
            Persist();Draw();
        }
        void BackToList(){
            if(side=="swap"){side="dish";Draw(retainMain:true);return;}
            if(side=="dish" && fromPrep && saved.prep.Count>0)side="prep";
            else if((side=="bag"||side=="dish") && tab==Produce && saved.bag.Count>0)side="matches";
            else side="";
            Draw();
        }
        // Keep a stable, transparent host on the current monitor. Only the
        // visible paper gets input. Its size and position are animated in WPF.
        readonly Border mainSlot=new Border(),detailSlot=new Border(),pillSlot=new Border();
        readonly ScaleTransform presentation=new ScaleTransform();
        Point dock;
        double startScale=1,shown=1;
        bool twin,resizingPage;
        IntPtr PassThrough(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
            const int WM_NCHITTEST=0x84;
            if(msg==WM_NCHITTEST && live && IsLoaded && to.Width>0){
                long packed=lp.ToInt64();
                var p=PointFromScreen(new Point((short)packed,(short)(packed>>16)));
                if(!OverPaper(p)){handled=true;return new IntPtr(-1);}
            }
            return IntPtr.Zero;
        }
        bool OverPaper(Point p){
            return pages.Clip!=null && pages.Clip.FillContains(new Point(p.X-Canvas.GetLeft(shell),p.Y-Canvas.GetTop(shell)));
        }
        Rect Target(double w,double h){
            return new Rect(Clamp(dock.X-(toLeft?w:0),area.Left+Shadow,area.Right-w-Shadow),
                Clamp(dock.Y-(above?h:0),area.Top+Shadow,area.Bottom-h-Shadow),w,h);
        }
        void Anchor(Rect r){
            toLeft=r.X+r.Width/2>area.Left+area.Width/2;
            above=r.Y+r.Height/2>area.Top+area.Height/2;
            dock=new Point(Clamp(toLeft?r.Right:r.Left,area.Left+Shadow,area.Right-Shadow),
                           Clamp(above?r.Bottom:r.Top,area.Top+Shadow,area.Bottom-Shadow));
            double maxScale=FitZoom(Saved.Large);
            double w=Math.Min(Math.Ceiling(2*Pane*maxScale),area.Width-2*Shadow);
            double h=Math.Min(Math.Ceiling(Tall*maxScale),area.Height-2*Shadow);
            var host=Target(w,h);
            Width=w+2*Shadow;Height=h+2*Shadow;
            Left=host.X-Shadow;Top=host.Y-Shadow;
        }
        Rect Current(){
            if(to.Width<=0)return Target(HomeWidth,HomeHeight);
            return new Rect(Left+Canvas.GetLeft(shell),Top+Canvas.GetTop(shell),shell.Width,shell.Height);
        }
        void Draw(bool animate=true,bool retainMain=false,bool resizeOnly=false){
            if(!live)return;
            SyncLens();
            var old=Current();
            bool duo=mode=="browse" && side!="";
            scale=FitZoom(saved.zoom);
            double pane=Pane*scale;
            if(mode=="pill")pillSlot.Height=SmallH+LensHeight;
            double h=mode=="pill"?pillSlot.Height*scale:Math.Min(Tall*scale,area.Height-2*Shadow);
            resizingPage=resizeOnly && mode=="browse";
            bool wasSingle=singleDetail,wasShort=shortDetail;
            twin=duo && area.Width>=pane*2+Shadow*2;
            singleDetail=duo && !twin;
            shortDetail=h/scale-(singleDetail?49:0)<595;
            double w=mode=="pill"?HomeWidth:twin?pane*2:pane;
            bool list=mode=="browse" && !singleDetail;
            bool keep=list && retainMain && mainSlot.Child!=null && browsing!=null;
            bool keepDetail=resizeOnly && duo && detailSlot.Child!=null &&
                wasSingle==singleDetail && wasShort==shortDetail;
            if(!keep && !keepDetail)Capture();
            if(!keepDetail){
                if(matching!=null){matchY=matching.VerticalOffset;matching=null;}
                restoreAux=(!animate || resizeOnly) && auxiliary!=null?auxiliary.VerticalOffset:0;
                auxiliary=null;
            }
            // A replacement is built before it is attached. No clear/redraw gap
            // or whole-page fade, including when another input interrupts us.
            if(list && !keep)mainSlot.Child=Browser();
            if(mode=="pill")pillSlot.Child=Pill();
            if(duo && !keepDetail){
                FrameworkElement detail=side=="dish"?Recipe():side=="matches"?Matches():side=="swap"?Alternatives():
                    side=="bag"?Inventory():side=="prep"?PrepSheet():UsageGuide();
                if(singleDetail){
                    var controls=Line(Row(Handle(21),PinBtn(),IconBtn(Fold,Minify,"收回浮条",Muted,Light,32)),null,SettingsButton());
                    detail=Stack(MarginOf(controls,12,7,14),detail);
                }
                var frame=Box(detail,"#FFFAED",0);frame.BorderBrush=B("#DFD0AC");
                frame.BorderThickness=!twin?new Thickness(0):new Thickness(toLeft?0:1,0,toLeft?1:0,0);
                detailSlot.Child=frame;
            }
            mainSlot.Width=detailSlot.Width=Pane;
            if(mode=="browse")mainSlot.Height=detailSlot.Height=h/scale;
            mainSlot.IsHitTestVisible=list;detailSlot.IsHitTestVisible=duo;
            // Keep the outgoing pane under the moving clip while it contracts.
            bool contracting=old.Width>Pane*shown+.1;
            if(list)mainSlot.Visibility=Visibility.Visible;
            else if(singleDetail && !resizingPage)mainSlot.Visibility=Visibility.Collapsed;
            if(duo)detailSlot.Visibility=Visibility.Visible;
            else if(!contracting && mode!="pill")detailSlot.Visibility=Visibility.Collapsed;
            pillSlot.Visibility=mode=="pill"?Visibility.Visible:Visibility.Collapsed;
            var next=Target(w,h);
            if(clock.IsRunning && next==to && scale==endScale){Reveal(old);return;}
            ResizeTo(old,next,animate);
        }
        double endScale=1;
        void ResizeTo(Rect start,Rect target,bool animate){
            CompositionTarget.Rendering-=Frame;clock.Reset();
            from=start;to=target;startScale=shown;endScale=scale;
            if(!animate || !SystemParameters.ClientAreaAnimation || start==target){Finish();return;}
            duration=Math.Abs(scale-shown)>.001?195:Math.Abs(target.Height-start.Height)>90?245:205;
            Reveal(from);clock.Start();CompositionTarget.Rendering+=Frame;
        }
        void Reveal(Rect r){
            shell.Width=r.Width;shell.Height=r.Height;
            Canvas.SetLeft(shell,r.Left-Left);Canvas.SetTop(shell,r.Top-Top);
            double radius=Math.Min(r.Height/2,OuterRadius*shown);
            edge.CornerRadius=paper.CornerRadius=new CornerRadius(radius);
            shadow.CornerRadius=new CornerRadius(Contour.Inset(radius,3));
            edge.BorderThickness=new Thickness(2.5*shown);
            pages.Clip=Contour.Shape(r.Width,r.Height,radius);
            presentation.ScaleX=presentation.ScaleY=shown;
            double pane=Pane*shown,mainX=toLeft?r.Width-pane:0;
            // On a small screen, the detail pane slides over the list as two
            // panes become one. Keep both edges covered throughout the move.
            if(resizingPage && Math.Abs(mainSlot.Height*shown-r.Height)>.001)
                mainSlot.Height=detailSlot.Height=r.Height/shown;
            double detailX=mainX+(toLeft?-pane:pane);
            if(resizingPage && side!="")detailX=toLeft?0:r.Width-pane;
            else if(singleDetail || (mode=="pill" && mainSlot.Child==null))detailX=mainX;
            Canvas.SetLeft(mainSlot,mainX);
            Canvas.SetLeft(detailSlot,detailX);
            Canvas.SetLeft(pillSlot,toLeft?r.Width-SmallW*shown:0);
            foreach(FrameworkElement slot in pages.Children)
                Canvas.SetTop(slot,above?r.Height-slot.Height*shown:0);
            if(settingsOpen)PositionSettings(r);
        }
        static double Smooth(double t){
            if(t>=1)return 1;
            double s=1-t;return 1-s*s*s*(1+2*t);
        }
        void Frame(object sender,EventArgs args){
            double p=clock.Elapsed.TotalMilliseconds/duration;
            if(p>=1){Finish();return;}
            double u=Smooth(p);
            shown=startScale+(endScale-startScale)*u;
            Reveal(new Rect(from.X+(to.X-from.X)*u,from.Y+(to.Y-from.Y)*u,
                from.Width+(to.Width-from.Width)*u,from.Height+(to.Height-from.Height)*u));
        }
        void Finish(){
            CompositionTarget.Rendering-=Frame;clock.Reset();
            if(to.Width<=0)return;
            shown=scale;
            if(mode=="pill" || singleDetail){mainSlot.Visibility=Visibility.Collapsed;mainSlot.Child=null;}
            if(mode=="pill" || side==""){detailSlot.Visibility=Visibility.Collapsed;detailSlot.Child=null;}
            if(mode!="pill")pillSlot.Child=null;
            Reveal(to);resizingPage=false;
        }
    }
}
