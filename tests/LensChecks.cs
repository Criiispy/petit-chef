using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace PetitKitchen {
    partial class Kitchen {
        void CheckLens(){
            Checks.That(session==null && !saved.autoLens && LensHeight==0,"lens must be opt-in for existing profiles");
            var rice=book.Dishes.Single(d=>d.name=="菠萝烩饭");
            var soup=book.Dishes.Single(d=>d.name=="菌菇汤");
            var veg=book.Dishes.Single(d=>d.name=="外婆菜饭");
            Tap("开启自动识菜");Finish();Flush();
            Checks.That(session!=null && Saved.Load(saveFile,book).autoLens,"lens persistence");
            var first=session;
            ReceiveLens(first,rice.id);
            Checks.That(!clock.IsRunning,"auto results should be visible without waiting for expansion");
            Snapshot("lens");
            Checks.That(seenDish==rice && saved.recent.Count==0 && saved.learned.Count==0,"automatic results are read-only");
            Checks.That(Children(pillSlot).OfType<TextBlock>().Any(t=>t.Text=="紫"),"required grade missing");
            var old=pillSlot.Child;
            ReceiveLens(first,rice.id);
            Checks.That(old==pillSlot.Child,"duplicate recognition caused a redraw");
            ReceiveLens(first,soup.id);
            Checks.That(old==pillSlot.Child && !clock.IsRunning,"switching recipes rebuilt the navigation bar");
            Finish();UpdateLayout();
            Checks.That(Children(pillSlot).OfType<TextBlock>().Any(t=>t.Text=="×2"),"repeat ingredients");
            saved.largeText=true;SetTypeScale(Resources,true);
            saved.bag["胡萝卜"]=1;
            ReceiveLens(first,veg.id);Snapshot("lens-large");
            Checks.That(Children(pillSlot).OfType<TextBlock>().Any(t=>t.Text=="缺 3 件"),"automatic result must use manually selected stock");
            foreach(var d in book.Dishes){
                var face=LensCard(d);
                face.Measure(new Size(SmallW,CardHeight));
                face.Arrange(new Rect(0,0,SmallW,CardHeight));
                Checks.That(face.DesiredSize.Height<=CardHeight && face.DesiredSize.Width<=SmallW,"oversize result "+d.name);
            }
            saved.bag.Clear();saved.largeText=false;SetTypeScale(Resources,false);
            ReceiveLens(first,rice.id);Finish();
            Tap("查看做法 · 菠萝烩饭");Finish();
            Checks.That(mode=="browse" && dish==rice && side=="dish" && session==null && saved.recent.Single()==rice.id,"manual open");
            saved.recent.Clear();
            searchBox.Text="奶";ReceiveLens(first,soup.id);
            Checks.That(query=="奶" && dish==rice && seenDish==null,"late recognition interrupted search");
            Switch(Produce);Finish();
            Checks.That(session==null && tab==Produce,"manual item mode must pause");
            Minify();Finish();
            Checks.That(session!=null && first!=session,"resume on fold");
            WindowState=WindowState.Minimized;Pump(50);
            Checks.That(session==null,"minimize should release capture");
            WindowState=WindowState.Normal;Pump(50);
            Checks.That(session!=null,"restore should resume capture");
            ReceiveLens(first,rice.id);
            Checks.That(seenDish==null,"old session should be ignored");
            saved.learned.Add(soup.id);ReceiveLens(session,soup.id);Finish();
            Tap("查看做法 · 菌菇汤");Finish();
            Checks.That(inArchive && dish==soup,"open learned recipe");
            saved.learned.Clear();saved.recent.Clear();Switch(Cards);Minify();Finish();
            ReceiveLens(session,"language");Finish();
            Checks.That(LensHeight>0 && LensError && seenDish==null,"missing OCR");
            Tap("关闭自动识菜");Finish();
            Checks.That(session==null && !saved.autoLens && shell.Height==HomeHeight,"off");
            OpenSettings();Tap("自动识菜");
            Checks.That(saved.autoLens && session==null && AutomationProperties.GetItemStatus(lensSwitch)=="已开启","setting switch");
            Tap("关闭设置");Finish();
            Checks.That(session!=null,"activate after setting");
            Tap("关闭自动识菜");Finish();Flush();
            Checks.That(!Saved.Load(saveFile,book).autoLens,"off not saved");
            Console.WriteLine("PASS opt-in, match card, manual priority, learned recipe, stale events, settings and off");
        }
    }
}
