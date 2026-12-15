using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace PetitKitchen {
    partial class Kitchen {
        FrameworkElement Pill(){
            var recipes=Btn(Row(Pic("dishes_d580.png",34),MarginOf(Txt("菜谱",TypeSize.Name,Ink,true),5)),()=>Switch(Cards),"按成品找菜谱",Honey,85,43);
            var items=Btn(Row(ItemArt("草莓",30),MarginOf(Txt("食材",TypeSize.Name,Milk,true),5)),()=>Switch(Produce),"用手头的食材找菜",Clear,83,43);
            var pin=IconBtn(Pin,TogglePin,saved.pinned?"取消置顶":"始终置顶",saved.pinned?Honey:Milk,Clear,34,saved.pinned);
            var split=Box(null,"#73665B");split.Width=1;split.Height=19;
            var row=Row(Handle(22),recipes,MarginOf(items,1),MarginOf(split,4,0,5),LensButton(),MarginOf(pin,3,0,3));
            row.HorizontalAlignment=HorizontalAlignment.Center;
            var bar=Box(row,Cocoa,SmallH/2);bar.Height=SmallH;
            return LensPill(bar);
        }
        FrameworkElement Bar(){
            var bar=Row(Handle(25));
            foreach(int index in new[]{Cards,Produce}){
                bool on=tab==index;
                FrameworkElement pic=index==Cards?Pic("dishes_d580.png",31):ItemArt("草莓",28);
                if(index==Cards && inArchive)pic=Glyph(Check,Mint,19);
                string text=index==Cards?(inArchive?"已会做":"菜谱"):"食材";
                bar.Children.Add(MarginOf(Btn(Row(pic,MarginOf(Txt(text,TypeSize.Name,on?Cocoa:Milk,true),6)),()=>{if(index==Cards && inArchive)ToggleArchive();else Switch(index);},text,on?(inArchive?Pale:Honey):Clear,89,43),2));
            }
            bar.Children.Add(MarginOf(SettingsButton(),2));
            var pin=IconBtn(Pin,TogglePin,saved.pinned?"取消置顶":"始终置顶",saved.pinned?Cocoa:Milk,saved.pinned?Pale:Clear,36,saved.pinned);
            var controls=Row(pin,MarginOf(IconBtn(Fold,Minify,"收回浮条",Milk,Clear,38),6),IconBtn(X,Close,"退出星布小厨",Milk,Clear,38));
            var line=Line(bar,null,controls);line.Height=43;
            var frame=Box(line,Cocoa,Contour.Inset(OuterRadius,13),7,5.5);
            return MarginOf(frame,13,13,13,13);
        }
        FrameworkElement ViewChoice(){
            bool rows=tab==Produce?saved.itemRows:saved.recipeRows;
            var row=Row();
            foreach(bool list in new[]{false,true}){
                bool on=rows==list;
                string name=list?(tab==Produce?"明细":"配方"):"图鉴";
                string art=list?"M3,5H4 M8,5H17 M3,10H4 M8,10H17 M3,15H4 M8,15H17":
                   "M3,3H8V8H3Z M12,3H17V8H12Z M3,12H8V17H3Z M12,12H17V17H12Z";
                var label=Row(Glyph(art,on?Mint:Muted,18),MarginOf(Txt(name,TypeSize.Body,on?Mint:Muted,on),5));
                row.Children.Add(Btn(label,()=>{
                    if(on)return;
                    if(tab==Produce)saved.itemRows=list;else saved.recipeRows=list;
                    Capture();browseY=0;Persist();RefreshResults();
                },"切换到"+name+"视图",on?White:Clear,70,38));
            }
            return Box(row,Light,23,4,4);
        }
        Border gridHost;
        TextBlock countTag;
        FrameworkElement Browser(){
            var search=new TextBox{Text=query,Padding=new Thickness(0),BorderThickness=new Thickness(0),
                Background=Brushes.Transparent,Foreground=B(Ink),CaretBrush=B(Mint),VerticalContentAlignment=VerticalAlignment.Center};
            search.SetResourceReference(FontSizeProperty,TypeSize.Body);
            searchBox=search;
            var hint=Txt("",TypeSize.Body,"#796650");
            hint.IsHitTestVisible=false;
            var clear=IconBtn(X,()=>{search.Clear();search.Focus();},"清除搜索",Muted,Clear,27);
            Action visibility=()=>{hint.Visibility=query.Length==0?Visibility.Visible:Visibility.Hidden;clear.Visibility=query.Length>0?Visibility.Visible:Visibility.Collapsed;};
            visibility();
            var entry=Box(Line(MarginOf(Glyph(SearchIcon,"#816F5C",21),4,0,10),Layer(hint,search),clear),White,23,10,0);
            entry.Height=46;entry.BorderThickness=new Thickness(1.3);entry.BorderBrush=B(Outline);
            search.GotKeyboardFocus+=(s,e)=>entry.BorderBrush=B("#73BFA8");
            search.LostKeyboardFocus+=(s,e)=>entry.BorderBrush=B(Outline);
            search.TextChanged+=(s,e)=>{query=search.Text;browseY=0;visibility();RenderGrid();};
            search.KeyDown+=(s,e)=>{
                if(e.Key!=Key.Enter)return;
                if(tab==Produce){var item=book.FindItems(query,filter,quality).FirstOrDefault();if(item!=null)SelectIngredient(item);}
                else {var d=Filtered().FirstOrDefault();if(d!=null)Pick(d);}
                e.Handled=true;
            };
            var filters=tab==Produce?IngredientKinds():SectionTabs();
            var prepHost=new Border();
            var choices=ViewChoice();
            refreshPrepHeader=()=>{
                bool show=tab==Cards && !inArchive && saved.prep.Count>0;
                hint.Text=tab==Produce?"搜食材、种类或品质":inArchive?"搜已会做的菜":show?"菜名或食材":"搜菜名、食材或效果";
                prepHost.Child=show?MarginOf(PrepButton(),8):null;
                choices.Margin=new Thickness(show?8:12,0,0,0);
            };
            refreshPrepHeader();
            var views=Row(prepHost,choices);
            var top=Col(Bar(),MarginOf(Line(null,entry,views),20,0,20),filters,
                MarginOf(tab==Produce?QualityBar():DishQualityBar(),0,0,0,11));
            countTag=Txt("",TypeSize.Body,Muted,false);
            var bag=Btn(Row(Txt("已选 "+saved.bag.Count+" 种",TypeSize.Body,Mint,true),Glyph(Chevron,Mint,16)),ShowInventory,"调整已有数量",Pale,125,39);
            var actions=tab==Produce?(UIElement)bag:Row(ProgressButton(),inArchive?null:MarginOf(ChefShortcut(),7),MarginOf(SortButton(false),7));
            var footer=MarginOf(Line(countTag,null,actions),23,tab==Cards && saved.recipeRows?12:8,22,tab==Produce?17:saved.recipeRows?21:19);
            gridHost=Box(null,Clear,0,0,0);
            gridHost.ClipToBounds=true;
            RenderGrid();
            return Stack(top,gridHost,footer);
        }
        void RefreshResults(){
            if(tab!=Produce && (side=="dish" || side=="swap") && !ShowDish(dish))side="";
            Draw(false);
        }
        void SetFilter(string value){Capture();filter=value;browseY=0;RefreshResults();}
        ContextMenu OptionsMenu(){
            var menu=new ContextMenu{FontFamily=FontFamily,Foreground=B(Ink),
                LayoutTransform=new ScaleTransform(scale,scale),PlacementTarget=this};
            SetTypeScale(menu.Resources,saved.largeText);
            menu.SetResourceReference(FontSizeProperty,TypeSize.Body);
            menu.SetResourceReference(FrameworkElement.StyleProperty,typeof(ContextMenu));
            return menu;
        }
        void OpenKinds(){
            var menu=OptionsMenu();
            foreach(string kind in new[]{"肉蛋奶","蘑菇","鱼","海鲜"}){
                var option=new MenuItem{Header=kind,IsChecked=kind==filter,Padding=Pad(14,7)};option.Click+=(s,e)=>SetFilter(kind);
                menu.Items.Add(option);
            }
            menu.PlacementTarget=this;menu.IsOpen=true;
        }
        FrameworkElement IngredientKinds(){
            var filters=Row();
            var values=new[]{"全部","水果","蔬菜","谷物","鲜花","更多"};
            foreach(var label in values){
                bool more=label=="更多",chosen=filter==label || more && !values.Contains(filter);
                string text=more && chosen?filter:label;
                var title=Txt(text,TypeSize.Body,chosen?Mint:Muted,chosen);
                FrameworkElement content=more?(FrameworkElement)Row(title,Glyph(Down,Muted,14)):title;
                var btn=Btn(content,()=>{if(more)OpenKinds();else SetFilter(label);},
                    more?"查看其他食材分类":label,chosen?Pale:Clear,more?84:64,39);
                filters.Children.Add(MarginOf(btn,2,0,2));
            }
            filters.Height=60;filters.HorizontalAlignment=HorizontalAlignment.Center;
            return filters;
        }
        FrameworkElement QualityBar(){
            return QualityChoices(false,quality,value=>{
                Capture();quality=value;browseY=0;RefreshResults();
            });
        }
        static readonly string[] OrderLabels={"等级升序","等级降序","力气优先","用时最短","最近查看"};
        int archiveOrder=4;
        int recipeOrder {get{return inArchive?archiveOrder:saved.sort;}}
        // Both the chevron and the popup follow the position of the filter row.
        PlacementMode ChoicePlacement {get{return tab==Produce?PlacementMode.Bottom:PlacementMode.Top;}}
        FrameworkElement ChoiceArrow(string ink){
            return Glyph(ChoicePlacement==PlacementMode.Top?Up:Down,ink,14);
        }
        void OpenChoiceMenu(Button anchor,string[] labels,int current,Action<int> choose){
            var menu=OptionsMenu();
            menu.PlacementTarget=anchor;
            menu.Placement=ChoicePlacement;
            menu.VerticalOffset=(menu.Placement==PlacementMode.Top?-6:6)*scale;
            menu.MinWidth=anchor.Width;
            foreach(int index in Enumerable.Range(0,labels.Length)){
                var option=new MenuItem{Header=labels[index],IsChecked=index==current,Padding=Pad(13,7)};
                AutomationProperties.SetName(option,labels[index]);
                option.Click+=(s,e)=>choose(index);
                menu.Items.Add(option);
            }
            menu.IsOpen=true;
        }
        Button SortButton(bool matches){
            int current=matches?saved.matchSort:recipeOrder;
            var labels=matches?new[]{"匹配优先","等级升序","等级降序","力气优先","缺料最少"}:OrderLabels;
            if(inArchive)labels=new[]{"等级升序","等级降序","力气优先","用时最短","最近学会"};
            Action<int> choose=index=>{
                Capture();
                if(matches){saved.matchSort=index;matchY=0;}
                else if(inArchive){archiveOrder=index;browseY=0;}
                else{saved.sort=index;browseY=0;}
                if(!inArchive)Persist();
                Draw(false);
            };
            Button button=null;
            var face=Row(Txt(labels[current],TypeSize.Body,Mint,true),ChoiceArrow(Mint));
            button=Btn(face,()=>OpenChoiceMenu(button,labels,current,choose),"排序 · "+labels[current],Pale,100,37);
            return button;
        }
        IEnumerable<Dish> Filtered(){
            var list=book.Find(query).Where(d=>ShowDish(d));
            // Keep a literal search hit ahead of broader ingredient matches.
            string q=Book.Query(query);
            var ordered=list.OrderBy(d=>q==""?0:d.name==q?0:d.name.Contains(q)?1:2);
            switch(recipeOrder){
                case 1:return ordered.ThenBy(d=>!d.Leveled).ThenByDescending(d=>d.Leveled?d.level:0);
                case 2:return ordered.ThenByDescending(d=>d.energy);
                case 3:return ordered.ThenBy(d=>d.slots.Length==0).ThenBy(d=>d.seconds);
                case 4:
                    if(inArchive)return ordered.ThenBy(d=>saved.learned.IndexOf(d.id));
                    return ordered.ThenBy(d=>saved.recent.Contains(d.id)?saved.recent.IndexOf(d.id):99);
                default:return ordered.ThenBy(d=>d.Leveled?d.level.Value:d.tier=="秘制"?10:d.Miracle?11:d.slots.Length>0?12:13);
            }
        }
        void RenderGrid(){
            int count;
            if(tab==Produce){
                var items=book.FindItems(query,filter,quality).ToList();count=items.Count;
                browsing=saved.itemRows?Many(items,ItemRow,false,10,browseY):Many(items,IngredientTile,true,15,browseY);
                countTag.Text=count+" 种食材";
            }else{
                var items=Filtered().ToList();count=items.Count;
                browsing=saved.recipeRows?Many(items,d=>FormulaRow(book.Match(d,saved.bag)),false,7,browseY):Many(items,DishTile,true,15,browseY);
                countTag.Text=(inArchive?"已会做  ":"")+count+" 道";
            }
            FrameworkElement empty=null;
            if(count==0){
                if(tab==Produce){
                    var reset=Btn(Label("清除筛选",TypeSize.Caption,Mint),()=>{
                        Capture();query="";filter="全部";quality=-1;browseY=0;Draw(false);
                    },"重置食材筛选",Pale,122,37);
                    var box=Col(Empty("没有找到食材","试试其他种类或品质"),MarginOf(reset,0,16));
                    box.VerticalAlignment=VerticalAlignment.Center;empty=box;
                }else empty=EmptyDishes(book.Find(query));
            }
            gridHost.Margin=new Thickness(17,0,count==0?17:9,0);
            gridHost.Child=count==0?empty:(UIElement)browsing;
        }
        FrameworkElement Empty(string title,string sub){
            var v=Col(Pic("dishes_d470.png",62),MarginOf(Label(title,TypeSize.Body),0,10),MarginOf(Label(sub,TypeSize.Caption,Muted,false),0,6));
            v.VerticalAlignment=VerticalAlignment.Center;return v;
        }
        FrameworkElement Tile(string name,FrameworkElement img,Action pick,bool on,string tip,FrameworkElement badge,FrameworkElement marker,int grade=-1,string wash="#F9E9C9"){
            const double width=TileWidth-10,height=TileHeight-10;
            const double gap=8,depth=3;
            var title=Label(name,name.Length>=8?TypeSize.Caption:name.Length>=7?TypeSize.Body:TypeSize.Name,on?Mint:Ink);
            title.MaxWidth=width-6;
            // The picture is inset by 8 on three sides. The same inset is
            // subtracted from its radius to keep the corners parallel.
            var picture=Box(img,wash,Contour.Inset(CardRadius,gap));
            if(grade>=0)picture.Background=Finishes[grade];
            picture.Width=width-2*gap;picture.Height=86;
            var field=Layer(picture);field.Height=86;
            if(badge!=null)field.Children.Add(Corner(badge,false,false,3,3));
            if(marker!=null)field.Children.Add(Corner(marker,true,false,3,3));
            // Center the name between the picture and the bottom of the face, above the shadow.
            var caption=Layer(title);caption.Height=height-depth-gap-field.Height;
            var body=Col(MarginOf(field,gap,gap,gap),caption);
            body.Width=width;body.Height=height;
            var tile=Surface(Btn(body,pick,tip,on?"#E6F6E5":White,width,height),CardRadius,depth);
            tile.BorderThickness=new Thickness(on?2.6:0);
            tile.BorderBrush=B(on?"#378E76":Outline);
            return MarginOf(tile,5,2,5,8);
        }
        FrameworkElement DishTile(Dish d){
            string tip=d.name+"  ·  "+d.Section+"  ·  "+d.Grade+"  ·  "+d.tool+"\n"+d.Hint;
            return Tile(d.name,Pic(d.icon,79),()=>Pick(d),(side=="dish"||side=="swap") && dish==d,
                        tip,DishSeal(d),Level(d),d.quality);
        }
        FrameworkElement IngredientTile(Ingredient item){
            int n=CountOf(item.name),grade=item.Quality;
            FrameworkElement count=n>0?Seal("✓ "+n,Mint):null;
            return Tile(item.name,ItemArt(item.name,73),()=>SelectIngredient(item),n>0,item.Info,Seal(Marks[grade],GradeSeal[grade]),count,grade);
        }
        FrameworkElement ItemRow(Ingredient item){
            int n=CountOf(item.name);
            var caption=RowCaption(Txt(item.name,TypeSize.Name,Ink,true),Txt(item.source,TypeSize.Caption,Muted),4);
            var end=n>0?Badge("已选 "+n):Badge(item.Grade,GradeInk[item.Quality],GradeFill[item.Quality]);
            var row=Line(MarginOf(ActualItem(item.name,56),4,0,12),caption,end);
            var btn=FullBtn(row,()=>SelectIngredient(item),item.Info,n>0?Pale:White,78);
            return MarginOf(btn,2,1,5,5);
        }
        int CountOf(string name){int qty;return saved.bag.TryGetValue(name,out qty)?qty:0;}
        void SelectIngredient(Ingredient item){
            var n=item.name;
            if(saved.bag.ContainsKey(n))saved.bag.Remove(n);else saved.bag[n]=1;
            readyOnly=false;swaps.Clear();Persist();
            Capture();matchY=0;side=saved.bag.Count==0?"":"matches";
            Draw();
        }
        void ShowInventory(){side="bag";Draw();}
        void Adjust(string name,int delta){
            int qty=CountOf(name)+delta;
            if(qty>0)saved.bag[name]=Math.Min(999,qty);else saved.bag.Remove(name);
            swaps.Clear();Persist();Draw(false);
        }
        FrameworkElement Stepper(int value,int minimum,int maximum,string suffix,Action<int> change){
            var minus=IconBtn(Minus,()=>change(-1),"减少数量",Ink,Light,37);
            var plus=IconBtn(Plus,()=>change(1),"增加数量",Mint,Pale,37);
            minus.IsEnabled=value>minimum;plus.IsEnabled=value<maximum;
            var label=Label(value+suffix,TypeSize.Body);label.Width=suffix.Length>0?62:45;
            return Row(minus,label,plus);
        }
        FrameworkElement SideTitle(string text,UIElement end=null,string backText="返回"){
            var label=Txt(text,TypeSize.Heading,Ink,true);
            var title=Line(MarginOf(IconBtn(Back,BackToList,backText,Ink,Light,38),0,0,10),label,end);title.Height=68;
            return MarginOf(title,17,1,20,0);
        }
        Button Primary(string text,Action action,string tip=""){
            var btn=Btn(Label(text,TypeSize.Name,White),action,tip==""?text:tip,Mint,0,48);
            btn.HorizontalAlignment=HorizontalAlignment.Stretch;
            return btn;
        }
        Dictionary<string,int> undoBag;
        FrameworkElement Inventory(){
            var title=SideTitle("我的食材",Btn(Txt("清空",TypeSize.Caption,Coral,true),()=>{
                if(saved.bag.Count==0)return;
                undoBag=new Dictionary<string,int>(saved.bag);saved.bag.Clear();swaps.Clear();Persist();Draw();
            },"清空本次选择",Clear,44));
            var back=MarginOf(Primary("看能做什么",()=>{tab=Produce;query="";filter="全部";quality=-1;readyOnly=false;side="matches";Draw();}),14,8,14,14);
            back.IsEnabled=saved.bag.Count>0;
            var rows=Col();
            foreach(var p in saved.bag){
                var i=book.Items[p.Key];
                var titleInfo=RowCaption(Txt(i.name,TypeSize.Name,Ink,true),Txt(i.source,TypeSize.Caption,Muted));
                var row=Line(MarginOf(ActualItem(i.name,52),0,0,9),titleInfo,Stepper(p.Value,0,999,"",d=>Adjust(i.name,d)));
                row.ToolTip=i.Info;
                rows.Children.Add(MarginOf(Box(row,White,22,13,10),0,0,0,6));
            }
            if(saved.bag.Count==0){
                rows.VerticalAlignment=VerticalAlignment.Center;
                rows.Children.Add(Empty("还没选食材","点食材图标即可加入"));
                if(undoBag!=null)rows.Children.Add(MarginOf(Btn(Txt("撤销清空",TypeSize.Caption,Mint,true),()=>{saved.bag=undoBag;undoBag=null;Persist();Draw();},"恢复刚才的选择",Pale),0,14));
                return Stack(title,MarginOf(rows,14,0,14),back);
            }
            auxiliary=Scroll(rows);auxiliary.ScrollToVerticalOffset(restoreAux);
            return Stack(title,MarginOf(auxiliary,14,0,12),back);
        }
    }
}
