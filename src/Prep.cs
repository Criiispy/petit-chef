using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace PetitKitchen {
    partial class Kitchen {
        bool prepDishes,fromPrep;
        List<string> undoPrep;
        Action refreshPrepHeader;

        FrameworkElement PrepChoice(Dish d,int width){
            var cell=new Border{Width=width};
            SetPrepChoice(cell,d);
            return cell;
        }
        void SetPrepChoice(Border cell,Dish d){
            bool chosen=saved.prep.Contains(d.id);
            string ink=chosen?White:Mint;
            var label=Row(Glyph(chosen?Check:Plus,ink,15),MarginOf(Txt(chosen?"已选":"备料",TypeSize.Caption,ink,true),2));
            label.HorizontalAlignment=HorizontalAlignment.Center;
            var chip=Box(label,chosen?Mint:Pale,12);
            chip.Width=62;chip.Height=24;chip.HorizontalAlignment=HorizontalAlignment.Center;
            var content=FormulaColumn(Pic(d.icon,53),chip,Math.Min(cell.Width,76));
            var button=Btn(Layer(content),()=>TogglePrep(d,cell),(chosen?"从备料单移出":"加入备料单")+" · "+d.name,Clear,content.Width,FormulaRowHeight);
            button.HorizontalAlignment=HorizontalAlignment.Center;
            cell.Child=Surface(button,18);
        }
        Button PrepButton(){
            string label="备料单 "+saved.prep.Count;
            bool opened=side=="prep";
            var count=Box(Label(saved.prep.Count.ToString(),TypeSize.Caption,opened?Mint:Cocoa),White,13,5,1);
            count.MinWidth=24;count.Height=24;
            var face=Row(Txt("备料单",TypeSize.Body,opened?White:Cocoa,true),MarginOf(count,6));
            return Btn(face,()=>{
                if(side=="prep"){BackToList();return;}
                prepDishes=false;side="prep";Draw();
            },label+" 道",opened?Mint:Honey,108,42);
        }
        void TogglePrep(Dish d,Border cell=null){
            if(saved.learned.Contains(d.id) || !book.CanPrepare(d))return;
            if(!saved.prep.Remove(d.id))saved.prep.Add(d.id);
            undoPrep=null;Persist();
            if(side=="prep" && saved.prep.Count==0){BackToList();return;}
            // A selection never needs to rebuild a long, scrolled list.
            if(cell!=null && refreshPrepHeader!=null){
                SetPrepChoice(cell,d);refreshPrepHeader();
                if(side=="prep")Draw(false,true);
            }else Draw(false);
        }
        void ClearPrep(){
            undoPrep=saved.prep;
            saved.prep=new List<string>();Persist();Draw(false);
        }
        void RestorePrep(){
            saved.prep=undoPrep.Where(id=>!saved.learned.Contains(id)).ToList();
            undoPrep=null;Persist();Draw(false);
        }
        FrameworkElement PrepTabs(){
            var row=Row();
            foreach(bool dishes in new[]{false,true}){
                bool selected=prepDishes==dishes;
                string label=dishes?"待做菜品 "+saved.prep.Count:"用料合计";
                var text=Txt(label,TypeSize.Body,selected?Mint:Muted,true);
                var button=Btn(text,()=>{
                    if(selected)return;
                    prepDishes=dishes;Draw(retainMain:true);
                },label,selected?White:Clear,202,37);
                row.Children.Add(button);
            }
            var rail=Box(row,Light,23,4,4);
            rail.HorizontalAlignment=HorizontalAlignment.Center;
            return rail;
        }
        FrameworkElement PrepDishRow(Dish d){
            string info=d.tool+"  ·  "+d.LevelTag+"  ·  "+d.seconds+" 秒";
            var name=RowCaption(Txt(d.name,TypeSize.Name,Ink,true),Txt(info,TypeSize.Caption,Muted));
            var open=FullBtn(Line(MarginOf(Pic(d.icon,54),0,0,11),name,Glyph(Chevron,Muted,16)),
                ()=>Pick(d),"查看待做配方 · "+d.name,White,71);
            var remove=IconBtn(X,()=>TogglePrep(d),"移出待做菜品 · "+d.name,Muted,Light,37);
            return MarginOf(Line(null,open,MarginOf(remove,8)),0,0,6,9);
        }
        FrameworkElement PrepPartRow(Part part,List<Dish> dishes){
            string example=Suggested(part,false);
            int grade=RequiredGrade(part.Key);
            var picture=Sample(example,52,grade,grade>=0);
            string need=Book.Short(part.Key)+" ×"+part.Need;
            string uses=String.Join("、",dishes.Where(d=>d.slots.Contains(part.Key)).Select(d=>d.name));
            string note=part.Have>0?"已选 "+Breakdown(part):uses;
            var text=RowCaption(Txt(need,TypeSize.Name,grade>=0?GradeInk[grade]:Ink,true),Txt(note,TypeSize.Caption,Muted),4);
            var amount=saved.bag.Count==0?null:part.Gap==0?Badge("已齐"):Badge("差 "+part.Gap,Coral,"#FFE9DE");
            var row=Line(MarginOf(picture,0,0,12),text,amount==null?null:MarginOf(amount,6));
            var panel=Box(row,part.Gap==0?"#EBF6E9":White,21,13,10);
            panel.ToolTip=PartTip(part,false)+"\n用于 "+uses;
            return MarginOf(panel,0,0,6,7);
        }
        FrameworkElement PrepSheet(){
            if(saved.prep.Count==0){
                var empty=Empty("备料单已清空","点配方里的「＋备料」加入菜品");
                return Stack(SideTitle("备料单"),empty,MarginOf(Primary("撤销清空",RestorePrep),20,10,20,18));
            }
            var lookup=book.Dishes.ToDictionary(d=>d.id);
            var dishes=saved.prep.Select(id=>lookup[id]).ToList();
            var title=SideTitle("备料单",Btn(Txt("清空",TypeSize.Caption,Coral,true),ClearPrep,"清空备料单",Light,66,34),"收起备料单");
            var parts=book.Prepare(dishes,saved.bag);
            int gap=parts.Sum(p=>p.Gap);
            var info=Txt("每道 1 份  ·  共 "+parts.Sum(p=>p.Need)+" 个食材",TypeSize.Body,Muted,true);
            var status=saved.bag.Count==0?null:gap==0?Badge("材料齐全"):Badge("还差 "+gap+" 个",Coral,"#FFE9DE");
            var header=Col(title,PrepTabs(),MarginOf(Line(null,info,status),29,13,30,12));
            auxiliary=prepDishes?Many(dishes,PrepDishRow,false,8,restoreAux):
                Many(parts.OrderBy(p=>p.Gap==0),p=>PrepPartRow(p,dishes),false,8,restoreAux);
            var next=dishes[0];
            var start=Primary("做下一道  ·  "+next.name,()=>Pick(next),"做下一道 · "+next.name);
            string tip=saved.bag.Count==0?"点「会做了！」后自动移出备料单":"点「会做了！」移出菜品，已选食材数量不变";
            var hint=Txt(tip,TypeSize.Caption,Muted);
            hint.HorizontalAlignment=HorizontalAlignment.Center;
            var bottom=Col(MarginOf(hint,0,10,0,9),MarginOf(start,20,0,20,18));
            return Stack(header,MarginOf(auxiliary,21,0,15),bottom);
        }
    }
}
