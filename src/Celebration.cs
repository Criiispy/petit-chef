using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PetitKitchen {
    partial class Kitchen {
        // One visual per celebration. It stays on the stationary canvas, outside
        // the sliding paper's clip. No particle controls or idle rendering loop.
        sealed class ConfettiBurst:FrameworkElement {
            public const double Seconds=.86;
            public static readonly DependencyProperty TimeProperty=DependencyProperty.Register(
                "Time",typeof(double),typeof(ConfettiBurst),
                new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
            static readonly Brush[] face={B("#FF756C"),B("#39C9A0"),B("#FFCA38"),B("#66BDF3"),B("#BD90F8"),B("#FF89B3")};
            static readonly Brush[] fold={B("#D8475A"),B("#138C79"),B("#F28C24"),B("#4188CF"),B("#8956CC"),B("#DF5086")};
            static readonly Geometry glint=Geometry.Parse(
                "M0,-10 Q1,-1 8,0 Q1,1 0,10 Q-1,1 -8,0 Q-1,-1 0,-10Z");
            static readonly Geometry curl=Geometry.Parse(
                "M-23,2 C-19,-1 -19,-7 -13,-7 L-8,-7 C-14,-7 -14,1 -18,5 Z "+
                "M-4,7 C2,7 1,-7 7,-7 L12,-7 C6,-7 7,7 1,7 Z "+
                "M16,7 C19,7 20,3 21,-1 L26,1 C24,5 24,7 21,7 Z");
            static readonly Geometry reverse=Geometry.Parse(
                "M-13,-7 C-8,-7 -10,7 -4,7 L1,7 C-5,7 -3,-7 -8,-7 Z "+
                "M7,-7 C12,-7 10,7 16,7 L21,7 C15,7 17,-7 12,-7 Z");
            static readonly Random random=new Random();
            readonly int tint=random.Next(face.Length);
            readonly double phase=random.NextDouble()*.4;
            readonly double up,left,right;
            readonly MatrixTransform placement;

            public static void Play(Canvas stage,Point at,double zoom,double opacity){
                var burst=new ConfettiBurst(stage,at,zoom){Opacity=opacity};
                var time=new DoubleAnimation(0,Seconds,TimeSpan.FromSeconds(Seconds));
                time.Completed+=(s,e)=>stage.Children.Remove(burst);
                stage.Children.Add(burst);
                burst.BeginAnimation(TimeProperty,time);
            }
            ConfettiBurst(Canvas stage,Point at,double zoom){
                IsHitTestVisible=false;
                Width=stage.ActualWidth;Height=stage.ActualHeight;
                placement=new MatrixTransform(zoom,0,0,zoom,at.X,at.Y);
                placement.Freeze();
                // The button can be right at the top or side of the desktop.
                up=Clamp((at.Y/zoom-16)/94,0,1);
                left=Clamp((at.X/zoom-18)/125,0,1);
                right=Clamp(((Width-at.X)/zoom-18)/125,0,1);
            }
            static MatrixTransform Pose(double x,double y,double angle,double sx,double sy){
                double c=Math.Cos(angle),s=Math.Sin(angle);
                return new MatrixTransform(c*sx,s*sx,-s*sy,c*sy,x,y);
            }
            protected override void OnRender(DrawingContext dc){
                double t=(double)GetValue(TimeProperty);
                dc.PushTransform(placement);
                if(t<.18){
                    double f=t/.18;
                    dc.PushOpacity(1-f);
                    double radius=5+33*(1-(1-f)*(1-f));
                    dc.DrawEllipse(null,new Pen(face[2],3.5*(1-f)),new Point(),radius,radius);
                    dc.Pop();
                }
                if(t<.33){
                    double spark=1.55*Math.Min(1,(.33-t)/.23);
                    dc.PushTransform(Pose(0,-24*t,t-.14,spark,spark));
                    dc.DrawGeometry(face[2],null,glint);
                    dc.PushTransform(new ScaleTransform(.67,.67));
                    dc.DrawGeometry(B("#FFFBE1"),null,glint);
                    dc.Pop();dc.Pop();
                }
                // Fast launch, then air drag and independent tumbling on the way down.
                double travel=1-Math.Exp(-7*(t+.014));
                dc.PushOpacity(Clamp((Seconds-t)/.23,0,1));
                for(int i=0;i<26;i++){
                    bool ribbon=i<4,star=i>=22;
                    double life=star?.30+.06*(i-22):Seconds-.032*(i*7%6);
                    if(t>=life)continue;
                    double size=Clamp((life-t)/.22,0,1)*Math.Min(1,travel*3);
                    double angle=ribbon?i*Math.PI/2+.62+phase:i*2.4+phase;
                    double reach=travel*(ribbon?94:star?53:i%4==0?32+i%13:66+i*17%49);
                    double x=Math.Cos(angle)*reach;
                    double y=Math.Sin(angle)*reach;
                    x+=Math.Sin(phase+i+t*10)*13*t;
                    x*=x<0?left:right;
                    y*=y<0?up:.56;
                    y+=t*t*(star?65:135+i*11%92);
                    int color=(i+tint)%face.Length;
                    if(star){
                        dc.PushTransform(Pose(x,y,t*1.4,size,size));
                        dc.DrawGeometry(face[2],null,glint);
                        dc.PushTransform(new ScaleTransform(.57,.57));
                        dc.DrawGeometry(Brushes.White,null,glint);
                        dc.Pop();dc.Pop();
                    }else if(ribbon){
                        double sway=Math.Sin(7*t+i);
                        double length=size*(.92+.16*sway)*Math.Min(1,.45+4*t);
                        dc.PushTransform(Pose(x,y,angle+.77*sway,length,size*(.80+.25*sway)));
                        dc.DrawGeometry(fold[color],null,reverse);
                        dc.DrawGeometry(face[color],null,curl);
                        dc.Pop();
                    }else{
                        double turn=Math.Cos(i+t*(10+i%5));
                        double spin=angle+t*(i%2==0?1:-1)*(4+i%6);
                        dc.PushTransform(Pose(x,y,spin,size*(.7+.17*(i%4)),size*(.25+.75*Math.Abs(turn))));
                        dc.DrawRoundedRectangle(turn<0?fold[color]:face[color],null,new Rect(-6,-3,12,6),1.4,1.4);
                        dc.Pop();
                    }
                }
                dc.Pop();dc.Pop();
            }
        }
    }
}
