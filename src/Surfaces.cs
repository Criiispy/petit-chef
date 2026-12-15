using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PetitKitchen {
    // The outer radius is measured to the center of the arc. Each inset
    // subtracts its own distance so neighboring contours stay concentric.
    static class Contour {
        public static double Inset(double outer,double padding){return Math.Max(0,outer-padding);}
        public static Geometry Shape(double width,double height,double radius,double inset=0,double y=0){
            double w=width-2*inset,h=height-2*inset;
            if(w<=0 || h<=0)return Geometry.Empty;
            double r=Math.Min(Inset(radius,inset),Math.Min(w,h)*.5);
            double x=inset;y+=inset;
            if(r<=1 || Math.Min(w,h)<=r*2.02) {
                var rect=new RectangleGeometry(new Rect(x,y,w,h),r,r);
                rect.Freeze();return rect;
            }
            // Join a straight edge to a circular arc with a cubic whose
            // first two control points are on the edge (zero initial curvature).
            double a=Math.Min(1.34*r,Math.Min(w,h)*.5);
            double s=a/r-1;
            double angle=s*Math.PI/4;
            double join=r*Math.Tan(angle*.5);
            double c=join*Math.Cos(angle),d=join*Math.Sin(angle);
            double b=(a-r+join)/3;
            double straight=a-2*b;
            double bend=straight-b, ax=bend-c;
            var geo=new StreamGeometry();
            using(var g=geo.Open()){
                g.BeginFigure(new Point(x+a,y),true,true);
                for(int i=0;i<4;i++) {
                    double cx=x+((i==0 || i==1)?w:0),cy=y+((i==1 || i==2)?h:0);
                    int u=i==0?1:i==2?-1:0, v=i==1?1:i==3?-1:0;
                    Func<double,double,Point> p=(along,across)=>new Point(cx-u*along-v*across,cy-v*along+u*across);
                    g.LineTo(p(a,0),true,false);
                    g.BezierTo(p(straight,0),p(bend,0),p(ax,d),true,true);
                    g.ArcTo(p(d,ax),new Size(r,r),0,false,SweepDirection.Clockwise,true,true);
                    g.BezierTo(p(0,bend),p(0,straight),p(0,a),true,true);
                }
            }
            geo.Freeze();return geo;
        }

        static readonly Brush Rim=Tint(42,118,83,41),Hover=Tint(18,117,95,52),Press=Tint(32,80,60,30);
        static readonly Brush Focus=Tint(255,47,149,124);
        static Brush Tint(byte alpha,byte red,byte green,byte blue){
            var result=new SolidColorBrush(Color.FromArgb(alpha,red,green,blue));result.Freeze();return result;
        }
        public static void Draw(DrawingContext dc,Size size,double radius,Brush fill,Brush edge,double border,
                                double depth=0,bool over=false,bool down=false,bool focus=false) {
            double w=size.Width,h=size.Height-depth;
            double y=down?depth:0;
            if(depth>0 && !down)dc.DrawGeometry(Rim,null,Shape(w,h,radius,0,depth));
            if(focus){border=2;edge=Focus;}
            var outer=Shape(w,h,radius,0,y);
            if(fill!=null)dc.DrawGeometry(fill,null,outer);
            if(over || down)dc.DrawGeometry(down?Press:Hover,null,outer);
            if(border>0 && edge!=null) {
                var pen=new Pen(edge,border);
                if(pen.CanFreeze)pen.Freeze();
                dc.DrawGeometry(null,pen,Shape(w,h,radius,border*.5,y));
            }
        }
    }
    sealed class SoftPanel:Border {
        protected override void OnRender(DrawingContext dc){
            if(BorderThickness.Left!=BorderThickness.Right || BorderThickness.Top!=BorderThickness.Left ||
                BorderThickness.Top!=BorderThickness.Bottom){base.OnRender(dc);return;}
            Contour.Draw(dc,RenderSize,CornerRadius.TopLeft,Background,BorderBrush,BorderThickness.Left);
        }
    }
    sealed class SoftButton:Button {
        public double Radius=1000,Depth,FaceInset;
        protected override void OnRender(DrawingContext dc) {
            // Inset the painted face only. The transparent button template keeps its full hit area.
            var size=RenderSize;
            if(FaceInset>0){
                dc.PushTransform(new TranslateTransform(FaceInset,0));
                size.Width=Math.Max(0,size.Width-2*FaceInset);
            }
            Contour.Draw(dc,size,Radius,Background,BorderBrush,BorderThickness.Left,Depth,
                IsMouseOver && IsEnabled,IsPressed,IsKeyboardFocused);
            if(FaceInset>0)dc.Pop();
        }
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
            base.OnPropertyChanged(e);
            if(e.Property==BackgroundProperty || e.Property==BorderBrushProperty || e.Property==BorderThicknessProperty ||
               e.Property==IsMouseOverProperty || e.Property==IsPressedProperty || e.Property==IsKeyboardFocusedProperty)
                InvalidateVisual();
        }
    }
}
