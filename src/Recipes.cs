using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Web.Script.Serialization;

namespace PetitKitchen {
    public sealed class Ingredient {
        public string name, kind, rank, icon, source, url;
        public string[] groups, islands;
        public int? price, buy;

        public int Quality { get {return rank=="特等"?3:rank=="稀有"?2:rank=="蓝色"?1:0;} }
        public static readonly string[] Colors={"普通","蓝色","紫色","金色"};
        public string Grade {get {return Colors[Quality];}}
        public string Info {
            get {
                string priceText = price.HasValue ? "卖价 " + price + " 碎钱" : (buy.HasValue ? "买价 " + buy + " 碎钱" : "");
                return name + "  ·  " + kind + "  ·  "+Grade+(Quality>=2?" "+rank:"") + "\n" +
                    source + (priceText!="" ? "  ·  "+priceText : "") +
                    (islands.Length==0 ? "" : "\n"+String.Join("、",islands)) +
                    (groups.Length==0 ? "" : "\n"+String.Join("、",groups.Select(Book.Short)));
            }
        }
    }
    public sealed class Buff {
        public string title,detail;
        public int? chance;
        public bool gift;
    }
    public sealed class Dish {
        public string id, name, icon, tool, category, tier, flavor, taste, expiry;
        public int? level;
        public int seconds, energy, quality;
        public static readonly string[] Colors={"白色","蓝色","紫色","金色"};
        public string Grade {get{return Colors[quality];}}
        public string[] learn, slots;
        public Buff effect;
        public bool Miracle { get { return tier=="奇迹"; } }
        public bool Leveled {get {return level.HasValue && !Miracle && slots.Length>0;}}
        public string LevelTag {get {return Leveled?level+"级":Miracle?"奇迹":slots.Length==0?"神秘":tier=="秘制"?"秘制":"什锦";}}
        // The site also calls free cooking and failed dishes "简单".
        // The kitchen's four tabs only include regular and secret recipes.
        public string Section {get{return Leveled?tier:LevelTag;}}
        public bool InLevel(int chef) {return chef==0 || !level.HasValue || level.Value<=chef;}
        public string Hint {
            get {
                if (Miracle) return "厨艺 4 级起，制作"+category+"时有机会出现。";
                if (slots.Length==0) return "没有固定配方，无法按用料推算。";
                return (level.HasValue ? "厨艺 "+level+" 级" : tier) + (learn.Length>0?" · "+String.Join(" / ",learn):"");
            }
        }
    }
    public sealed class Part {
        public string Key;
        public readonly Dictionary<string,int> Used=new Dictionary<string,int>();
        public int Need;
        public int Have { get { return Used.Values.Sum(); } }
        public int Gap { get { return Need-Have; } }
        public bool Unknown;
    }
    public sealed class Plan {
        public Dish Dish;
        public Part[] Parts;
        public int Gap {get {return Parts.Sum(p=>p.Gap);}}
        public int Have {get {return Parts.Sum(p=>p.Have);}}
        public bool Verified {get {return Parts.Length>0 && !Parts.Any(p=>p.Unknown);}}
        public bool Ready {get {return Verified && Gap==0;}}
    }

