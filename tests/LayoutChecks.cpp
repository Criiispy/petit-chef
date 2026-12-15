// Offline layout regression. Run from the repo with local game images; none are embedded.
#include "../native/DishReader.h"
#include <gdiplus.h>
#include <cstdio>
#pragma comment(lib,"gdiplus.lib")

using namespace kitchen;
using Gdiplus::Bitmap;
struct Trial {int width,height,x,y,w,h;};
static const Trial layouts[]={
    {1280,720,0,0,1280,720}, {1920,1200,0,0,1920,1080},
    {1920,1200,0,60,1920,1080}, {1680,720,200,0,1280,720},
    {1440,900,0,45,1440,810}, {1024,768,0,96,1024,576},
    {1920,1280,80,172,1600,900}, {2560,1080,217,19,1792,1008},
    {1600,900,89,42,1352,760}, {3440,1440,516,100,2048,1152},
    {2560,720,640,0,1280,720}, {3840,2160,171,226,3148,1771},
    {1200,800,91,112,960,540}, {1366,768,73,48,1200,675}
};

static bool inspect(Bitmap& image,const char *expected,bool requireSearch){
    const int w=image.GetWidth(),h=image.GetHeight();
    Gdiplus::BitmapData data{};
    Gdiplus::Rect rect(0,0,w,h);
    if(image.LockBits(&rect,Gdiplus::ImageLockModeRead,PixelFormat32bppARGB,&data)!=Gdiplus::Ok)return false;
    Box bounds={0,0,w,h};
    auto read=[&](Pixels& pixels,Box v){
        pixels.v=v;
        auto crop=[&](Patch& patch,Box logical){
            const auto r=clipped(localRect(v,logical),bounds);
            patch.rect=r;
            patch.bytes.resize(r.w*r.h*4);
            for(int i=0;i<r.h;i++)
                memcpy(&patch.bytes[i*r.w*4],(uint8_t*)data.Scan0+(r.y+i)*data.Stride+4*r.x,4*r.w);
        };
        crop(pixels.card,{544,85,329,253});
        crop(pixels.header,{45,1,490,111});
    };
    auto base=view(w,h);
    base.x=base.y=0;
    Pixels p;
    read(p,base);
    int step=std::max(2,base.h/180);
    ScanRows rows{bounds,step,(h*2/3+step-1)/step,(const uint8_t*)data.Scan0,size_t(step*data.Stride)};
    const auto found=rows.find();
    int rank=0;
    Pixels next;
    if(found.panel!=Panel::None){
        read(next,found.canvas);
        rank=layoutScore(next,found.panel,step);
        if(rank>layoutScore(p,Panel::None,0))std::swap(p,next);
    }
    image.UnlockBits(&data);
    DishReader reader;
    auto id=reader.sample(p);
    bool ok=(id==expected && (!requireSearch || rank==4) && reader.reads==0);
    if(!ok || !requireSearch)
        printf("%s %dx%d expected=%s got=%s hint=%d x%d y%d scale=%d rank=%d\n",
            ok?"PASS":"FAIL",w,h,expected,id.c_str(),(int)found.panel,
            found.canvas.x,found.canvas.y,found.canvas.w,rank);
    return ok;
}

int wmain(int argc,wchar_t** argv){
    init_apartment();
    ULONG_PTR token=0;
    Gdiplus::GdiplusStartupInput start;
    if(Gdiplus::GdiplusStartup(&token,&start,nullptr)!=Gdiplus::Ok)return 2;
    int errors=0,cases=0;
    struct Input {const wchar_t* path; const char* id;};
    const Input inputs[]={
        {L".work/window-ocr-lab/card.png","d2446"}, {L".work/window-ocr-lab/detail.png","d2446"},
        {L".work/window-ocr-lab/soup.png","d581"},
        {L".work/window-ocr-lab/outside.png","ready"}, {L".work/window-ocr-lab/no-selection.png","ready"}
    };
    for(auto in:inputs){
        Bitmap src(in.path);
        if(!src.GetWidth()){printf("Private fixture missing\n");return 2;}
        for(auto t:layouts){
            Bitmap image(t.width,t.height,PixelFormat32bppARGB);
            {
                Gdiplus::Graphics g(&image);
                g.Clear(Gdiplus::Color(255,11,13,17));
                g.SetInterpolationMode(Gdiplus::InterpolationModeBilinear);
                g.DrawImage(&src,t.x,t.y,t.w,t.h);
            }
            ++cases;
            if(!inspect(image,in.id,*in.id=='d')){++errors;printf("  input %dx%d at %d,%d\n",t.w,t.h,t.x,t.y);}
        }
    }
    if(argc>1){
        Bitmap img(argv[1]);
        ++cases;
        if(!inspect(img,"d558",true))++errors;
    }
    Gdiplus::GdiplusShutdown(token);
    printf("Layout checks=%d failures=%d\n",cases,errors);
    return errors?1:0;
}
