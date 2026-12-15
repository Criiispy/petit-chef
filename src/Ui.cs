using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Resources;
using System.Reflection;
using System.Windows.Automation;
using Shape=System.Windows.Shapes;

namespace PetitKitchen {
    partial class Kitchen {
        const string Ink="#382F29", Muted="#69543F", Mint="#236B5C", Pale="#D5EDDB", Warm="#FFFAEB", Coral="#B64D35", Paper="#F8F1DC", Light="#ECE1C5", White="#FFFEF8", Clear="Transparent";
        const string Cocoa="#413832", Honey="#FFD066", Milk="#FFFAE9", Outline="#E2D4B5", Cream="#F9F2DE";
        const double TileWidth=146, TileHeight=142, CardRadius=23, OuterRadius=40;
        const string X="M4,4L16,16 M16,4L4,16", Chevron="M7,4 L13,10 7,16", Back="M13,4 L7,10 13,16",
            Check="M3,10 L8,15 17,5", Plus="M4,10H16 M10,4V16", Minus="M4,10H16",
            Pin="M6,3H14 M7,3L6,9 3,12V13H17V12L14,9 13,3 M10,13V18",
            SearchIcon="M14,14 L18,18 M15,8.6 A6.4,6.4 0 1 1 2.2,8.6 A6.4,6.4 0 1 1 15,8.6Z",
            Fold="M3,8H8V3 M17,12H12V17 M8,8L3,3 M12,12L17,17",
            Up="M4,13L10,7 16,13", Down="M4,7L10,13 16,7", Arrow="M3,10H17 M11,4L17,10 11,16",
            Grip="M6,4h.1 M6,10h.1 M6,16h.1 M12,4h.1 M12,10h.1 M12,16h.1",
            Spark="M10,1Q10,9 19,10Q10,10 10,19Q9,10 1,10Q10,9 10,1Z";
        static readonly Dictionary<string,Brush> BrushesByName=new Dictionary<string,Brush>();
        static Brush B(string color){
            Brush b;
            if(!BrushesByName.TryGetValue(color,out b)){
                b=(Brush)new BrushConverter().ConvertFromString(color);
                b.Freeze(); BrushesByName[color]=b;
            }
            return b;
        }
        static Brush Stationery(){
            // A small, quiet pattern stays on the paper behind the controls.
            // The tile repeats as the window expands without stretching.
            var drawing=new DrawingGroup();
            using(var dc=drawing.Open()){
                dc.DrawRectangle(B(Paper),null,new Rect(0,0,171,143));
                var pen=new Pen(B("#1AB49355"),1.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                dc.DrawGeometry(null,pen,Geometry.Parse("M29,21 Q29.5,27 35,28 Q29.5,29 29,35 Q28,29 23,28 Q28,27 29,21Z"));
                dc.DrawGeometry(null,pen,Geometry.Parse("M119,96 Q121,90 119,88 Q114,87 113,82 Q119,82 119,88 Q121,82 127,83 Q125,89 120,89"));
                dc.DrawEllipse(B("#21A78759"),null,new Point(14,103),1.7,1.7);
                dc.DrawEllipse(null,pen,new Point(89,12),2,2);
                dc.DrawEllipse(B("#21A78759"),null,new Point(151,60),1.5,1.5);
            }
            var brush=new DrawingBrush(drawing){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
                Viewport=new Rect(0,0,171,143),AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top};
            brush.Freeze();return brush;
        }
        static Thickness Pad(double x,double y=0) { return new Thickness(x,y,x,y); }
        static T MarginOf<T>(T el,double l,double t=0,double r=0,double b=0) where T:FrameworkElement{
            el.Margin=new Thickness(l,t,r,b);return el;
        }
        // Dynamic resources remeasure existing labels without replacing either
        // pane. They are independent of the window's presentation transform.
        enum TypeSize { Caption, Body, Name, Heading, Display, ParagraphLine }
        const string MatchPadding="MatchPadding", RecipePadding="RecipePadding";
        static void SetTypeScale(ResourceDictionary target,bool large){
            target[TypeSize.Caption]=large?16.0:14.0;
            target[TypeSize.Body]=large?18.0:16.0;
            target[TypeSize.Name]=large?20.0:18.0;
            target[TypeSize.Heading]=large?22.0:20.0;
            target[TypeSize.Display]=large?28.0:26.0;
            target[TypeSize.ParagraphLine]=large?28.0:25.0;
            target[MatchPadding]=large?new Thickness(9,9,9,10):new Thickness(9,10,9,12);
            target[RecipePadding]=large?new Thickness(10,8,10,9):new Thickness(10,9,10,10);
        }
        static TextBlock Txt(string value,TypeSize size=TypeSize.Body,string color=Ink,bool bold=false){
            var text=new TextBlock{Text=value,Foreground=B(color),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            text.SetResourceReference(TextBlock.FontSizeProperty,size);
            return text;
        }
        static TextBlock Label(string caption,TypeSize size=TypeSize.Body,string color=Ink,bool bold=true){
            var t=Txt(caption,size,color,bold);t.TextAlignment=TextAlignment.Center;return t;
        }
        static TextBlock Wrap(string value,TypeSize size=TypeSize.Body,string color=Muted){
            var t=Txt(value,size,color);t.TextWrapping=TextWrapping.Wrap;
            t.SetResourceReference(TextBlock.LineHeightProperty,TypeSize.ParagraphLine);return t;
        }
        static Border Box(UIElement child,string bg=Clear,double radius=12,double x=0,double y=0){
            return new SoftPanel{Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=Pad(x,y),Child=child};
        }
        static Button Surface(Button button,double radius,double depth=0) {
            var skin=(SoftButton)button;
            skin.Radius=radius;skin.Depth=depth;return button;
        }
        static Border Badge(string text,string color=Mint,string bg=Pale){
            var el=Box(Label(text,TypeSize.Caption,color),bg,40,10,3);el.VerticalAlignment=VerticalAlignment.Center;return el;
        }
        static StackPanel Row(params UIElement[] elements){
            var s=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var e in elements) if(e!=null)s.Children.Add(e); return s;
        }
        static StackPanel Col(params UIElement[] elements){
            var s=new StackPanel();foreach(var e in elements)if(e!=null)s.Children.Add(e);return s;
        }
        static StackPanel RowCaption(TextBlock title,TextBlock detail,double gap=3){
            var lines=Col(title,MarginOf(detail,0,gap));
            lines.VerticalAlignment=VerticalAlignment.Center;
            return lines;
        }
        static Grid Layer(params UIElement[] elements){
            var s=new Grid();foreach(var e in elements)if(e!=null)s.Children.Add(e);return s;
        }
        static DockPanel Line(UIElement left,UIElement middle,UIElement right){
            var p=new DockPanel{LastChildFill=true};
            if(left!=null){DockPanel.SetDock(left,Dock.Left);p.Children.Add(left);}
            if(right!=null){DockPanel.SetDock(right,Dock.Right);p.Children.Add(right);}
            if(middle!=null)p.Children.Add(middle);else p.Children.Add(new Grid());
            return p;
        }
        static DockPanel Stack(UIElement top,UIElement center,UIElement bottom=null){
            var p=new DockPanel{LastChildFill=true};
            if(top!=null){DockPanel.SetDock(top,Dock.Top);p.Children.Add(top);}
            if(bottom!=null){DockPanel.SetDock(bottom,Dock.Bottom);p.Children.Add(bottom);}
            if(center!=null)p.Children.Add(center);return p;
        }
        static FrameworkElement Glyph(string code,string color=Muted,double size=18,bool fill=false){
            var p=new Shape.Path{Data=Geometry.Parse(code),Stroke=B(color),StrokeThickness=code==Grip?3.3:1.9,Fill=fill?B(color):null,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            var g=Layer(p);g.Width=g.Height=20;
            return new Viewbox{Child=g,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        }
        static readonly ResourceManager Art=new ResourceManager("Art",Assembly.GetExecutingAssembly());
        static readonly Dictionary<string,BitmapImage> Cache=new Dictionary<string,BitmapImage>();
        public static BitmapImage Bitmap(string key){
            BitmapImage result;
            if(!Cache.TryGetValue(key,out result)){
                var bytes=(byte[])Art.GetObject(key);
                if(bytes==null) throw new InvalidDataException(key);
                result=new BitmapImage();
                using(var ms=new MemoryStream(bytes)){
                    result.BeginInit();result.CacheOption=BitmapCacheOption.OnLoad;result.StreamSource=ms;result.EndInit();
                }
                result.Freeze();
                if(Cache.Count>130) Cache.Clear();
                Cache[key]=result;
            }
            return result;
        }
        static FrameworkElement Pic(string key,double side,string fallback=""){
            if(String.IsNullOrEmpty(key)){
                var placeholder=Box(Label(fallback.Length>0?fallback.Substring(0,1):"?",TypeSize.Caption,Muted),Light,side/2);
                placeholder.Width=placeholder.Height=side;return placeholder;
            }
            var image=new Image{Width=side,Height=side,Source=Bitmap(key),Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);return image;
        }
        FrameworkElement ItemArt(string name,double size){
            Ingredient i;return Pic(book.Items.TryGetValue(name,out i)?i.icon:null,size,name);
        }
        static void Tween(Animatable obj,DependencyProperty prop,double value,int ms){
            double from=(double)obj.GetValue(prop);obj.BeginAnimation(prop,null);
            obj.SetValue(prop,value);
            if(!SystemParameters.ClientAreaAnimation || Math.Abs(from-value)<.001)return;
            var motion=new DoubleAnimation(from,value,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            obj.BeginAnimation(prop,motion);
        }
        static Button Btn(UIElement content,Action action,string tip="",string bg=Clear,double width=0,double height=30,
                          bool pressContentOnly=false){
            var el=new SoftButton{Content=content,Background=B(bg),Height=height,VerticalAlignment=VerticalAlignment.Center,
                RenderTransformOrigin=new Point(.5,.5)};
            el.SetResourceReference(FrameworkElement.StyleProperty,typeof(Button));
            if(width>0)el.Width=width;
            if(tip.Length>0){
                el.ToolTip=tip;ToolTipService.SetInitialShowDelay(el,410);ToolTipService.SetShowDuration(el,18000);
                AutomationProperties.SetName(el,tip.Split('\n')[0]);
            }
            // Use the button's hover tint and a short press instead of scaling
            // every glyph under the mouse by a fractional amount.
            var motion=new TranslateTransform();
            (pressContentOnly?content:el).RenderTransform=motion;
            el.PreviewMouseLeftButtonDown+=(s,e)=>Tween(motion,TranslateTransform.YProperty,1,65);
            el.PreviewMouseLeftButtonUp+=(s,e)=>Tween(motion,TranslateTransform.YProperty,0,110);
            el.LostMouseCapture+=(s,e)=>Tween(motion,TranslateTransform.YProperty,0,110);
            el.Click+=(s,e)=>{e.Handled=true;action();};
            return el;
        }
        static Button IconBtn(string icon,Action click,string tip,string color=Muted,string bg=Clear,double side=28,bool fill=false){
            return Btn(Glyph(icon,color,Math.Min(21,side*.56),fill),click,tip,bg,side,side);
        }
        static Button FullBtn(UIElement content,Action action,string tip,string bg=Clear,double height=48){
            var btn=Btn(content,action,tip,bg,0,height);btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Padding=Pad(11);return Surface(btn,19,1.8);
        }
        static ScrollViewer Scroll(UIElement child){
            var sc=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                Content=child,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly};
            sc.SetResourceReference(FrameworkElement.StyleProperty,typeof(ScrollViewer));
            return sc;
        }
        static void AnimateScroll(ScrollViewer sc) {
            double dest=0;
            var watch=new System.Diagnostics.Stopwatch();
            EventHandler frame=null;
            frame=(s,e)=>{
                double delta=dest-sc.VerticalOffset;
                if(Math.Abs(delta)<.9||!sc.IsVisible||watch.ElapsedMilliseconds>330){
                    sc.ScrollToVerticalOffset(dest);CompositionTarget.Rendering-=frame;watch.Reset();
                } else sc.ScrollToVerticalOffset(sc.VerticalOffset+delta*.28);
            };
            sc.PreviewMouseWheel+=(s,e)=>{
                if(e.Handled)return;
                e.Handled=true;
                if(!watch.IsRunning){dest=sc.VerticalOffset;CompositionTarget.Rendering+=frame;}
                dest=Math.Max(0,Math.Min(sc.ScrollableHeight,dest-e.Delta*.98));watch.Restart();
            };
        }
        // Reserve the full scroll extent immediately. Keep only the visible rows and a
        // small buffer of tiles alive. In particular, the scrollbar must never change
        // length while the user is dragging through the ingredient collection.
        static ScrollViewer Tiles<T>(IList<T> items,Func<T,FrameworkElement> build,double offset){
            const int columns=3;
            const double tileW=TileWidth,tileH=TileHeight;
            var canvas=new Canvas{VerticalAlignment=VerticalAlignment.Top,Height=((items.Count+columns-1)/columns)*tileH};
            var sc=Scroll(canvas);
            var visible=new Dictionary<int,FrameworkElement>();
            Action<double> update=position=>{
                int start=Math.Max(0,((int)(position/tileH)-1)*columns);
                int stop=Math.Min(items.Count,((int)((position+Math.Max(sc.ViewportHeight,360))/tileH)+3)*columns);
                foreach(int id in visible.Keys.Where(i=>i<start || i>=stop).ToArray()){
                    canvas.Children.Remove(visible[id]);visible.Remove(id);
                }
                for(int i=start;i<stop;i++){
                    if(visible.ContainsKey(i))continue;
                    var el=build(items[i]);visible.Add(i,el);
                    Canvas.SetLeft(el,(i%columns)*tileW);Canvas.SetTop(el,(i/columns)*tileH);
                    canvas.Children.Add(el);
                }
            };
            offset=Math.Min(offset,Math.Max(0,canvas.Height-1));update(offset);
            sc.ScrollChanged+=(s,e)=>update(sc.VerticalOffset);
            sc.ScrollToVerticalOffset(offset);
            if(SystemParameters.ClientAreaAnimation)AnimateScroll(sc);
            return sc;
        }
        // Variable-height lists grow in small batches.
        static ScrollViewer Many<T>(IEnumerable<T> values,Func<T,FrameworkElement> create,bool grid,int initial=18,double offset=0){
            var items=values.ToList();
            if(grid)return Tiles(items,create,offset);
            Panel list=new StackPanel();
            var scroll=Scroll(list);int i=0;
            Action append=()=>{
                int end=Math.Min(items.Count,i+initial);
                while(i<end) list.Children.Add(create(items[i++]));
            };
            append();
            if(offset>0){while(i<items.Count && i<offset/48+initial)append();scroll.ScrollToVerticalOffset(offset);}
            scroll.ScrollChanged+=(s,e)=>{if(i<items.Count && scroll.ScrollableHeight-scroll.VerticalOffset<160) append();};
            if(SystemParameters.ClientAreaAnimation)AnimateScroll(scroll);
            return scroll;
        }
    }
}