    public sealed class Book {
        public readonly List<Dish> Dishes;
        public readonly Dictionary<string,Ingredient> Items;
        public readonly Dictionary<string,string[]> Options;
        public readonly Dictionary<string,List<Dish>> Index=new Dictionary<string,List<Dish>>();
        public readonly Dictionary<string,string> Search=new Dictionary<string,string>();
        public readonly string[] Quick = {"草莓","小麦","奶","苹果","蛋","肉","番茄","水稻","金针菇","土豆","胡萝卜","蓝莓","竹笋","甜瓜","黄瓜","卷心菜","玉米","芒果","小丑鱼","辣椒","菠萝","李子","大蒜","茄子"};
        public static T Read<T>(string resource) {
            using(var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource),Encoding.UTF8))
                return new JavaScriptSerializer().Deserialize<T>(reader.ReadToEnd());
        }
        public static string Short(string key) {
            return key.Replace("金色特等品质","特等").Replace("紫色稀有品质","稀有").Replace(" / ","或");
        }
        public Book() {
            Dishes=Read<List<Dish>>("recipes.json");
            Items=Read<Ingredient[]>("ingredients.json").ToDictionary(i=>i.name);
            Options=Read<Dictionary<string,string[]>>("groups.json");
            foreach (string key in Dishes.SelectMany(d=>d.slots).Distinct())
                if(!Options.ContainsKey(key)) Options[key]=Items.ContainsKey(key)?new[]{key}:new string[0];
            foreach (string name in Items.Keys) Index[name]=new List<Dish>();
            foreach (var d in Dishes) {
                foreach (string n in d.slots.SelectMany(k=>Options[k]).Distinct()) Index[n].Add(d);
                Search[d.id]=d.name+" "+d.tool+" "+d.category+" "+d.flavor+" "+d.Section+" "+d.Grade+" "+d.taste+" "+
                    (d.effect!=null?d.effect.title:"")+" "+String.Join(" ",d.slots)+" "+String.Join(" ",d.learn);
            }
            foreach(string key in Options.Keys.ToArray())
                Options[key] = Options[key].OrderBy(n=>Items[n].Quality)
                    .ThenBy(n=>n==key || (key=="稻米" && n=="水稻")?0:1)
                    .ThenBy(n=>Items[n].price ?? Items[n].buy ?? 9999).ThenBy(n=>n.Length).ToArray();
        }
        public static string Query(string s) {
            return s.Trim().Replace("牛奶","奶").Replace("鸡蛋","蛋").Replace("西红柿","番茄").Replace("马铃薯","土豆");
        }
        public IEnumerable<Dish> Find(string query) {
            string q=Query(query);
            int grade=Array.IndexOf(Dish.Colors,q);
            if(grade>=0)return Dishes.Where(d=>d.quality==grade);
            List<Dish> byIngredient;
            Index.TryGetValue(q,out byIngredient);
            return Dishes.Where(d=>Search[d.id].Contains(q) || (byIngredient!=null && byIngredient.Contains(d)))
                .OrderBy(d=>q==""?0:d.name==q?0:d.name.Contains(q)?1:Search[d.id].Contains(q)?2:3)
                .ThenBy(d=>d.slots.Length==0?3:d.slots.Any(k=>Options[k].Length==0)?2:d.level==null?1:0)
                .ThenBy(d=>d.level??99);
        }
        public IEnumerable<Ingredient> FindItems(string query,string kind,int quality=-1) {
            string q=Query(query);
            int grade=Array.IndexOf(Ingredient.Colors,q);
            return Items.Values.Where(i=>(kind=="全部"||i.kind==kind) && (quality<0||i.Quality==quality) &&
                    (grade>=0?i.Quality==grade:i.name.Contains(q)||i.groups.Any(g=>g.Contains(q))||i.rank==q))
                .OrderBy(i=>q!="" && i.name==q?-1:q!="" && i.name.Contains(q)?0:1)
                .ThenBy(i=>Array.IndexOf(Quick,i.name)<0?99:Array.IndexOf(Quick,i.name))
                .ThenBy(i=>i.name.Length).ThenBy(i=>i.Quality);
        }

        // Max flow with capacity on both ingredient quantities and recipe requirements.
        // An augmenting path can move a melon from a yellow to a green slot if a
        // second, yellow-only fruit is available. Never expand a stack into copies.
        sealed class Edge {
            public int To, Left;
            public Edge Back;
        }
        static Edge Connect(List<Edge>[] graph, int from, int to, int count) {
            var f = new Edge {To=to,Left=count};
            var b = new Edge {To=from,Left=0,Back=f};
            f.Back=b; graph[from].Add(f); graph[to].Add(b); return f;
        }
        static int Send(List<Edge>[] graph, int v, int amount, bool[] seen) {
            if(v==graph.Length-1) return amount;
            seen[v]=true;
            foreach (var e in graph[v]) {
                if(e.Left==0 || seen[e.To]) continue;
                int used=Send(graph,e.To,Math.Min(amount,e.Left),seen);
                if(used==0) continue;
                e.Left-=used; e.Back.Left+=used;
                return used;
            }
            return 0;
        }
        public Plan Match(Dish d, IDictionary<string,int> bag, int portions=1, IDictionary<string,string> choices=null) {
            if(portions<1 || portions>99) throw new ArgumentOutOfRangeException("portions");
            return new Plan{Dish=d,Parts=Allocate(d.slots,bag,portions,choices,d)};
        }
        public bool CanPrepare(Dish dish){
            return dish.slots.Length>0 && dish.slots.All(k=>Options[k].Length>0);
        }
        // One portion per recipe. Allocate the combined requirements in one
        // flow so two recipes cannot both claim the last mushroom.
        public Part[] Prepare(IEnumerable<Dish> dishes,IDictionary<string,int> bag){
            var batch=dishes.Distinct().ToList();
            if(!batch.All(CanPrepare))throw new ArgumentException("Incomplete recipe","dishes");
            return Allocate(batch.SelectMany(d=>d.slots),bag,1,null,null);
        }
        Part[] Allocate(IEnumerable<string> slots,IDictionary<string,int> bag,int portions,
            IDictionary<string,string> choices,Dish single){
            var requirements=slots.GroupBy(k=>k).Select(g=>new Part{
                Key=g.Key,Need=g.Count()*portions,Unknown=Options[g.Key].Length==0
            }).ToArray();
            if(bag.Count==0 || requirements.Length==0)return requirements;
            var stock=bag.Where(x=>x.Value>0 && Index.ContainsKey(x.Key) && (single==null || Index[x.Key].Contains(single)))
                .OrderBy(x=>Items[x.Key].Quality)
                .ThenBy(x=>Items[x.Key].price??Items[x.Key].buy??9999).ToArray();
            if(stock.Length==0)return requirements;
            var parts=requirements.OrderBy(p=>Options[p.Key].Length).ToArray();
            int end=1+parts.Length+stock.Length;
            var graph=Enumerable.Range(0,end+1).Select(x=>new List<Edge>()).ToArray();
            for(int n=0;n<stock.Length;n++) Connect(graph,parts.Length+1+n,end,stock[n].Value);
            for(int j=0;j<parts.Length;j++){
                Connect(graph,0,1+j,parts[j].Need);
                for(int n=0;n<stock.Length;n++)
                    if(Options[parts[j].Key].Contains(stock[n].Key) &&
                       (choices==null || !choices.ContainsKey(parts[j].Key) || choices[parts[j].Key]==stock[n].Key))
                        Connect(graph,j+1,parts.Length+1+n,parts[j].Need);
            }
            while(Send(graph,0,int.MaxValue,new bool[end+1])>0) {}
            for(int j=0;j<parts.Length;j++)
                foreach(var edge in graph[j+1])
                    if(edge.To>parts.Length && edge.Back.Left>0)
                        parts[j].Used.Add(stock[edge.To-parts.Length-1].Key,edge.Back.Left);
            return requirements;
        }
        public bool Specific(Part part) {
            if(part.Have==0)return false;
            string name=part.Key.Replace("金色特等品质","").Replace("紫色稀有品质","");
            return Options[part.Key].Length==1 || part.Used.Keys.Any(n=>n==name || (name=="稻米" && n.Contains("水稻")) ||
                (Items[n].kind!=name && n.EndsWith(name) && name!="鱼" && name!="虾" && name!="蟹" && name!="龙虾" && name!="海胆"));
        }
        public IEnumerable<Plan> Reverse(IDictionary<string,int> bag) {
            return bag.Keys.Where(Index.ContainsKey).SelectMany(k=>Index[k]).Distinct().Select(d=>Match(d,bag))
                .Where(p=>p.Have>0).OrderBy(p=>!p.Verified?2:p.Ready?0:1)
                .ThenByDescending(p=>p.Have).ThenByDescending(p=>p.Parts.Count(Specific))
                .ThenBy(p=>p.Gap).ThenBy(p=>p.Dish.level??10).ThenByDescending(p=>p.Dish.energy);
        }
    }
}
