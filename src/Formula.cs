using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PetitKitchen {
    partial class Kitchen {
        // Item quality and the color of a fruit are distinct game attributes.
        static readonly string[] GradeInk={"#71614D","#256098","#8040A4","#925507"};
        static readonly string[] GradeFill={"#F7F1E4","#DFEFFF","#F2E2FF","#FFEAB3"};
        static readonly string[] GradeLine={"#E0D3BA","#86B9ED","#C397EA","#EDB345"};
        static readonly string[] GradeSeal={"#79644C","#2E72AD","#8842AE","#A45B08"};
        static readonly string[] Marks={"普","蓝","紫","金"};
        static readonly Brush[] Finishes=GradeFill.Select((x,i)=>{
            var brush=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(x),
                (Color)ColorConverter.ConvertFromString(i==0?"#FFFEFA":i==1?"#F6FBFF":i==2?"#FFFAFF":"#FFFAE8"),90);
            brush.Freeze();return (Brush)brush;
        }).ToArray();
        static FrameworkElement Corner(FrameworkElement el,bool right=false,bool bottom=false,double x=3,double y=3){
            el.HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left;
            el.VerticalAlignment=bottom?VerticalAlignment.Bottom:VerticalAlignment.Top;
            el.Margin=new Thickness(right?0:x,bottom?0:y,right?x:0,bottom?y:0);
            return el;
        }
        static Border Seal(string text,string bg){
            var el=Box(Label(text,TypeSize.Caption,White),bg,24,6,1.5);
            el.MinWidth=21;
            return el;
        }
        static FrameworkElement DishSeal(Dish d){
            var badge=Seal(d.quality==0?"白":Marks[d.quality],GradeInk[d.quality]);
            badge.ToolTip="成品品质 · "+d.Grade;
            badge.VerticalAlignment=VerticalAlignment.Center;return badge;
        }
        static FrameworkElement Level(Dish d){
            var el=Box(Label(d.LevelTag,TypeSize.Caption,Muted),Milk,50,7,2);
            el.VerticalAlignment=VerticalAlignment.Center;return el;
        }
        static FrameworkElement Cooker(string name,double size){
            string file=name=="煮锅"?"2000021":name=="烤箱"?"2000022":name=="榨汁机"?"2000023":"";
            return file==""?Label("通用",TypeSize.Body,Muted):Pic("starcove-"+file+".webp",size);
        }
        static int RequiredGrade(string key) {
            return key.StartsWith("金色特等品质")?3:key.StartsWith("紫色稀有品质")?2:-1;
        }
        static string SlotName(string key){
            return key.Replace("金色特等品质","").Replace("紫色稀有品质","").Replace(" / ","或");
        }
        FrameworkElement Sample(string name,double size,int grade,bool explicitRank){
            var image=ItemArt(name,size-9);
            // The frame is pixel-aligned. Rounding the scaled bitmap again can shift it inside an odd-sized frame.
            if(image is Image)image.UseLayoutRounding=false;
            var rim=Box(image,Clear,Math.Round(size*.31));
            rim.BorderThickness=new Thickness(grade>=2?1.6:1);
            rim.Background=grade>=0?Finishes[grade]:B("#FBF7EC");
            rim.BorderBrush=B(grade>=0?GradeLine[grade]:"#EAE0CA");
            var tile=Layer(rim);
            tile.Width=tile.Height=size;
            if(grade>=0 && explicitRank){
                var mark=Seal(Marks[grade],GradeSeal[grade]);
                tile.Children.Add(Corner(mark,false,false,-2,-2));
            }
            return tile;
        }
        FrameworkElement ActualItem(string name,double size){
            Ingredient item;
            if(!book.Items.TryGetValue(name,out item))return ItemArt(name,size);
            return Sample(name,size,item.Quality,true);
        }
        void PickPart(Part part){
            if(part.Unknown)return;
            swapKey=part.Key;swapSearch="";side="swap";Draw(retainMain:true);
        }

        // Keep the cooker, ingredients, result and operators on one axis, even with large text.
        const double FormulaImageHeight=56,FormulaCaptionHeight=24,FormulaGap=2;
        const double FormulaRowHeight=FormulaImageHeight+FormulaGap+FormulaCaptionHeight;
        static StackPanel FormulaColumn(FrameworkElement image,FrameworkElement caption,double width){
            var art=Layer(image);art.Height=FormulaImageHeight;
            var text=Layer(caption);text.Height=FormulaCaptionHeight;
            var column=Col(art,MarginOf(text,0,FormulaGap));
            column.Width=width;column.VerticalAlignment=VerticalAlignment.Center;
            return column;
        }

        // One cell per recipe condition. Plain cells accept any quality.
        // Purple and gold are hard requirements, even with an empty inventory.
        FrameworkElement Cell(Part part,bool interactive,int width){
            string name=Suggested(part,interactive);
            int grade=RequiredGrade(part.Key);
            string caption=SlotName(part.Key);
            bool exact=book.Options[part.Key].Length==1;
            bool actual=part.Used.Count==1 && part.Gap==0 || interactive && swaps.ContainsKey(part.Key);
            int color=grade;
            if(grade<0 && (exact || actual) && name!="")color=book.Items[name].Quality;
            var icon=Sample(name!=""?name:caption,width<=66?47:51,color,grade>=0);
            var plate=Layer(icon);
            plate.Width=56;plate.Height=53;
            if(part.Have>0) {
                var have=part.Gap==0?Box(Glyph(Check,White,16),Mint,12,2,2):Seal(part.Have+"/"+part.Need,Mint);
                plate.Children.Add(Corner(have,true,false,-1,-1));
            }
            if(part.Need>1)plate.Children.Add(Corner(Seal("×"+part.Need,"#795E40"),true,true,0,-1));
            string text=(grade>=2 && caption.Length<=2?(grade==3?"特等":"稀有"):"")+caption;
            var label=Label(text,text.Length*18>width?TypeSize.Caption:TypeSize.Body,
                grade>=2?GradeInk[grade]:RankColor(part.Key),grade>=2);
            var cell=FormulaColumn(plate,label,width);
            var tip=PartTip(part,interactive);
            if(interactive && !part.Unknown)
                return Surface(Btn(cell,()=>PickPart(part),tip,Clear,width,88),18);
            cell.ToolTip=tip;
            return cell;
        }
        FrameworkElement Formula(Plan plan,bool interactive){
            var d=plan.Dish;
            int count=plan.Parts.Length;
            int width=count==1?112:count==2?96:count==3?80:66;
            var cooker=FormulaColumn(Cooker(d.tool,53),Label(d.tool,TypeSize.Body,Ink,false),width);
            var cells=Row(cooker);
            foreach(var part in plan.Parts)cells.Children.Add(Cell(part,interactive,width));
            if(!interactive && tab==Cards && !inArchive && plan.Verified)
                cells.Children.Add(PrepChoice(d,width));
            else{
                var finish=FormulaColumn(Pic(d.icon,56),Label(interactive?portions+" 份":d.seconds+" 秒",TypeSize.Body,Mint),width);
                cells.Children.Add(finish);
            }
            // Center symbols in the gaps between icons. Captions keep the full
            // column width, including the four-ingredient layout at large text.
            var signs=Row();signs.IsHitTestVisible=false;
            for(int i=0;i<=count;i++){
                var symbol=i==count?Glyph(Arrow,Mint,count==4?16:20):Glyph(Plus,"#A38455",count==4?14:17);
                var space=Layer(symbol);space.Width=width;signs.Children.Add(space);
            }
            signs.HorizontalAlignment=HorizontalAlignment.Center;
            var tray=Layer(cells,MarginOf(signs,0,0,0,FormulaGap+FormulaCaptionHeight));
            tray.HorizontalAlignment=HorizontalAlignment.Center;tray.Height=!interactive && tab!=Produce?FormulaRowHeight:90;
            return tray;
        }
        FrameworkElement FormulaRow(Plan plan) {
            Dish d=plan.Dish;
            bool inventory=saved.bag.Count>0;
            bool active=side=="dish" && dish==d;
            var tag=d.slots.Length==0?null:!plan.Verified?Badge("待核实",Muted,Light):
                !inventory?Badge("力气 +"+d.energy,Muted,Light):plan.Ready?Badge(tab==Cards?"单做够用":"已齐"):Badge("差 "+plan.Gap,Coral,"#FFE9DE");
            var title=Line(Row(MarginOf(DishSeal(d),0,0,5),MarginOf(Level(d),0,0,7)),Txt(d.name,TypeSize.Name,Ink,true),tag);
            var body=Col(MarginOf(title,6,2,6,5));
            if(d.slots.Length==0)
                body.Children.Add(Line(MarginOf(Pic(d.icon,58),8,0,12),Wrap(d.Hint,TypeSize.Caption),null));
            else body.Children.Add(Formula(plan,false));
            var btn=FullBtn(body,()=>Pick(d),d.name+" · "+d.Grade+" · "+d.tool+"\n"+d.Hint,active?"#EFF9F0":White,Double.NaN);
            Surface(btn,CardRadius,3);
            btn.SetResourceReference(Button.PaddingProperty,tab==Produce?MatchPadding:RecipePadding);
            btn.BorderThickness=new Thickness(active?2.4:0);
            btn.BorderBrush=B(active?"#71B999":plan.Ready?"#ABCFAE":"#EADDC6");
            return MarginOf(btn,4,2,6,tab==Produce?9:7);
        }
    }
}
