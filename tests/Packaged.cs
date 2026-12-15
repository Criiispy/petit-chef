using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

// Load the extracted release itself, with a fresh profile outside the distribution.
public sealed class Packaged:MarshalByRefObject {
    static IEnumerable<DependencyObject> Children(DependencyObject parent){
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);
            yield return child;
            foreach(var nested in Children(child))yield return nested;
        }
    }
    static void Tap(Window window,string name){
        window.UpdateLayout();
        var button=Children(window).OfType<Button>().First(b=>b.IsVisible && AutomationProperties.GetName(b)==name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
        window.GetType().GetMethod("Finish",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(window,null);
        window.UpdateLayout();
    }
    [STAThread] static int Main(string[] args){
        // A separate domain has no host entry assembly, so pack:// resolves against the release.
        var domain=AppDomain.CreateDomain("Isolated kitchen");
        var test=(Packaged)domain.CreateInstanceAndUnwrap(typeof(Packaged).Assembly.FullName,typeof(Packaged).FullName);
        return test.Run(args);
    }
    public int Run(string[] args){
        try{
            string path=Path.GetFullPath(args[0]),profile=Path.GetFullPath(args[1]);
            Directory.SetCurrentDirectory(Path.GetDirectoryName(path));
            if(File.Exists(profile) || Directory.GetFileSystemEntries(".").Length!=1)
                throw new Exception("The portable test needs a new profile and only the EXE.");
            var assembly=Assembly.LoadFrom(path);
            Application.ResourceAssembly=assembly;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var book=Activator.CreateInstance(assembly.GetType("PetitKitchen.Book",true));
            var window=(Window)Activator.CreateInstance(assembly.GetType("PetitKitchen.Kitchen",true),book,profile);
            window.Opacity=0;window.ShowActivated=false;window.ShowInTaskbar=false;
            window.Show();window.UpdateLayout();
            var launcher = window.Icon as System.Windows.Media.Imaging.BitmapSource;
            if(launcher==null || launcher.PixelWidth!=128 || launcher.PixelHeight!=128)
                throw new Exception("Missing embedded launcher icon");
            GlyphTypeface face;
            if(!new Typeface(window.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal)
                .TryGetGlyphTypeface(out face) || face.FontUri.Scheme!="pack")throw new Exception("Font did not load");
            Tap(window,"按成品找菜谱");
            Tap(window,"设置");
            Tap(window,"关于小厨");
            Tap(window,"完整来源与许可");
            Tap(window,"查看链接与许可原文");
            if(!Children(window).OfType<TextBox>().Any(t=>t.Text.Contains("SIL OPEN FONT LICENSE")))
                throw new Exception("No embedded license");
            Tap(window,"关闭设置");
            Tap(window,"食材");
            if(!Children(window).OfType<TextBlock>().Any(t=>t.Text=="草莓"))
                throw new Exception("Missing ingredient list");
            if(Directory.Exists(Path.Combine(Path.GetDirectoryName(profile),"Lens")))
                throw new Exception("Manual mode installed the optional capture helper");
            var lens=assembly.GetType("PetitKitchen.LensSession",true);
            var install=lens.GetMethod("OpenVerified",BindingFlags.NonPublic|BindingFlags.Static);
            string helper;
            using(var held=(FileStream)install.Invoke(null,new object[]{Path.GetDirectoryName(profile)})){
                helper=held.Name;
                bool protectedImage=false;
                try{using(File.Open(helper,FileMode.Open,FileAccess.Write,FileShare.ReadWrite)){}}
                catch(IOException){protectedImage=true;}
                if(!protectedImage)throw new Exception("Verified worker must remain read-only until started");
                // No owner argument, so the helper exits before opening any capture session.
                using(var proc=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(helper){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                })){
                    if(!proc.WaitForExit(5000) || proc.ExitCode!=1)
                        throw new Exception("Could not start the verified helper with capture disabled");
                }
            }
            if(!File.Exists(helper) || Path.GetFileName(helper)!="KitchenLens.exe")
                throw new Exception("Missing embedded recognition worker");
            // A damaged or replaced binary must never be executed.
            File.AppendAllText(helper,"corrupt");
            bool rejected=false;
            try{install.Invoke(null,new object[]{Path.GetDirectoryName(profile)});}
            catch(TargetInvocationException e){rejected=e.InnerException is InvalidDataException;}
            if(!rejected)throw new Exception("Worker integrity check failed");
            Console.WriteLine("PASS no worker in manual mode, embedded helper and integrity verification");
            window.Close();app.Shutdown();
            if(!File.Exists(profile) || Directory.GetFileSystemEntries(".").Length!=1)
                throw new Exception("Data was not saved to the separate test profile");
            Console.WriteLine("PASS extracted EXE alone, fresh profile, font, artwork, cookbook, ingredients and offline credits");
            return 0;
        }catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
