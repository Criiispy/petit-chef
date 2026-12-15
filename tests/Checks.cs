using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;

namespace PetitKitchen {
    static class Checks {
        public static void That(bool ok,string detail){
            if(!ok)throw new Exception(detail);
        }
        [STAThread] public static int Main(){
            try{
                var timer=Stopwatch.StartNew();
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var b=new Book();
                var path=Path.Combine(Environment.CurrentDirectory,".work","test-"+Guid.NewGuid().ToString("N")+".json");
                if (b.Dishes.Count==12 && b.Dishes[0].id=="d9000"){
                    var rice=b.Find("菠萝烩饭").Single();
                    var bag=new Dictionary<string,int>{{"菠萝",1},{"小麦",1}};
                    That(b.Match(rice,bag).Ready && b.Match(rice,bag,2).Gap==2,"demo ingredient counts");
                    That(b.Reverse(bag).Any(p=>p.Dish==rice && p.Ready),"demo reverse lookup");
                    That(b.Prepare(new[]{rice,b.Find("草莓奶蛋糕").Single()},bag).Sum(p=>p.Gap)==4,"demo batch");
                    var demo=new Kitchen(b,path){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
                    demo.Show();demo.UpdateLayout();demo.Close();app.Shutdown();
                    Console.WriteLine("PASS demo window, reverse lookup and shared ingredients");
                    return 0;
                }
                File.WriteAllText(path,"{\"learned\":[\"d580\"],\"bag\":null,\"recent\":null,\"largeText\":true}");
                var partialProfile=Saved.Load(path,b);
                That(partialProfile.learned.SequenceEqual(new[]{"d580"}) && partialProfile.largeText &&
                    partialProfile.bag.Count==0 && partialProfile.recent.Count==0,"empty fields must not erase unrelated progress");
                File.WriteAllText(path,"{\"stars\":[\"d580\"],\"chef\":8,\"lower\":true,\"bag\":{\"蛋\":2,\"五色鲤\":2,\"橙百日菊\":1}}");
                var migrated=Saved.Load(path,b);
                That(migrated.myChef==0 && !migrated.largeText && migrated.learned.Count==0 && migrated.zoom==100 && migrated.bag.Count==1 && migrated.bag["蛋"]==2,"old settings migration and archived items");
                That(Saved.Preset(60)==Saved.Small && Saved.Preset(90)==Saved.Medium && Saved.Preset(160)==Saved.Large,"migrate old zoom");
                migrated.bag.Clear();migrated.Write(path);
                That(!File.ReadAllText(path).Contains("\"stars\""),"retired field persisted");
                var widget=new Kitchen(b,path){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
                widget.Show();
                widget.RunScenarios(timer);
                widget.Close();
                var restored=Saved.Load(path,b);
                That(restored.transparency==35 && restored.largeText,"transparency and type preference persistence");
                That(restored.zoom==120 && restored.myChef==3 && restored.learned.SequenceEqual(new[]{"d580"}) && restored.recipeRows && restored.itemRows && restored.sort==2,"view preference persistence");
                CheckEngine(b);CheckBatch(b);
                app.Shutdown();
                Console.WriteLine("PASS native UI, data and recipe checks");
                return 0;
            } catch(Exception e){Console.Error.WriteLine(e.ToString());return 1;}
        }
        static void CheckBatch(Book b){
            var soup=b.Dishes.Single(d=>d.name=="菌菇汤");
            var stew=b.Dishes.Single(d=>d.name=="菌菇鲜鱼羹");
            var stock=new Dictionary<string,int>{{"金针菇",2},{b.Options["鱼"].First(),1}};
            var parts=b.Prepare(new[]{soup,stew,soup},stock);
            That(parts.Single(p=>p.Key=="蘑菇").Need==3 && parts.Sum(p=>p.Have)==3 && parts.Sum(p=>p.Gap)==1,
                "two dishes cannot each claim the same mushroom");
            var cakes=b.Dishes.Where(d=>d.id=="d580"||d.id=="d545").ToList();
            var ordinary=new Dictionary<string,int>{{"草莓",2},{"奶",2},{"小麦",2},{"蛋",1}};
            var both=b.Prepare(cakes,ordinary);
            That(both.Single(p=>p.Key=="金色特等品质草莓").Gap==1 && both.Single(p=>p.Key=="奶").Need==2,"batch quality requirements");
            var specific=new Dish{slots=new[]{"草莓"}};
            var flexible=new Dish{slots=new[]{"水果"}};
            var overlap=b.Prepare(new[]{flexible,specific},new Dictionary<string,int>{{"草莓",1}});
            That(overlap.Sum(p=>p.Have)==1 && overlap.Sum(p=>p.Gap)==1,"generic and specific slots share stock");
            var all=b.Dishes.Where(b.CanPrepare).ToList();
            var total=b.Prepare(all,b.Items.Keys.ToDictionary(n=>n,n=>1));
            That(total.Sum(p=>p.Need)==all.Sum(d=>d.slots.Length) && total.SelectMany(p=>p.Used.Keys).Distinct().Count()==total.Sum(p=>p.Have),
                "no stock reuse across all recipes");
            Console.WriteLine("Combined ingredients and quality rules passed for "+all.Count+" fixed recipes");
        }
        static void CheckEngine(Book b){
            That(b.Dishes.Count==165 && b.Items.Count==463,"record counts");
            That(b.Dishes.Sum(x=>x.slots.Length)==421,"slot count");
            That(b.Dishes.Count(x=>x.Miracle)==8 && b.Dishes.Count(x=>x.slots.Length==0)==12,"no-recipe categories");
            That(b.Items.Values.All(i=>i.icon!="") && b.Options.Values.SelectMany(x=>x).All(b.Items.ContainsKey),"unverified items excluded");
            That(b.Items["白百合"].Quality==0 && b.Items["灿黄百合"].Quality==1 && b.Items["丰硕草莓"].Quality==2 && b.Items["星漫风铃草"].Quality==3,"quality grades");
            That(b.FindItems("","鲜花",1).Count()==28 && b.FindItems("蓝色","全部").Count()==48,"blue grade lookup");
            That(b.Options["蓝色水果"].Contains("晴蓝果王草莓")&&!b.Options["紫色稀有品质草莓"].Contains("晴蓝果王草莓"),"fruit color independent from quality");
            var bySection=b.Dishes.GroupBy(d=>d.Section).ToDictionary(g=>g.Key,g=>g.Count());
            That(bySection["简单"]==44 && bySection["招牌"]==43 && bySection["宴客"]==32 &&
                bySection["秘制"]==25 && bySection["什锦"]==9 && bySection["奇迹"]==8 && bySection["神秘"]==4,"kitchen sections");
            That(b.Dishes.Count(d=>d.Leveled && d.InLevel(1))==5 && b.Dishes.Count(d=>d.Leveled && d.InLevel(3))==26 &&
                b.Dishes.All(d=>d.InLevel(0) && d.InLevel(9)) && !b.Dishes.Any(d=>d.Miracle && d.InLevel(3)),"chef coverage");
            That(b.Dishes.GroupBy(d=>d.quality).OrderBy(g=>g.Key).Select(g=>g.Count()).SequenceEqual(new[]{4,60,63,38}),"dish colors");
            That(b.Find("蓝色").Count()==60 && b.Find("蓝色").All(d=>d.quality==1),"search by dish grade");
            var all=b.Items.Keys.ToDictionary(x=>x,x=>4);
            foreach(var name in b.Items.Keys) {
                var item=b.Items[name];
                if(item.icon!="") That(Kitchen.Bitmap(item.icon).PixelWidth>0,name);
                var viaReverse=b.Reverse(new Dictionary<string,int>{{name,1}}).ToList();
                That(viaReverse.All(v=>v.Have==1),"one unit used twice: "+name);
                That(viaReverse.Count==b.Dishes.Count(d=>d.slots.Any(k=>b.Options[k].Contains(name))),"index completeness: "+name);
            }
            foreach(var d in b.Dishes) {
                That(Kitchen.Bitmap(d.icon).PixelWidth>0,d.name);
                var enough=b.Match(d,all);
                That(enough.Ready==(d.slots.Length>0 && d.slots.All(k=>!k.Contains("荤"))),d.name+" verified");
            }
            var salad=b.Dishes.First(d=>d.id=="d484");
            var stock=new Dictionary<string,int>{{"甜瓜",1},{"苹果",1},{"丰硕水稻",1}};
            That(b.Match(salad,stock).Gap==1,"melon cannot be used twice");
            stock.Add("芒果",1);
            That(b.Match(salad,stock).Ready,"alternate assignment");
            stock["丰硕水稻"]=0;stock.Add("梦幻果王水稻",1);
            That(!b.Match(salad,stock).Ready,"gold cannot satisfy purple");
            var cake=b.Dishes.First(d=>d.id=="d580");
            That(b.Reverse(new Dictionary<string,int>{{"草莓",1}}).First().Dish==cake,"specific crop must rank before generic fruit");
            var flour=new Dictionary<string,int>{{"奶",3},{"小麦",2},{"草莓",1},{"奇异草莓",2}};
            That(b.Match(cake,flour,3).Gap==1 && b.Match(cake,flour,2).Ready,"quantity across variants");
            That(!b.Match(cake,flour,1,new Dictionary<string,string>{{"草莓","丰硕草莓"}}).Ready,"manual choice must be respected");
            var twice=b.Dishes.First(d=>d.id=="d509");
            var vegetables=new Dictionary<string,int>{{"番茄",1},{"土豆",2}};
            That(b.Match(twice,vegetables,2).Gap==1 && b.Match(twice,vegetables).Ready,"duplicate group");
            That(b.Find("牛奶").Any(d=>d.id=="d580") && b.FindItems("稻米","全部").Any(i=>i.name=="水稻"),"alias search");
            Console.WriteLine("Checked 463 single-item reverse lookups, 165 dishes, 421 slots and all icons");
        }
    }
    partial class Kitchen {
        static void Pump(int time=12) {
            var loop=new DispatcherFrame();
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(time)};
            timer.Tick+=(s,e)=>{timer.Stop();loop.Continue=false;};
            timer.Start();Dispatcher.PushFrame(loop);
        }
        static double CenterY(FrameworkElement element,UIElement host){
            return element.TranslatePoint(new Point(0,element.ActualHeight/2),host).Y;
        }
        static void CheckQualitySpacing(FrameworkElement pane,bool dishes){
            string prefix=dishes?"成品品质 · ":"品质 · ";
            var chips=Children(pane).OfType<SoftButton>().Where(b=>AutomationProperties.GetName(b).StartsWith(prefix)).ToArray();
            Checks.That(chips.Length==5,"quality choices missing");
            double right=0;
            foreach(var chip in chips){
                double x=chip.TranslatePoint(new Point(),pane).X;
                double face=chip.ActualWidth-2*chip.FaceInset;
                double text=((TextBlock)chip.Content).DesiredSize.Width;
                Checks.That(chip.ActualWidth>=(dishes?57:74) && face-text>=15,"quality label cramped or hit area reduced");
                Checks.That(x+chip.FaceInset-right>=7.5,"quality choices too close");
                right=x+chip.FaceInset+face;
            }
        }
        void CheckCentering(string name){
            foreach(var lines in Children(pages).OfType<StackPanel>().Where(p=>p.IsVisible && p.Parent is DockPanel &&
                    p.Orientation==Orientation.Vertical && p.Children.Count==2 && p.Children.OfType<TextBlock>().Count()==2)){
                var row=(DockPanel)lines.Parent;
                var detail=(TextBlock)lines.Children[1];
                double top=lines.Children[0].TranslatePoint(new Point(),row).Y;
                double bottom=detail.TranslatePoint(new Point(0,detail.ActualHeight),row).Y;
                Checks.That(Math.Abs((top+bottom-row.ActualHeight)/2)<=1,"row caption off center in "+name);
            }
            foreach(var tile in Children(pages).OfType<SoftButton>().Where(b=>b.IsVisible && b.Width==TileWidth-10 && b.Height==TileHeight-10)){
                var picture=Children(tile).OfType<Border>().First(b=>b.Height==86);
                var label=Children(tile).OfType<TextBlock>().Last();
                double top=picture.TranslatePoint(new Point(0,picture.ActualHeight),tile).Y;
                double target=(top+tile.ActualHeight-tile.Depth)/2;
                var center=label.TranslatePoint(new Point(label.ActualWidth/2,label.ActualHeight/2),tile);
                Checks.That(Math.Abs(center.X-tile.ActualWidth/2)<=1 && Math.Abs(center.Y-target)<=1,"tile caption off center "+label.Text);
            }
            if(settingsOpen && settingsCard.Child==settingsRoot){
                var icons=sizes.Values.Select(b=>CenterY(Children(b).OfType<Border>().First(f=>f.BorderThickness.Left>0),b)).ToList();
                Checks.That(icons.Max()-icons.Min()<=1.01,"window sizes do not share a center line");
            }
        }
        void Snapshot(string name,ContextMenu popup=null){
            Finish();UpdateLayout();Pump(245);UpdateLayout();
            CheckCentering(name);
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(Width),(int)Math.Ceiling(Height),96,96,PixelFormats.Pbgra32);
            bmp.Render(stage);
            // The menu has its own popup window. Place it at its real screen offset.
            if(popup!=null){
                var location=stage.PointFromScreen(popup.PointToScreen(new Point()));
                var overlay=new DrawingVisual();
                using(var dc=overlay.RenderOpen()){
                    dc.DrawRectangle(new VisualBrush(popup),null,new Rect(location,
                        new Size(popup.ActualWidth*shown,popup.ActualHeight*shown)));
                }
                bmp.Render(overlay);
            }
            int x=Math.Max(0,(int)Math.Round(Canvas.GetLeft(shell))-10),y=Math.Max(0,(int)Math.Round(Canvas.GetTop(shell))-10);
            int w=Math.Min(bmp.PixelWidth-x,(int)Math.Round(shell.Width)+20);
            int h=Math.Min(bmp.PixelHeight-y,(int)Math.Round(shell.Height)+20);
            var crop=new CroppedBitmap(bmp,new Int32Rect(x,y,w,h));
            if(settingsOpen && settingsCard.Child==settingsRoot){
                var pixel=new byte[4];
                crop.CopyPixels(new Int32Rect(100,40,1,1),pixel,4,0);
                Checks.That(Math.Abs(pixel[3]-255*shell.Opacity)<2,"rendered widget opacity");
                foreach(var item in sizes){
                    var point=item.Value.TranslatePoint(new Point(17,30),stage);
                    bmp.CopyPixels(new Int32Rect((int)point.X,(int)point.Y,1,1),pixel,4,0);
                    Checks.That(pixel[3]==255 && (pixel[1]>pixel[2])==(item.Key==saved.zoom),
                        "wrong size highlight or faded controls "+item.Key);
                }
            }
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(crop));
            Directory.CreateDirectory("preview");
            using(var f=File.Create("preview/"+name+".png"))encoder.Save(f);
            Checks.That(shell.Width>0 && !clock.IsRunning,"animation did not complete");
        }
        static IEnumerable<DependencyObject> Children(DependencyObject root) {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var o=VisualTreeHelper.GetChild(root,i);yield return o;
                foreach(var c in Children(o))yield return c;
            }
        }
        void Tap(string text){
            UpdateLayout();
            var el=Children(settingsOpen?settingsLayer:pages).OfType<Button>().FirstOrDefault(b=>b.IsVisible && AutomationProperties.GetName(b).StartsWith(text));
            Checks.That(el!=null && el.IsEnabled,"button not found: "+text);
            el.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,el));UpdateLayout();
        }
        void CheckCelebration(bool offCenter){
            UpdateLayout();
            var button=Children(detailSlot).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="会做了！");
            var local=offCenter?new Point(13,25):new Point(button.ActualWidth/2,button.ActualHeight/2);
            var at=button.TranslatePoint(local,stage);
            int before=stage.Children.OfType<ConfettiBurst>().Count();
            if(offCenter)MarkLearned(dish,true,button,at);
            else Tap("会做了！");
            // A second click on the outgoing recipe must not produce a second burst.
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
            Finish();UpdateLayout();
            var bursts=stage.Children.OfType<ConfettiBurst>().ToArray();
            Checks.That(bursts.Length==before+(SystemParameters.ClientAreaAnimation?1:0),"one burst per learned recipe");
            if(!SystemParameters.ClientAreaAnimation)return;
            var burst=bursts.Last();
            Checks.That(!burst.IsHitTestVisible && side!="dish","celebration should leave navigation available");
            var image=new RenderTargetBitmap((int)Math.Ceiling(Width),(int)Math.Ceiling(Height),96,96,PixelFormats.Pbgra32);
            image.Render(burst);
            var pixel=new byte[4];
            image.CopyPixels(new Int32Rect((int)at.X,(int)at.Y,1,1),pixel,4,0);
            Checks.That(pixel[3]>0,"burst missed its original click position");
        }
        void WaitForCelebration(){
            if(SystemParameters.ClientAreaAnimation)Pump((int)(ConfettiBurst.Seconds*1000)+140);
            Checks.That(!stage.Children.OfType<ConfettiBurst>().Any(),"completed confetti still on stage");
        }
        ContextMenu OpenOptions(string button){
            Tap(button);Pump(75);
            var menu=PresentationSource.CurrentSources.Cast<PresentationSource>().Where(p=>p.RootVisual!=null)
                .SelectMany(p=>Children(p.RootVisual)).OfType<ContextMenu>().FirstOrDefault(m=>m.IsOpen);
            Checks.That(menu!=null && !settingsOpen,"menu unavailable for "+button);
            menu.UpdateLayout();
            return menu;
        }
        void TapOption(string button,string entry){
            var menu=OpenOptions(button);
            var item=menu.Items.OfType<MenuItem>().Single(i=>AutomationProperties.GetName(i)==entry);
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));menu.IsOpen=false;
            UpdateLayout();
        }
        void CheckChoiceAnchor(ContextMenu menu,bool active){
            var button=menu.PlacementTarget as Button;
            bool above=tab==Cards;
            Checks.That(button!=null && menu.Placement==(above?System.Windows.Controls.Primitives.PlacementMode.Top:
                System.Windows.Controls.Primitives.PlacementMode.Bottom),"choice menu placement");
            var parts=Children((DependencyObject)button.Content).ToList();
            var icons=parts.OfType<System.Windows.Shapes.Path>().ToArray();
            Checks.That(icons.Last().Data.ToString()==Geometry.Parse(above?Up:Down).ToString(),"arrow must follow popup direction");
            var ink=B(active?Mint:Muted);
            Checks.That(button.Background==B(active?Pale:Light) && icons.All(icon=>icon.Stroke==ink) &&
                parts.OfType<TextBlock>().Single().Foreground==ink,"choice menu active colors");
        }
        void CheckChefMenu(string preview=null){
            var menu=OpenOptions("我的厨艺 · "+ChefLevels[saved.myChef]);
            var options=menu.Items.OfType<MenuItem>().ToList();
            Checks.That(options.Count==10 && options.Single(o=>o.IsChecked)==options[saved.myChef],"selected chef level");
            Checks.That(options.All(o=>o.ActualHeight>=35 && o.IsVisible) && options.Last().TranslatePoint(
                new Point(0,options.Last().ActualHeight),menu).Y<=menu.ActualHeight+1,"chef menu entries clipped");
            CheckChoiceAnchor(menu,saved.myChef>0);
            if(preview!=null)Snapshot(preview,menu);
            menu.IsOpen=false;
            var sort=OpenOptions("排序 · ");
            CheckChoiceAnchor(sort,true);
            sort.IsOpen=false;
        }
        bool Covered(){
            var bounds=pages.Children.Cast<Border>().Where(b=>b.Visibility==Visibility.Visible && b.Child!=null && b.Opacity==1)
                .Select(b=>new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width*shown,b.Height*shown)).ToArray();
            return new[]{.04,.5,.96}.All(x=>new[]{.06,.5,.94}.All(y=>
                bounds.Any(rect=>rect.Contains(new Point(x*shell.Width,y*shell.Height)))));
        }
        void AssertStableFrames(Rect native){
            int frames=0;
            bool stable=true;
            EventHandler inspect=(s,e)=>{
                frames++;
                stable &= new Rect(Left,Top,Width,Height)==native;
                stable &= shell.Width>0 && shell.Height>0 && shell.Opacity==1;
                stable &= Covered();
                stable &= !Children(pages).OfType<ScrollViewer>().Any(v=>v.Opacity<.999);
            };
            CompositionTarget.Rendering+=inspect;
            for(int i=0;i<4;i++){
                Switch(Produce);Pump(18);
                Tap("鲜花");Pump(21);
                Switch(Cards);Pump(20);
                Tap("菜品分类 · 简单");Pump(19);Tap("菜品分类 · 全部");Pump(18);
                Pick(book.Dishes.First(d=>d.id=="d580"));Pump(33);
                Tap("增加数量");Pump(21);
                BackToList();Pump(31);
                SetSize(Saved.Small);Pump(35);SetSize(Saved.Large);Pump(33);SetSize(Saved.Medium);Pump(38);
            }
            Pump(270);
            CompositionTarget.Rendering-=inspect;
            Console.WriteLine("Inspected {0} live presentation frames",frames);
            Checks.That(stable && frames>10,"unexpected blank, opacity dip or native resize");
        }
        void CheckFormulaLayout(){
            var host=new Border{Visibility=Visibility.Hidden};
            stage.Children.Add(host);
            foreach(var d in book.Dishes.Where(d=>d.slots.Length>0))
            foreach(bool interactive in new[]{false,true}){
                var plan=book.Match(d,saved.bag);
                var tray=Formula(plan,interactive);host.Child=tray;
                host.Measure(new Size(406,90));host.Arrange(new Rect(0,0,406,90));host.UpdateLayout();
                var symbols=Children(tray).OfType<System.Windows.Shapes.Path>().Where(p=>p.Stroke==B("#A38455")).ToList();
                Checks.That(symbols.Count==plan.Parts.Length,"incomplete formula "+d.name);
                var arrow=Children(tray).OfType<System.Windows.Shapes.Path>().Single(p=>p.Data.ToString()==Geometry.Parse(Arrow).ToString());
                double axis=arrow.TranslatePoint(new Point(10,10),tray).Y;
                Checks.That(symbols.All(p=>Math.Abs(p.TranslatePoint(new Point(10,10),tray).Y-axis)<=1.01) &&
                    Children(tray).OfType<Image>().All(i=>Math.Abs(CenterY(i,tray)-axis)<=1.01),
                    "formula images and operators misaligned "+d.name);
                Checks.That(tray.ActualWidth<=406 && tray.DesiredSize.Width<=406,"formula width "+d.name);
                foreach(var text in Children(tray).OfType<TextBlock>()){
                    if(text.Text.Length<3)continue;
                    var face=new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch);
                    var measured=new FormattedText(text.Text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                        face,text.FontSize,text.Foreground,VisualTreeHelper.GetDpi(text).PixelsPerDip);
                    Checks.That(measured.Width<=text.ActualWidth+1,"clipped formula label "+text.Text+" in "+d.name);
                }
            }
            stage.Children.Remove(host);
            Console.WriteLine("Formula symbols and large captions checked for all recipes with ingredients");
        }
        void CheckPrep(){
            var oldBag=saved.bag;
            var recent=saved.recent.ToList();
            saved.bag=new Dictionary<string,int>{{"金针菇",2},{book.Options["鱼"].First(),3}};
            foreach(string name in new[]{"菌菇汤","菌菇鲜鱼羹","时鱼汤","炒蟹贝"}){
                searchBox.Text=name;UpdateLayout();
                var previous=browsing;
                Tap("加入备料单 · "+name);Finish();
                Checks.That(previous==browsing,"selection reloaded the list");
                Checks.That(side=="" && query==name,"add should not open the recipe or clear search");
            }
            searchBox.Text="蟹贝";UpdateLayout();
            Checks.That(saved.prep.Count==4 && saved.learned.Count==0,"selection independent of learned dishes");
            var symbols=Children(browsing).OfType<System.Windows.Shapes.Path>();
            Checks.That(symbols.Count(p=>p.Data.ToString()==Geometry.Parse(Plus).ToString())==2,"cooker plus crab plus shellfish");
            Tap("从备料单移出 · 炒蟹贝");Finish();
            Checks.That(saved.prep.Count==3 && side=="","remove without navigating");
            Tap("加入备料单 · 炒蟹贝");Finish();
            searchBox.Text="菌菇";Tap("备料单 4 道");Finish();Snapshot("prep");
            if(twin){
                searchBox.Text="炒蟹贝";UpdateLayout();
                var previous=browsing;
                Tap("从备料单移出 · 炒蟹贝");Finish();
                Checks.That(side=="prep" && saved.prep.Count==3 && previous==browsing,"live changes from formula rows");
                Tap("加入备料单 · 炒蟹贝");Finish();searchBox.Text="";
            }
            Checks.That(side=="prep" && Children(auxiliary).OfType<TextBlock>().Any(t=>t.Text=="蘑菇 ×3"),"merged shopping totals");
            Checks.That(Saved.Load(saveFile,book).prep.SequenceEqual(saved.prep),"selection persists in order");
            Tap("待做菜品");Finish();Snapshot("prep-dishes");
            Tap("移出待做菜品 · 炒蟹贝");Finish();
            Tap("清空备料单");Finish();
            Checks.That(saved.prep.Count==0 && saved.bag.Count==2,"prep clear keeps ingredients");
            Tap("撤销清空");Finish();
            Checks.That(saved.prep.Count==3,"restore cleared selection");
            Tap("查看待做配方 · 菌菇鲜鱼羹");Finish();
            Checks.That(side=="dish" && dish.name=="菌菇鲜鱼羹" && portions==1,"cook from selection");
            Tap("返回备料单");Finish();Tap("用料合计");Finish();
            Tap("做下一道");Finish();Tap("会做了！");Finish();WaitForCelebration();
            var reloaded=Saved.Load(saveFile,book);
            Checks.That(side=="prep" && reloaded.prep.Count==2 && reloaded.learned.SequenceEqual(new[]{"d581"}) &&
                reloaded.bag["金针菇"]==2,"learn removes only that recipe and leaves manual stock untouched");
            Tap("待做菜品");Finish();
            Tap("移出待做菜品 · 菌菇鲜鱼羹");Finish();Tap("移出待做菜品 · 时鱼汤");Finish();
            Checks.That(side=="" && !saved.prep.Any(),"return to recipes after last removal");
            saved.learned.Clear();
            var oldArea=area;var home=Target(HomeWidth,HomeHeight);
            Minify();Finish();area=new Rect(oldArea.TopLeft,new Size(975,680));Anchor(new Rect(area.Left+20,area.Top+20,HomeWidth,HomeHeight));
            SetSize(Saved.Large);Finish();Switch(Cards);Finish();
            Tap("设置");Tap("文字大小 · 大字");Tap("关闭设置");Finish();
            CheckFormulaLayout();
            searchBox.Text="梦幻草莓奶蛋糕";Tap("加入备料单 · 梦幻草莓奶蛋糕");Finish();
            var row=Children(browsing).OfType<Button>().First(b=>AutomationProperties.GetName(b).StartsWith("梦幻草莓奶蛋糕"));
            Checks.That(Children(row).OfType<System.Windows.Shapes.Path>().Count(p=>p.Data.ToString()==Geometry.Parse(Plus).ToString())==4,"four recipe plus signs");
            Tap("备料单 1 道");Finish();UpdateLayout();
            Checks.That(singleDetail && side=="prep","single pane prep");
            Tap("做下一道");Finish();Tap("会做了！");Finish();WaitForCelebration();
            Checks.That(saved.prep.Count==0 && side=="" && !singleDetail,"return to list after completing batch");
            Tap("设置");Tap("文字大小 · 标准");Tap("关闭设置");Finish();
            Minify();Finish();SetSize(Saved.Medium);Finish();
            area=oldArea;Anchor(home);saved.learned.Clear();saved.bag=oldBag;saved.recent=recent;Persist();Switch(Cards);Finish();
            Console.WriteLine("Prep sheet, separate click targets, persisted selection, undo and cooking flow passed");
        }
        void CheckRowFit(ScrollViewer list){
            var cards=Children(list).OfType<Button>().Where(b=>b.Content is StackPanel).ToList();
            var row=cards[2];
            double end=row.TranslatePoint(new Point(0,row.ActualHeight),list).Y;
            Checks.That(end<=list.ActualHeight+.5 || shell.Height/scale<Tall-1,
                "third formula cut off: "+end+"/"+list.ActualHeight+" large "+saved.largeText);
        }
        void CheckNameWidths(){
            // Exercise the actual tile template at the largest text size.
            var host=new Border{Visibility=Visibility.Hidden};stage.Children.Add(host);
            foreach(string name in book.Dishes.Select(d=>d.name).Concat(book.Items.Keys)
                .GroupBy(n=>n.Length).Select(g=>g.First())){
                host.Child=Tile(name,new Grid(),()=>{},false,name,null,null);
                host.Measure(new Size(TileWidth,TileHeight));host.Arrange(new Rect(0,0,TileWidth,TileHeight));host.UpdateLayout();
                var title=Children(host).OfType<TextBlock>().Single(t=>t.Text==name);
                var face=new Typeface(title.FontFamily,title.FontStyle,title.FontWeight,title.FontStretch);
                var measured=new FormattedText(name,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    face,title.FontSize,title.Foreground,VisualTreeHelper.GetDpi(title).PixelsPerDip);
                Checks.That(measured.Width<=title.ActualWidth+.5 && title.FontSize>=16,"clipped large tile caption "+name);
            }
            stage.Children.Remove(host);
        }
        static void CheckTextLink(Button link){
            var caption=Children(link).OfType<TextBlock>().Single();
            double center=caption.TranslatePoint(new Point(caption.ActualWidth/2,0),link).X;
            Checks.That(link.ActualWidth>=360 && link.ActualHeight>=44 && Math.Abs(center-link.ActualWidth/2)<=1,
                "settings link alignment or click area");
            Checks.That(!Children(link).Any(x=>x is Image || x is System.Windows.Shapes.Shape) && link.ToolTip==null,
                "unexpected icon or tooltip on settings link");
            // Hold at the top edge and move horizontally. The press animation must
            // not move the hit target out from under the pointer before release.
            var host=(UIElement)VisualTreeHelper.GetParent(link);
            var edge=link.TranslatePoint(new Point(center,.25),host);
            link.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
                RoutedEvent=PreviewMouseLeftButtonDownEvent});
            Pump(110);
            edge.X+=2;
            var hit=host.InputHitTest(edge) as DependencyObject;
            Checks.That(hit==link || (hit!=null && link.IsAncestorOf(hit)),
                "press moved the settings link hit area: "+caption.Text);
            link.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
                RoutedEvent=PreviewMouseLeftButtonUpEvent});
            Pump(145);
        }
        void CheckAbout(bool large){
            var root=settingsCard.Child;var list=browsing;var detail=detailSlot.Child;
            Checks.That(!Children(root).OfType<TextBlock>().Any(x=>x.Text.Contains("木木攻略")),"credits exposed before click");
            CheckTextLink(aboutLink);
            Tap("关于小厨");Snapshot(large?"about-large":"about");
            CheckTextLink(noticeLink);
            foreach(var action in Children(settingsCard).OfType<Button>()){
                string name=AutomationProperties.GetName(action);
                if(name!="关闭设置" && name!="返回设置")continue;
                var center=action.TranslatePoint(new Point(action.ActualWidth/2,action.ActualHeight/2),settingsCard);
                double edge=name=="关闭设置"?settingsCard.ActualWidth-center.X:center.X;
                Checks.That(Math.Abs(edge-OptionsRadius)<=1 && Math.Abs(center.Y-OptionsRadius)<=1,
                    "header controls are not concentric with panel corners");
            }
            Checks.That(!Children(settingsCard).OfType<Image>().Any() && Children(settingsCard).OfType<Button>().All(b=>b.ToolTip==null),
                "image or overlapping tooltip on about page");
            var labels=Children(settingsCard).OfType<TextBlock>().Select(t=>t.Text).ToList();
            Checks.That(labels.Contains("v"+typeof(Kitchen).Assembly.GetName().Version.ToString(3)) &&
                labels.Contains(ReadNotice("review.txt").Trim().Replace('-','.')) &&
                labels.Any(s=>s.Contains("免费分享") && s.Contains("非官方")) &&
                labels.Any(s=>s.Contains("木木攻略")),"missing version, date, status or sources");
            Checks.That(Canvas.GetTop(settingsCard)+settingsCard.ActualHeight*shown<=settingsLayer.Height+1,"about off screen");
            Checks.That(labels.Contains("Criiispy"),"author missing");
            Tap("完整来源与许可");UpdateLayout();Pump(220);
            CheckTextLink(fullNoticeLink);
            var summary=Children(settingsCard).OfType<TextBlock>().Select(t=>t.Text).ToList();
            var required=new[]{"木木攻略","Starcove","星布谷星笺","CozyGameData","Miracle Parade","Petit Planet Recipes Wiki",
                "Petit Planet 101","CC BY-SA 4.0","SIL OFL 1.1"};
            Checks.That(required.All(summary.Contains) && !summary.Any(s=>s.Contains("https://")),"source overview incomplete or cluttered");
            Snapshot(large?"notices-large":"notices");
            Tap("查看链接与许可原文");UpdateLayout();
            var text=Children(settingsCard).OfType<TextBox>().Single();
            Checks.That(text.IsReadOnly && text.Text.Contains("非商业使用许可") && text.Text.Contains("Criiispy") &&
                text.Text.Contains("mumu-petitplanet.com") && text.Text.Contains("planet_wiki") &&
                text.Text.Contains("BWIKI") && text.Text.Contains("creativecommons.org/licenses/by-sa/4.0/") &&
                text.Text.Contains("SIL OPEN FONT LICENSE") && text.Text.Contains("Copyright 2018"),"bundled credits incomplete");
            if(!large)Snapshot("notices-full");
            text.ScrollToEnd();UpdateLayout();
            Checks.That(text.VerticalOffset>0,"notices cannot scroll");
            Tap("返回完整来源与许可");Tap("返回关于小厨");Tap("返回设置");
            Checks.That(settingsCard.Child==root && browsing==list && detailSlot.Child==detail && saved.largeText==large,
                "returning from about changed the underlying screen");
        }
        void CheckTypography(){
            saved.bag=new Dictionary<string,int>{{"草莓",1},{"蛋",1},{"草鱼",1},{"珠贝",1}};
            saved.matchSort=2;Switch(Produce);Finish();Tap("菜品分类 · 简单");Finish();UpdateLayout();
            Checks.That(SortedMatches().Count==24 && SortedMatches().Count(p=>p.Ready)==1,"reference ingredient screen");
            bool twinView=twin;
            var pane=twinView?mainSlot:detailSlot;
            var scopeBefore=scope;
            if(twinView){
                var button=Children(pane).OfType<Button>().First(b=>AutomationProperties.GetName(b)=="菜谱");
                var label=Children(button).OfType<TextBlock>().First(t=>t.Text=="菜谱");
                Checks.That(TextOptions.GetTextRenderingMode(label)==TextRenderingMode.Auto && label.FontSize==18,"desktop label rendering");
                button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
                Pump(170);
                Checks.That(button.RenderTransform.Value.IsIdentity,"hover scaled type or artwork");
                button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseLeaveEvent});
            }
            Snapshot("reading");CheckRowFit(matching);
            CheckQualitySpacing(detailSlot,true);if(twinView)CheckQualitySpacing(mainSlot,false);
            var original=Current();var originalList=matching;
            var name=Children(matching).OfType<TextBlock>().First(t=>t.Text=="肉饼蒸蛋");
            Checks.That(name.FontSize==18,"regular dish name");
            Tap("设置");Tap("文字大小 · 大字");Pump(70);
            Checks.That(settingsOpen && saved.largeText && Current()==original && name.FontSize==20 &&
                matching==originalList && scope==scopeBefore,"independent live type switch");
            Checks.That(Canvas.GetTop(settingsCard)+settingsCard.ActualHeight*shown<=settingsLayer.Height,"settings clipped");
            CheckAbout(true);
            Tap("关闭设置");Snapshot("reading-large");CheckRowFit(matching);CheckNameWidths();
            CheckQualitySpacing(detailSlot,true);if(twinView)CheckQualitySpacing(mainSlot,false);
            CheckChefMenu("chef-matches");
            Checks.That(Saved.Load(saveFile,book).largeText,"type choice did not persist");
            Tap("设置");Tap("文字大小 · 标准");Tap("关闭设置");Pump(45);
            Checks.That(name.FontSize==18 && saved.zoom==Saved.Medium && saved.bag.Count==4,"restore regular text");
            saved.matchSort=0;saved.bag.Clear();normal=new DishFilter();Switch(Cards);Finish();
        }
        public void RunScenarios(Stopwatch timer){
            Pump(60);
            Checks.That(live && Topmost,"widget load and topmost");
            Console.WriteLine("Initial window {0} ms; private memory {1:0.0} MB",timer.ElapsedMilliseconds,Process.GetCurrentProcess().PrivateMemorySize64/1048576.0);
            foreach(var weight in new[]{FontWeights.Normal,FontWeights.Bold}){
                GlyphTypeface face;
                var tf=new Typeface(FontFamily,FontStyles.Normal,weight,FontStretches.Normal);
                bool loaded=tf.TryGetGlyphTypeface(out face);
                Checks.That(loaded && face.FontUri.Scheme=="pack" && face.FontUri.AbsolutePath.EndsWith(
                    weight==FontWeights.Bold?"bold.ttf":"regular.ttf"),"packaged typeface "+weight);
                Checks.That(book.Items.Keys.Concat(book.Dishes.Select(d=>d.name)).SelectMany(n=>n)
                    .All(c=>face.CharacterToGlyphMap.ContainsKey(c)),"missing character in local typeface");
            }
            Snapshot("home");
            CheckLens();
            OpenSettings();Tap("关于小厨");Tap("关闭设置");Finish();
            Checks.That(mode=="pill" && !settingsOpen && shell.Width==HomeWidth,"return to floating bar after settings");
            Tap("取消置顶");Checks.That(!Topmost,"unpin");Tap("始终置顶");
            Tap("按成品找菜谱");Pump(365);
            Checks.That(!clock.IsRunning && shell.Width==Pane,"open primary");
            Snapshot("recipes");
            CheckTypography();
            var menu=OptionsMenu();var menuItem=new MenuItem{Header="等级升序",IsChecked=true};menu.Items.Add(menuItem);
            menu.IsOpen=true;Pump(90);menu.UpdateLayout();
            Checks.That(menu.IsOpen && menuItem.ActualHeight>=35,"menu");menu.IsOpen=false;
            Tap("菜品分类 · 简单");Checks.That(Filtered().Count()==44,"simple kitchen tab");
            CheckChefMenu();
            TapOption("我的厨艺 · 不限","3 级");Finish();
            Checks.That(!settingsOpen && saved.myChef==3,"direct chef selection");
            CheckChefMenu("chef-menu");
            Checks.That(Saved.Load(saveFile,book).myChef==3,"chef menu choice did not persist");
            Tap("设置");Checks.That(AutomationProperties.GetItemStatus(chefChoices[3])=="已选择","sync shortcut with settings");
            Tap("关闭设置");Finish();
            Checks.That(Filtered().Count()==26 && Filtered().All(d=>d.level<=3),"level and lower");Snapshot("levels");
            Tap("菜品分类 · 招牌");Finish();Checks.That(!Filtered().Any(),"chef excludes locked dishes");
            Snapshot("locked");
            var reset=Children(gridHost).OfType<Button>().Single();
            double buttonX=reset.TranslatePoint(new Point(reset.ActualWidth/2,0),mainSlot).X;
            Checks.That(Math.Abs(buttonX-mainSlot.ActualWidth/2)<=1,"empty results reserve scrollbar space");
            Tap("暂看全部等级");Checks.That(Filtered().Count()==43 && saved.myChef==3,"temporary preview");
            Tap("恢复我的厨艺筛选");Checks.That(!Filtered().Any() && !normal.allLevels,"restore chef limit");
            Tap("菜品分类 · 全部");
            Tap("设置");Tap("我的厨艺 · 不限");Tap("关闭设置");CheckChefMenu();
            Tap("成品品质 · 蓝色");Checks.That(Filtered().Count()==60,"blue only");
            Tap("菜品分类 · 招牌");Checks.That(Filtered().Count()==14,"blue signature");
            Snapshot("blue-dishes");
            Tap("草莓奶蛋糕");Finish();Snapshot("learn-action");CheckCelebration(false);
            Checks.That(Filtered().Count()==13 && scope.section=="招牌" && scope.quality==1,"retain blue signature filters");
            Tap("香米糕");Finish();CheckCelebration(true);Tap("已会做 · 查看");Finish();
            WaitForCelebration();
            Checks.That(Filtered().Count()==2 && Filtered().First().name=="香米糕","most recently learned first");
            Tap("香米糕");Finish();Tap("移回图鉴");Finish();
            Tap("草莓奶蛋糕");Finish();Tap("移回图鉴");Finish();
            Checks.That(!stage.Children.OfType<ConfettiBurst>().Any(),"restoring a recipe should be quiet");
            Console.WriteLine("Learned recipe confetti, click position, quick navigation, cleanup and undo passed");
            Tap("返回图鉴");Finish();Checks.That(Filtered().Count()==14,"restore previous filters");
            Tap("菜品分类 · 全部");Tap("成品品质 · 全部");
            Tap("切换到配方视图");Snapshot("list");
            CheckRowFit(browsing);CheckPrep();
            Tap("设置");Tap("文字大小 · 大字");Tap("关闭设置");Pump(80);CheckRowFit(browsing);
            Tap("设置");Tap("文字大小 · 标准");Tap("关闭设置");
            Tap("切换到图鉴视图");Finish();
            var surface=new Rect(Left,Top,Width,Height);
            Tap("设置");Snapshot("settings");CheckAbout(false);
            var slider=transparency;
            var pageBeforeResize=mainSlot.Child;
            for(int value=0;value<=75;value+=5){
                slider.Value=value;
                Checks.That(slider==transparency && Math.Abs(shell.Opacity-(100-value)/100.0)<.001,"live transparency without remount");
            }
            slider.Value=35;Tap("窗口大小 · 大");Pump(240);
            Checks.That(saved.zoom==Saved.Large && Math.Abs(shell.Width-Pane*scale)<.5 && slider==transparency && mainSlot.Child==pageBeforeResize,"large preset");
            Snapshot("transparency");
            slider.Value=0;Tap("关闭设置");Snapshot("zoom");
            Tap("设置");Tap("窗口大小 · 中");Finish();Tap("关闭设置");
            Checks.That(!settingsOpen && saved.zoom==100 && shell.Opacity==1,"restore defaults");
            AssertStableFrames(surface);
            Switch(Cards);Finish();
            searchBox.Text="草莓奶蛋糕";UpdateLayout();
            Tap("草莓奶蛋糕");Pump(320);
            Checks.That(dish.id=="d580" && side=="dish","select dish");
            Snapshot("cake");
            Tap("会做了！");Finish();
            Checks.That(saved.learned.SequenceEqual(new[]{"d580"}) && !Filtered().Any(d=>d.id=="d580") && query=="草莓奶蛋糕","learned and filtered");
            Checks.That(Saved.Load(saveFile,book).learned.Contains("d580"),"save progress immediately");
            Tap("已会做 · 查看");Finish();WaitForCelebration();Snapshot("learned");
            Checks.That(Filtered().Single().id=="d580","find learned recipe");Tap("草莓奶蛋糕");Finish();Tap("移回图鉴");Finish();
            Tap("返回图鉴");Finish();
            Checks.That(query=="草莓奶蛋糕" && !saved.learned.Any() && Filtered().Any(d=>d.id=="d580"),"restore learned dish and search");
            Tap("草莓奶蛋糕");Finish();
            Tap("增加数量");Checks.That(portions==2,"portions");
            var previousDetails=detailSlot.Child;
            var previousScroll=auxiliary;
            bool regular=!shortDetail && !singleDetail;
            Tap("设置");Tap("窗口大小 · 小");Pump(70);
            Checks.That(!regular || (previousDetails==detailSlot.Child && auxiliary==previousScroll),"unexpected reload on resize");
            Tap("窗口大小 · 中");Finish();Tap("关闭设置");
            Checks.That(query=="草莓奶蛋糕" && dish.id=="d580" && portions==2 && side=="dish","settings preserve live details");
            Tap("食材");Finish();UpdateLayout();Pump(50);
            Tap("鲜花");Tap("品质 · 蓝色");Snapshot("blue");
            Tap("切换到明细视图");Snapshot("blue-list");
            Tap("切换到图鉴视图");Tap("品质 · 全部");Tap("全部");Finish();UpdateLayout();Pump(90);
            Checks.That(browsing.ScrollableHeight>14000,"inventory scroll extent");
            browsing.ScrollToBottom();Pump(100);UpdateLayout();
            string last=book.FindItems("","全部").Last().name;
            Checks.That(Children(browsing).OfType<Button>().Any(b=>AutomationProperties.GetName(b).StartsWith(last+"  ·")),"scroll to last item");
            Checks.That(Children(browsing).OfType<Button>().Count()<32,"viewport virtualization");
            var end=browsing.VerticalOffset;
            Tap("设置");Tap("窗口大小 · 小");Pump(90);Tap("窗口大小 · 中");Finish();Tap("关闭设置");Pump(80);
            Checks.That(Math.Abs(end-browsing.VerticalOffset)<1 && Children(browsing).OfType<Button>().Any(b=>AutomationProperties.GetName(b).StartsWith(last+"  ·")),"losing last visible item on resize");
            browsing.ScrollToTop();Pump(80);
            Tap("草莓");Pump(300);Snapshot("strawberry");
            Checks.That(side=="matches" && saved.bag.ContainsKey("草莓"),"one-click reverse");
            Tap("小麦");Tap("奶");Snapshot("ready");
            Tap("调整选中食材的数量");Snapshot("inventory");
            Tap("清空本次选择");Finish();UpdateLayout();
            var hint=Children(detailSlot).OfType<TextBlock>().Single(t=>t.Text=="还没选食材");
            var group=(StackPanel)((StackPanel)hint.Parent).Parent;
            Checks.That(Math.Abs(CenterY(group,detailSlot)-detailSlot.ActualHeight/2)<=2,"empty inventory with undo off center");
            Tap("恢复刚才的选择");Finish();
            Checks.That(saved.bag.Count==3,"restore ingredients after clearing");
            Tap("看能做什么");Finish();
            var cake=book.Dishes.First(d=>d.id=="d580");Pick(cake);Finish();Tap("减少数量");Snapshot("prepared");
            Tap("草莓 ×1");Snapshot("alternatives");Tap("丰硕草莓  ·");Finish();
            Checks.That(swaps["草莓"]=="丰硕草莓","switch the suggested ingredient");
            Switch(Cards);Finish();searchBox.Text="多果";Pick(book.Dishes.First(d=>d.id=="d484"));Snapshot("fruit");
            searchBox.Text="梦幻";Pick(book.Dishes.First(d=>d.id=="d545"));Snapshot("gold");

            saved.bag=new Dictionary<string,int>{{"蛋",1}};
            Tap("菜品分类 · 宴客");Tap("成品品质 · 金色");Finish();
            Switch(Produce);Finish();
            var sameIngredients=browsing;
            TapOption("我的厨艺 · 不限","3 级");Finish();
            Checks.That(saved.myChef==3 && side=="matches" && !SortedMatches().Any(),"chef limit on ingredient results");
            TapOption("我的厨艺 · 3 级","9 级");Finish();
            Checks.That(saved.myChef==9 && browsing==sameIngredients && saved.bag["蛋"]==1 && !settingsOpen,"chef menu keeps ingredient selection");
            Checks.That(scope.quality==3 && quality==-1 && scope.section=="宴客","carry dish scope independently of ingredient quality");
            Checks.That(SortedMatches().All(p=>p.Dish.Section=="宴客" && p.Dish.quality==3),"filter lookup by grade and tab");
            Checks.That(SortedMatches().Any(p=>p.Dish.id=="d545" && p.Gap==3),"gold ingredient recipe");
            var inventoryBefore=browsing;
            TapOption("筛选厨具","烤箱");Finish();
            Checks.That(browsing==inventoryBefore && scope.tool=="烤箱","cookware menu keeps ingredient list");UpdateLayout();Pump(35);
            Checks.That(SortedMatches().All(p=>p.Dish.tool=="烤箱"),"cookware filter on ingredient results");
            matching.ScrollToBottom();Pump(80);
            Snapshot("egg");
            Tap("梦幻草莓奶蛋糕");Finish();Tap("特等草莓 ×1");Snapshot("gold-options");
            Tap("梦幻果王草莓  ·");Finish();Checks.That(swaps["金色特等品质草莓"]=="梦幻果王草莓","choose gold");

            Tap("会做了！");Finish();
            Checks.That(!SortedMatches().Any(p=>p.Dish.id=="d545") && side=="matches","learned hidden from reverse lookup");
            WaitForCelebration();
            saved.learned.Clear();saved.myChef=0;normal=new DishFilter();
            Switch(Cards);Finish();
            saved.sort=1;Checks.That(Filtered().First().level==9 && !Filtered().Last().Leveled,"descending level and special recipes");
            saved.sort=2;Checks.That(Filtered().First().energy==book.Dishes.Max(d=>d.energy),"energy sort");
            saved.sort=0;Checks.That(Filtered().First().level==1,"default order remains stable");
            TapOption("更多分类","奇迹");Finish();Checks.That(Filtered().Count()==8,"other recipes");Snapshot("special");ChooseSection("全部");
            var normalArea=area;
            area=new Rect(area.TopLeft,new Size(980,672));Anchor(new Rect(area.Left+20,area.Top+20,HomeWidth,HomeHeight));
            SetSize(Saved.Large);Finish();
            Tap("设置");Tap("文字大小 · 大字");UpdateLayout();
            var linkBottom=aboutLink.TranslatePoint(new Point(0,aboutLink.ActualHeight),settingsLayer);
            Checks.That(linkBottom.Y<=settingsLayer.ActualHeight,"about button clipped on short screen");
            Tap("关于小厨");Finish();UpdateLayout();
            var aboutScroll=Children(settingsCard).OfType<ScrollViewer>().Single();
            aboutScroll.ScrollToEnd();UpdateLayout();Pump(35);
            double bottom=noticeLink.TranslatePoint(new Point(0,noticeLink.ActualHeight),settingsLayer).Y;
            Checks.That(bottom<=settingsLayer.ActualHeight && bottom>0,"cannot reach credits on short screen");
            Tap("完整来源与许可");BackInSettings();BackInSettings();
            Checks.That(settingsCard.Child==settingsRoot,"escape does not return to settings");
            Tap("文字大小 · 标准");Tap("关闭设置");Finish();
            Pick(cake);Finish();UpdateLayout();
            Checks.That(singleDetail && shell.Width<=area.Width-20 && shell.Height<=area.Height-20,"small screen single pane fallback");
            Snapshot("narrow");
            Tap("设置");Tap("窗口大小 · 中");Finish();Tap("关闭设置");Checks.That(!singleDetail,"restore two panes");
            Tap("设置");Tap("窗口大小 · 大");Checks.That(Covered(),"missing outgoing page at narrow width");
            Pump(55);Checks.That(Covered(),"blank pane while changing to single pane");
            Tap("窗口大小 · 中");Pump(48);Checks.That(Covered(),"uncovered page on interrupted resize");
            Tap("窗口大小 · 大");Finish();Tap("关闭设置");
            Minify();Pump(40);Checks.That(Covered(),"single detail disappears on fold");Finish();
            SetSize(Saved.Medium);Finish();
            area=normalArea;Anchor(new Rect(area.Left+20,area.Top+20,HomeWidth,HomeHeight));Switch(Cards);Finish();
            SetSize(Saved.Small);Finish();
            Checks.That(saved.zoom==70 && Math.Abs(shell.Width-Pane*.7)<.1,"small size");
            Snapshot("compact");CheckChefMenu();
            TapOption("排序 · 等级升序","等级降序");Finish();
            Checks.That(saved.sort==1 && saved.myChef==0,"sort and chef selectors independent");
            TapOption("排序 · 等级降序","等级升序");Finish();
            Console.WriteLine("Chef menu in both views, levels, settings sync, large type, compact size and sorting passed");
            SetSize(Saved.Medium);Finish();
            saved.bag=new Dictionary<string,int>{{"番茄",1},{"土豆",1}};
            var veg=book.Match(book.Dishes.First(d=>d.id=="d509"),saved.bag);
            Checks.That(veg.Ready && veg.Parts.Single().Used.Count==2,"both ingredients accounted for");
            Minify();Finish();
            foreach(bool left in new[]{true,false}) foreach(bool up in new[]{true,false}){
                var origin=new Rect(left?area.Right-HomeWidth-Shadow-1:area.Left+Shadow+1,
                    up?area.Bottom-HomeHeight-Shadow-1:area.Top+Shadow+1,HomeWidth,HomeHeight);
                Anchor(origin);Draw(false);
                var native=new Rect(Left,Top,Width,Height);
                Switch(Cards);Pump(35);Pick(cake);Pump(55);Minify();Pump(335);
                Checks.That(!clock.IsRunning && Math.Abs(Current().X-origin.X)<2 && Math.Abs(Current().Y-origin.Y)<2,
                    "unstable corner "+left+","+up);
                Switch(Cards);Finish();Pick(cake);Finish();UpdateLayout();
                var view=Current();
                Checks.That(area.Contains(view) && new Rect(Left,Top,Width,Height).Contains(view),"off screen");
                Checks.That(new Rect(Left,Top,Width,Height)==native,"native window churn during drawer transitions");
                Minify();Finish();
                Checks.That(!OverPaper(new Point(Width/2,Height/2)) && OverPaper(new Point(Current().X-Left+HomeWidth/2,Current().Y-Top+HomeHeight/2)),"transparent margin hit testing");
            }
            saved.largeText=true;saved.zoom=Saved.Large;saved.transparency=35;saved.sort=2;saved.myChef=3;saved.learned.Add("d580");saved.recipeRows=saved.itemRows=true;Persist();
            Console.WriteLine("Typography, settings, transparency, kitchen tabs, chef limits, product colors, learned recipes, rapid navigation and four monitor corners passed");
        }
    }
}
