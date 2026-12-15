using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Resources;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Build only. Embed a small, indexed PNG for each original. No codecs or files needed at run time.
static class Pack {
    static byte[] Png(string file, int side, bool launcher = false) {
        var frame = BitmapFrame.Create(new Uri(Path.GetFullPath(file)), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        double ratio = Math.Min(1.0, (double)side / Math.Max(frame.PixelWidth, frame.PixelHeight));
        int w = (int)Math.Round(frame.PixelWidth * ratio), h = (int)Math.Round(frame.PixelHeight * ratio);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var g = visual.RenderOpen()) {
            var rect = new Rect(0, 0, w, h);
            if (launcher) {
                if (w != side || h != side) throw new InvalidDataException("Square launcher source required");
                g.DrawRoundedRectangle(new ImageBrush(frame), null, rect, side*.24, side*.24);
            } else g.DrawImage(frame, rect);
        }
        var result = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        using(var ms = new MemoryStream()) {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(result));
            png.Save(ms);
            return ms.ToArray();
        }
    }
    // The Windows shell chooses the closest native frame for the current DPI.
    // Keep the 128px frame for the WPF window, including the isolated portable build.
    static byte[] Launcher() {
        int[] sizes = {16,20,24,32,40,48,64,96,128,256};
        var frames = sizes.Select(s => Png("src/kitchen.png", s, true)).ToArray();
        using (var w = new BinaryWriter(File.Create(".work/kitchen.ico"))) {
            w.Write((ushort)0);
            w.Write((ushort)1);
            w.Write((ushort)sizes.Length);
            int offset = 6 + 16*sizes.Length;
            for (int i=0; i<sizes.Length; i++) {
                byte side = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                w.Write(new byte[]{side,side,0,0,1,0,32,0});
                w.Write(frames[i].Length);
                w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var png in frames) w.Write(png);
        }
        return frames[Array.IndexOf(sizes,128)];
    }
    // Small glyph templates from the widget's own typeface. Only the characters
    // in recipe names are needed. Keep their aspect ratios and antialiased edges.
    static void WriteLetters(StreamWriter table,Dictionary<string,object>[] rows){
        var face=new GlyphTypeface(new Uri(Path.GetFullPath("data/fonts/bold.ttf")));
        var chars=rows.SelectMany(row=>(string)row["name"]).Distinct().OrderBy(c=>c).ToArray();
        table.WriteLine("alignas(16) constexpr unsigned char letters[][256]={");
        foreach(char c in chars){
            var outline=face.GetGlyphOutline(face.CharacterToGlyphMap[c],32,32);
            var box=outline.Bounds;
            double s=15.25/Math.Max(box.Width,box.Height);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.PushTransform(new MatrixTransform(s,0,0,s,8-(box.X+box.Width*.5)*s,8-(box.Y+box.Height*.5)*s));
                dc.DrawGeometry(Brushes.White,new Pen(Brushes.White,.65),outline);
                dc.Pop();
            }
            var bmp=new RenderTargetBitmap(16,16,96,96,PixelFormats.Pbgra32);
            bmp.Render(visual);
            var rgba=new byte[1024];bmp.CopyPixels(rgba,64,0);
            table.WriteLine("{"+String.Join(",",Enumerable.Range(0,256).Select(i=>rgba[i*4+3]))+"},");
        }
        table.WriteLine("};\nconstexpr unsigned short spelling[][8]={");
        foreach(var row in rows){
            string name=(string)row["name"];
            if(name.Length>8 || name.Length<1)throw new InvalidDataException("Dish title length");
            table.WriteLine("{"+String.Join(",",name.Select(c=>Array.IndexOf(chars,c)))+"},");
        }
        table.WriteLine("};");
    }
    // Bake sparse opaque samples from the same artwork as the manual catalogue.
    // The recognition worker never needs a decoder, screenshots or a second database.
    static void LensTable() {
        var rows=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(File.ReadAllText("data/recipes.json"));
        var entries=new StringBuilder();
        int index=0;
        using(var table=new StreamWriter(".work/lens.inl",false,new UTF8Encoding(false))){
            table.WriteLine("constexpr Dot dots[]={");
            foreach(var row in rows){
                string id=(string)row["id"], name=(string)row["name"];
                if(!Regex.IsMatch(id,@"\Ad[0-9]+\z") || !Regex.IsMatch(name,@"\A[\u3400-\u9fff]+\z"))
                    throw new InvalidDataException("Unexpected dish key or name");
                var frame=BitmapFrame.Create(new Uri(Path.GetFullPath("data/icons/"+row["icon"])),BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                var image=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
                int w=image.PixelWidth,h=image.PixelHeight,side=Math.Max(w,h),step=Math.Max(1,side/15);
                var pixels=new byte[4*w*h];image.CopyPixels(pixels,4*w,0);
                int start=index;
                for(int y=6;y<h-5;y+=step)for(int x=6;x<w-5;x+=step){
                    int p=(y*w+x)*4;
                    if(pixels[p+3]<235)continue;
                    table.WriteLine("{{{0},{1},{2},{3},{4},{5}}},",2*x-w,2*y-h,2*side,pixels[p],pixels[p+1],pixels[p+2]);
                    index++;
                }
                if(index-start<16)throw new InvalidDataException("Insufficient icon samples for "+id);
                entries.AppendFormat("{{L\"{0}\",\"{1}\",{2},{3}}},\n",name,id,start,index-start);
            }
            table.WriteLine("};\nconstexpr Entry dishes[]={");
            table.Write(entries);table.WriteLine("};");
            WriteLetters(table,rows);
        }
    }
    [STAThread] static void Main() {
        LensTable();
        var files = Directory.GetFiles("data/icons").Where(s=>!Path.GetFileName(s).StartsWith("icons_tool-"))
            .Concat(Directory.GetFiles("data/cookware","starcove-*.webp")).OrderBy(s=>s).ToArray();
        using (var writer = new ResourceWriter(".work/Art.resources")) {
            writer.AddResource("kitchen.png", Launcher());
            foreach (string file in files) {
                string name = Path.GetFileName(file);
                writer.AddResource(name, Png(file, name.StartsWith("dishes_") || name.StartsWith("starcove-") ? 116 : 92));
            }
        }
        Console.WriteLine("Packed {0} icons", files.Length);
    }
}
