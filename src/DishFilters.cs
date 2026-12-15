using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Path=System.Windows.Shapes.Path;

namespace PetitKitchen {
    partial class Kitchen {
        // Keep the same target when going from the cookbook to ingredient matches.
        // The learned collection gets its own search and filters.
        sealed class DishFilter {
            public string section="全部",tool="全部";
            public int quality=-1;
            public bool allLevels;
            public bool Matches(Dish d){
                return (section=="全部" || section==d.Section)
                    && (quality<0 || quality==d.quality) && (tool=="全部" || tool==d.tool);
            }
        }
        DishFilter normal=new DishFilter(),archive;
        bool inArchive;
        double resumeY;
        string resumeQuery="";
        DishFilter scope {get{return inArchive?archive:normal;}}
        bool ShowDish(Dish d,bool checkLevel=true){
            return scope.Matches(d) && saved.learned.Contains(d.id)==inArchive &&
                   (!checkLevel || inArchive || scope.allLevels || d.InLevel(saved.myChef));
        }
        void DishFilterChanged(){
            if(tab==Produce){matching=null;matchY=0;}
            else {Capture();browseY=0;}
            if((side=="dish" || side=="swap") && !ShowDish(dish))
                side=tab==Produce && saved.bag.Count>0?"matches":"";
            Draw(retainMain:tab==Produce);
        }
        void ToggleArchive(){
            Capture();
            if(inArchive){
                query=resumeQuery;browseY=resumeY;
            }else{
                resumeQuery=query;resumeY=browseY;
                archive=new DishFilter();archiveOrder=4;query="";browseY=0;
            }
            inArchive=!inArchive;side="";dish=null;
            Draw();
        }
        void MarkLearned(Dish selected,bool learned,Button button,Point? release){
            if(selected!=dish || side!="dish" || learned==saved.learned.Contains(selected.id))return;
            // Capture the point in the stationary window before the recipe slides away.
            Point origin=release??button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),stage);
            if(learned){
                saved.learned.Insert(0,selected.id);
                saved.prep.Remove(selected.id);
            }
            else saved.learned.Remove(selected.id);
            Persist();Flush();
            BackToList();
            if(learned && SystemParameters.ClientAreaAnimation)
                ConfettiBurst.Play(stage,origin,shown,shell.Opacity);
        }
        FrameworkElement EmptyDishes(IEnumerable<Dish> candidates){
            var relevant=candidates.Where(scope.Matches).ToList();
            string title="没有匹配的菜",hint="试试放宽分类、品质或厨具";
            string action="清除筛选";
            Action click=()=>{
                if(inArchive)archive=new DishFilter();else normal=new DishFilter();
                if(tab==Cards)query="";else readyOnly=false;
                DishFilterChanged();
            };
            if(inArchive && saved.learned.Count==0){
                return Empty("还没有标记菜品","做成功后，在配方里点「会做了！」");
            }else if(!inArchive && relevant.Any(d=>ShowDish(d,false))){
                int minimum=relevant.Where(d=>ShowDish(d,false)).Min(d=>d.level??0);
                title="剩余菜品需要厨艺 "+minimum+" 级";
                hint="你的厨艺为 "+saved.myChef+" 级，可以先查看配方";
                action="暂看全部等级";click=()=>{normal.allLevels=true;DishFilterChanged();};
            }else if(!inArchive && relevant.Count>0){
                title="这些菜你都会做了！";hint="已会做的菜可以随时移回图鉴";
                action="查看已会做";click=()=>{if(tab==Produce)Switch(Cards);ToggleArchive();};
            }
            var button=Btn(Label(action,TypeSize.Body,Mint),click,action,Pale,143,39);
            var box=Col(Empty(title,hint),MarginOf(button,0,15));box.VerticalAlignment=VerticalAlignment.Center;
            return box;
        }
        Button LearnedButton(Dish selected){
            bool learned=saved.learned.Contains(selected.id);
            string title=learned?"移回图鉴":"会做了！";
            string hint=learned?"重新显示在菜谱和食材反查中":"从日常列表移出，随时可以在「已会做」里找回";
            var face=Row(Glyph(learned?Back:Check,learned?Mint:Cocoa,18),MarginOf(Txt(title,TypeSize.Body,learned?Mint:Cocoa,true),4));
            Point? release=null;
            Button button=null;
            button=Btn(face,()=>MarkLearned(selected,!learned,button,release),title+"\n"+hint,learned?Pale:Honey,108,38);
            button.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(button.IsPressed)release=e.GetPosition(stage);
            };
            button.PreviewKeyDown+=(s,e)=>release=null;
            return button;
        }
        Button ProgressButton(){
            if(inArchive)return Btn(Row(Glyph(Back,Mint,17),Txt("返回图鉴",TypeSize.Body,Mint,true)),ToggleArchive,"返回图鉴",Pale,112,37);
            var pool=book.Dishes.Where(normal.Matches).ToList();
            int known=pool.Count(d=>saved.learned.Contains(d.id));
            var face=Row(Glyph(Check,Mint,15),MarginOf(Txt("已会做",TypeSize.Caption,Mint,true),2),MarginOf(Txt(known+"/"+pool.Count,TypeSize.Caption,Mint,true),5));
            return Btn(face,ToggleArchive,"已会做 · 查看或移回\n当前分类、品质与厨具的进度，包含所有厨艺等级。点开查看全部已会做的菜。",Pale,141,37);
        }
        static readonly string[] ChefLevels=Enumerable.Range(0,10).Select(n=>n==0?"不限":n+" 级").ToArray();
        void ChooseChefLevel(int level){
            if(saved.myChef==level && !normal.allLevels)return;
            saved.myChef=level;normal.allLevels=false;Persist();
            if(settingsOpen){chefChanged=true;UpdateChefChoices();}
            else DishFilterChanged();
        }
        Button ChefShortcut(){
            if(normal.allLevels && saved.myChef>0){
                var restore=Row(Glyph(Back,Muted,18),MarginOf(Txt("恢复 "+ChefLevels[saved.myChef],TypeSize.Caption,Muted,true),4));
                return Btn(restore,()=>ChooseChefLevel(saved.myChef),"恢复我的厨艺筛选",Light,112,37);
            }
            bool active=saved.myChef>0;
            string label=active?"厨艺 "+ChefLevels[saved.myChef]:"厨艺不限";
            string ink=active?Mint:Muted;
            var face=Row(Glyph(ChefHat,ink,17),MarginOf(Txt(label,TypeSize.Caption,ink,true),3),ChoiceArrow(ink));
            Button button=null;
            button=Btn(face,()=>OpenChoiceMenu(button,ChefLevels,saved.myChef,ChooseChefLevel),
                "我的厨艺 · "+ChefLevels[saved.myChef]+"\n自动包含低等级菜品",active?Pale:Light,112,37);
            return button;
        }

        // Small two-tone symbols stay legible at all three display scales.
        const string ChefHat="M5 13 C0 12 1 5 6 6 C7 1 13 1 14 6 C19 5 20 12 15 13 L15 17 H5Z M6 13H14";
        static FrameworkElement SectionSymbol(string section,string ink,string cut){
            string shape,detail;
            switch(section){
                case "简单":
                    shape="M1 10H21 Q21 16 15 18 L15 20 H7 V18 Q1 16 1 10Z M6 9 Q2 8 3 3 Q9 3 9 9Z M11 9 L16 1 Q18 -1 20 2 L15 9Z";
                    detail="M6 12.6 Q6.5 14.5 9 15.5";break;
                case "招牌":
                    shape="M1 13L17 7 Q19 13 14 17 Q8 21 1 13Z M15 9 L20 5 Q22 4 22 7 L17 10Z M3 10 C-1 4 7 -1 10 4 Q12 7 8 7 Q9 4 6 5 Q4 6 6 9 Z";
                    detail="M5 12 L14 8.7";break;
                case "宴客":
                    shape="M3 14V8Q3 6 6 6H16Q19 6 19 8V14Z M1 15H21V17H14V19H16V21H6V19H8V17H1Z M11 0L12.2 2.1L14.5 3L12 4L11 6L10 4L7.5 3L10 2Z";
                    detail="M3 10 Q5 8 7 10 T11 10 T15 10 T19 10";break;
                default:
                    shape="M1 16 H21 L19 19 H3Z M2 14 Q2 6 10 4 Q7 1 11 1 Q15 1 12 4 Q20 6 20 14Z";
                    detail="M11 7L12 9L14 10L12 11L11 13L10 11L8 10L10 9Z";break;
            }
            var icon=Layer(new Path{Data=Geometry.Parse(shape),Fill=B(ink)},
                new Path{Data=Geometry.Parse(detail),Stroke=B(cut),StrokeThickness=1.45,
                    StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            icon.Width=icon.Height=22;
            return icon;
        }
        static readonly string[] MainSections={"全部","简单","招牌","宴客","秘制"};
        static readonly string[] ExtraSections={"什锦","奇迹","神秘"};
        void ChooseSection(string section){
            scope.section=scope.section==section?"全部":section;DishFilterChanged();
        }
        void ChooseTool(string tool){
            scope.tool=tool;DishFilterChanged();
        }
        void OptionMenu(Button anchor,string[] labels,string selected,Action<string> choose,bool tools=false){
            var menu=OptionsMenu();menu.PlacementTarget=anchor;menu.Placement=PlacementMode.Bottom;
            menu.MinWidth=126;
            foreach(string text in labels){
                UIElement icon=tools && text!="全部" && text!="通用"?MarginOf(Cooker(text,28),0,0,6):null;
                var item=new MenuItem{Header=Row(icon,Txt(text,TypeSize.Body,Ink,true)),IsChecked=text==selected};
                AutomationProperties.SetName(item,text);
                item.Click+=(s,e)=>choose(text);
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        }
        FrameworkElement SectionTabs(){
            var row=Row();
            foreach(string section in MainSections){
                bool on=section==scope.section;
                var color=on?"#664315":"#735438";
                var sign=section=="全部"?null:MarginOf(SectionSymbol(section,color,on?Honey:"#F1E6CB"),0,0,4);
                var face=Row(sign,Txt(section,TypeSize.Body,color,on));
                var btn=Btn(face,()=>ChooseSection(section),"菜品分类 · "+section,on?Honey:Clear,section=="全部"?52:76,40);
                row.Children.Add(btn);
            }
            bool other=ExtraSections.Contains(scope.section);
            Button extra=null;
            extra=Btn(Row(Txt(other?scope.section:"更多",TypeSize.Body,other?Cocoa:Muted,other),Glyph(Down,Muted,14)),
                ()=>OptionMenu(extra,ExtraSections,scope.section,ChooseSection),"更多分类 · 什锦、奇迹、神秘",other?Honey:Clear,66,40);
            row.Children.Add(extra);
            var rail=Box(row,"#F1E6CB",23,3,3);
            rail.HorizontalAlignment=HorizontalAlignment.Center;rail.VerticalAlignment=VerticalAlignment.Center;
            var slot=Layer(rail);slot.Height=60;
            return slot;
        }
        const double QualityHalfGap=4;
        static StackPanel QualityChoices(bool dishes,int selected,Action<int> choose){
            // One star labels the group. The five names have equal space, even at the larger text size.
            const double inset=3;
            var mark=MarginOf(Glyph(Spark,"#BC883C",12,true),dishes?0:QualityHalfGap,0,3);
            var row=Row(mark,MarginOf(Txt("品质",TypeSize.Body,Ink,true),0,0,QualityHalfGap));
            row.HorizontalAlignment=HorizontalAlignment.Center;
            var names=dishes?Dish.Colors:Ingredient.Colors;
            foreach(int grade in new[]{-1,0,1,2,3}){
                bool on=grade==selected;
                string label=grade<0?"全部":names[grade];
                string ink=grade<0?Mint:GradeInk[grade];
                string fill=grade<0?Pale:dishes && grade==0?White:GradeFill[grade];
                if(on)fill=dishes || grade<0?ink:GradeSeal[grade];
                var btn=(SoftButton)Btn(Label(label,TypeSize.Body,on?White:ink,on),()=>choose(on?-1:grade),
                    (dishes?"成品品质 · ":"品质 · ")+label,fill,(dishes?52:69)+2*inset,36);
                btn.FaceInset=inset;
                btn.Margin=Pad(QualityHalfGap-inset);
                row.Children.Add(btn);
            }
            return row;
        }
        FrameworkElement DishQualityBar(){
            var row=QualityChoices(true,scope.quality,value=>{scope.quality=value;DishFilterChanged();});
            bool active=scope.tool!="全部";
            Button picker=null;
            picker=Btn(Row(Txt(active?scope.tool:"厨具",TypeSize.Body,active?White:Muted,active),Glyph(Down,active?White:Muted,14)),
                ()=>OptionMenu(picker,new[]{"全部","煮锅","烤箱","榨汁机","通用"},scope.tool,ChooseTool,true),
                "筛选厨具 · "+scope.tool,active?Mint:Light,79,36);
            row.Children.Add(MarginOf(picker,QualityHalfGap));
            return row;
        }
    }
}
