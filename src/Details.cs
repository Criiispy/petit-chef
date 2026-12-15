using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace PetitKitchen {
    partial class Kitchen {
        // One tap on a food shows every recipe that can use it. Sorting is by
        // a single portion so changing the plan for one dish never hides others.
        List<Plan> SortedMatches(){
            var rows=book.Reverse(saved.bag).Where(x=>ShowDish(x.Dish));
            switch(saved.matchSort){
                case 1:rows=rows.OrderBy(p=>p.Dish.Leveled?p.Dish.level:99);break;
                case 2:rows=rows.OrderByDescending(p=>p.Dish.Leveled?p.Dish.level:0);break;
                case 3:rows=rows.OrderByDescending(p=>p.Dish.energy);break;
                case 4:rows=rows.OrderBy(p=>!p.Verified).ThenBy(p=>p.Gap);break;
            }
            return rows.ToList();
        }
        FrameworkElement Matches(){
            var results=SortedMatches();
            var current=results.Where(x=>!readyOnly||x.Ready).ToList();
            int ready=results.Count(x=>x.Ready);
            string name=saved.bag.Count==1?saved.bag.Keys.First():"已选 "+saved.bag.Count+" 种";
            var title=SideTitle(name+"  ·  "+results.Count+" 道",
                Btn(Txt("改数量",TypeSize.Body,Mint,true),ShowInventory,"调整选中食材的数量",Pale,92,38));
            var toggle=Btn(Row(Glyph(Check,readyOnly?White:Mint,15),Txt(" 材料齐全 "+ready,TypeSize.Body,readyOnly?White:Mint,true)),()=>{
                Capture();matchY=0;readyOnly=!readyOnly;Draw(false);
            },"切换仅看材料齐全的菜",readyOnly?Mint:Pale,142,38);
            var info=MarginOf(Line(Row(SortButton(true),MarginOf(ChefShortcut(),7)),null,toggle),22,12,22,12);
            matching=Many(current,FormulaRow,false,7,matchY);
            var legend=Line(null,Txt("按 1 份算   ·   绿勾代表已有",TypeSize.Caption,Muted),
                Row(Seal("紫",GradeSeal[2]),Txt(" 稀有   ",TypeSize.Caption,GradeInk[2]),Seal("金",GradeSeal[3]),Txt(" 特等",TypeSize.Caption,GradeInk[3])));
            UIElement empty=current.Count>0?null:results.Count==0?EmptyDishes(book.Reverse(saved.bag).Select(p=>p.Dish)):
                Empty("还没凑齐","点「材料齐全」可看缺哪些食材");
            title.Height=61;
            return Stack(Col(title,SectionTabs(),DishQualityBar(),info),current.Count==0?empty:(UIElement)MarginOf(matching,15,0,9),
                MarginOf(legend,23,11,23,16));
        }
        static string RankColor(string key){
            return key.StartsWith("金色")?"#AE7411":key.StartsWith("紫色")?"#8758B1":
                key.StartsWith("红色")?"#C25043":key.StartsWith("黄色")?"#A97018":
                key.StartsWith("蓝色")?"#456FBE":key.StartsWith("绿色")?Mint:Ink;
        }
        string Suggested(Part p,bool useSwaps=true){
            string chosen;
            if(useSwaps && swaps.TryGetValue(p.Key,out chosen) && book.Options[p.Key].Contains(chosen))return chosen;
            var options=book.Options[p.Key];
            if(options.Length==0) return "";
            if(p.Used.Count>0)return p.Used.Keys.First();
            if(options.Contains(p.Key))return p.Key;
            if(p.Key=="黄色水果")return "芒果";
            if(p.Key=="绿色水果")return "甜瓜";
            if(p.Key=="红色水果")return "苹果";
            if(p.Key=="蓝色水果")return "蓝莓";
            return options[0];
        }
        static string Breakdown(Part p){return String.Join("、",p.Used.Select(x=>x.Key+(x.Value>1?"×"+x.Value:"")));}
        string PartTip(Part p,bool useSwaps=true){
            var chosen=Suggested(p,useSwaps);
            if(p.Unknown)return "资料尚未列出符合这个条件的具体食材";
            string grade=RequiredGrade(p.Key)<0?"品质不限":RequiredGrade(p.Key)==3?"仅金色特等":"仅紫色稀有";
            return Book.Short(p.Key)+" ×"+p.Need+" · "+grade+(p.Have>0?"\n已选 "+Breakdown(p):"")+
                (saved.bag.Count>0&&p.Gap>0?"\n还差 "+p.Gap:"")+"\n"+(book.Options[p.Key].Length>1 && !(useSwaps && swaps.ContainsKey(p.Key)) && p.Have==0?"示例 · ":"")+book.Items[chosen].Info;
        }
        FrameworkElement Recipe(){
            var plan=book.Match(dish,saved.bag,portions,swaps);
            var top=SideTitle(dish.name,LearnedButton(dish),fromPrep?"返回备料单":tab==Produce?"返回能用的菜":"收起配方");
            string meta=dish.tool+"  ·  "+dish.Section+"  ·  "+dish.category;
            var stat=Line(Row(MarginOf(DishSeal(dish),0,0,5),MarginOf(Level(dish),0,0,8)),Txt(meta,TypeSize.Body,Ink,false),
                Txt("力气 +"+dish.energy+"  ·  "+dish.seconds+" 秒",TypeSize.Caption,Muted,true));
            var fx=dish.effect;
            var info=Col(stat);
            if(plan.Parts.Length>0)info.Children.Add(MarginOf(Formula(plan,true),0,10,0,7));
            else info.Children.Add(MarginOf(Pic(dish.icon,76),0,7));
            if(fx!=null)info.Children.Add(MarginOf(Label(fx.title.Replace(" ","")+" · "+fx.chance+"% "+fx.detail.Replace(" ",""),TypeSize.Body,Mint,true),0,3));
            else if(dish.taste!="")info.Children.Add(MarginOf(Label(dish.taste+(dish.flavor==""?"":"  ·  "+dish.flavor),TypeSize.Body,Mint),0,3));
            var summary=Box(info,"#F6EBCB",24,12,14);
            summary.ToolTip=dish.name+" · "+dish.Hint+"\n保质期 "+dish.expiry+"  "+dish.flavor+
                (fx!=null?"\n"+(fx.gift?"赠送":"食用")+"效果 · "+fx.title+" · "+fx.chance+"% · "+fx.detail:"");
            if(plan.Parts.Length==0){
                var extra=Col(MarginOf(summary,19,0,19),MarginOf(Wrap(dish.Hint,TypeSize.Caption,Ink),18,16,18,12));
                if(dish.Miracle){
                    extra.Children.Add(MarginOf(Txt("可以先做这些"+dish.category,TypeSize.Caption,Mint,true),18,6,0,9));
                    var opts=Many(book.Dishes.Where(d=>d.category==dish.category && d.slots.Length>0 &&
                        saved.learned.Contains(d.id)==inArchive && (inArchive || normal.allLevels || d.InLevel(saved.myChef))),DishTile,true);
                    return Stack(top,Stack(extra,MarginOf(opts,11,0,6,10)));
                }
                return Stack(top,extra);
            }
            var stepper=Stepper(portions,1,99," 份",delta=>{portions+=delta;Draw(false,true);});
            var heading=Line(null,Txt("所需食材",TypeSize.Name,Ink,true),stepper);heading.Height=62;
            var parts=Col();
            foreach(var p in plan.Parts)parts.Children.Add(PartRow(p));
            if(dish.learn.Length>0){
                string routes=String.Join("、",dish.learn);
                parts.Children.Add(MarginOf(Wrap("学法  "+routes,TypeSize.Caption,dish.tier=="秘制"?Coral:Muted),4,5,4,4));
            }else if(!plan.Verified) parts.Children.Add(MarginOf(Wrap("荤素的具体范围尚未确认，暂不计入材料齐全。",TypeSize.Caption),4,4));
            if(saved.bag.Count>0 && plan.Verified) {
                string message=plan.Ready?"食材已齐":"还差 "+plan.Gap+" 个";
                parts.Children.Add(MarginOf(Txt(message,TypeSize.Body,plan.Ready?Mint:Muted,true),4,9,4,4));
            }
            var banner=Col(MarginOf(summary,19,0,19),MarginOf(heading,24,0,20));
            // On shorter displays the summary scrolls with the ingredient list.
            auxiliary=Scroll(shortDetail?Col(banner,MarginOf(parts,19,0,12)):parts);
            auxiliary.ScrollToVerticalOffset(restoreAux);
            return Stack(shortDetail?(UIElement)top:Col(top,banner),
                shortDetail?MarginOf(auxiliary,0,0,0,18):MarginOf(auxiliary,19,0,12,18));
        }
        FrameworkElement PartRow(Part part){
            string key=part.Key;
            var choices=book.Options[key];
            string selected=Suggested(part);
            string text=Book.Short(key);
            string sub=part.Unknown?"范围待确认":part.Have>0?"已选 "+Breakdown(part):
                choices.Length==1?book.Items[selected].source:swaps.ContainsKey(key)?"用 "+selected+"  ·  可换":selected==text?
                "可选 "+choices.Length+" 种  ·  品质不限":"例如 "+selected+"  ·  "+choices.Length+" 种";
            if(part.Have>0 && part.Gap>0 && swaps.ContainsKey(key))sub+=" · 补 "+selected;
            int grade=RequiredGrade(key);
            var title=Txt(grade>=2?(grade==3?"金色特等 · ":"紫色稀有 · ")+SlotName(key):text,TypeSize.Name,grade>=2?GradeInk[grade]:RankColor(key),true);
            var info=RowCaption(title,Txt(sub,TypeSize.Caption,part.Have>0?Mint:Muted));
            var amount=Txt("×"+part.Need,TypeSize.Body,Ink,true);
            var count=Row(amount);
            if(saved.bag.Count>0 && !part.Unknown){
                var gap=part.Gap==0?Glyph(Check,Mint,17):Txt("差"+part.Gap,TypeSize.Body,Coral,true);
                count.Children.Add(MarginOf(gap,6));
            }
            if(!part.Unknown)count.Children.Add(MarginOf(Glyph(Chevron,"#B1A58E",13),3));
            bool concrete=choices.Length==1 || swaps.ContainsKey(key) || (part.Have>0 && part.Used.Count==1);
            var image=concrete && selected!=""?ActualItem(selected,51):Sample(selected!=""?selected:key,51,grade,grade>=2);
            var row=Line(MarginOf(image,0,0,12),info,count);
            var btn=FullBtn(row,()=>PickPart(part),PartTip(part),part.Gap==0?"#E6F4E6":White,70);
            if(part.Unknown)btn.Cursor=Cursors.Help;
            return MarginOf(btn,0,0,3,8);
        }
        string swapSearch="";
        FrameworkElement Alternatives(){
            var list=book.Options[swapKey];
            var optionsTitle=Book.Short(swapKey)+"  ·  "+list.Length+" 种";
            var note=Wrap("点食材指定用料，右侧加减已有数量。",TypeSize.Body);
            var automatic=Btn(Txt("自动搭配",TypeSize.Body,swaps.ContainsKey(swapKey)?Muted:Mint,true),()=>{
                swaps.Remove(swapKey);side="dish";Draw(retainMain:true);
            },"按已有食材自动选择",Pale,94,38);
            var title=SideTitle(optionsTitle,automatic,"返回配方");
            Func<string,FrameworkElement> make=name=>{
                var i=book.Items[name];int n=CountOf(name);
                var source=String.Join(" · ",new[]{i.source,i.price.HasValue?"卖 "+i.price:i.buy.HasValue?"买 "+i.buy:""}.Where(s=>s!=""));
                var left=Line(MarginOf(ActualItem(name,52),0,0,11),RowCaption(Txt(name,TypeSize.Name,Ink,true),Txt(source,TypeSize.Caption,Muted)),null);
                var choose=FullBtn(left,()=>{
                    swaps[swapKey]=name;side="dish";Draw(retainMain:true);
                },i.Info,n>0?Pale:White,71);
                return MarginOf(Line(null,choose,MarginOf(Stepper(n,0,999,"",d=>Adjust(name,d)),6)),0,0,3,5);
            };
            var host=Box(null,Clear,0);
            var search=new TextBox{Text=swapSearch,Background=Brushes.Transparent,Foreground=B(Ink),CaretBrush=B(Mint),
                BorderThickness=new Thickness(0),Padding=Pad(8,8)};
            search.SetResourceReference(FontSizeProperty,TypeSize.Body);
            var searchHint=MarginOf(Txt("筛选可用的食材…",TypeSize.Body,Muted),10);searchHint.IsHitTestVisible=false;
            Action draw=()=>{
                searchHint.Visibility=search.Text==""?Visibility.Visible:Visibility.Hidden;
                var filtered=list.Where(n=>n.Contains(Book.Query(search.Text))).OrderByDescending(n=>CountOf(n)>0).ToList();
                bool typing=swapSearch!=search.Text;swapSearch=search.Text;
                auxiliary=Many(filtered,make,false,12,typing?0:restoreAux);
                host.Margin=new Thickness(18,0,filtered.Count==0?18:13,17);
                host.Child=filtered.Count>0?(UIElement)auxiliary:Empty("没有这种替代品","试试别的名字");
            };
            search.TextChanged+=(s,e)=>draw();draw();
            var find=Box(Line(Glyph(SearchIcon,Muted,20),Layer(search,searchHint),null),White,24,14,2);
            find.BorderThickness=new Thickness(1.3);find.BorderBrush=B(Outline);
            search.GotKeyboardFocus+=(s,e)=>find.BorderBrush=B("#73BFA8");
            search.LostKeyboardFocus+=(s,e)=>find.BorderBrush=B(Outline);
            return Stack(Col(title,MarginOf(note,23,0,19,14),list.Length>9?MarginOf(find,19,0,19,12):null),host);
        }
        FrameworkElement UsageGuide(){
            var title=SideTitle("使用说明");
            var text=Col(Txt("边玩边查",TypeSize.Name,Mint,true),
                MarginOf(Wrap("拖动左侧小点移动挂件，点图钉切换置顶。右键可以退出，按 Esc 返回。",TypeSize.Body,Ink),0,6),
                MarginOf(Wrap("点浮条的「识菜」，回到游戏烹饪台选菜，就能看到一份的用料。点配方看详情，再点「识菜」关闭。手动查询时自动暂停，收回浮条后继续。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("只在本机识别星布谷地窗口，不保存画面。小厨会自动找菜名和菜图，窗口大小变化时会重新定位。看不清时尝试系统文字识别。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("点「菜谱」按分类、品质和厨具找菜，按 Ctrl + F 搜索。选一次厨艺等级，也会显示低等级的菜。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("点「食材」选已有的材料，看能做哪些菜。配方中的紫色和金色字标表示需要对应品质。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("在「配方」里点「＋备料」，再打开搜索框旁的「备料单」。每道按一份计算，同一份食材只分配一次。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("做成功后点「会做了！」，这道菜会从待做列表中隐藏。点「已会做」可以找回。",TypeSize.Body,Ink),0,12),
                MarginOf(Wrap("在「设置」里调整窗口、字号和透明度。资料日期与来源见「关于小厨」。"),0,16));
            return Stack(title,MarginOf(Scroll(text),22,0,19,16));
        }
    }
}
