// Optional integration test with private local game frames. Never ship the inputs.
// Run .work\LensReplay.exe from the folder containing the five PNGs named below.
#include "../native/DishReader.h"
#include <gdiplus.h>
#include <thread>
#include <cstdio>
#pragma comment(lib,"gdiplus.lib")
#pragma comment(lib,"gdi32.lib")
using namespace kitchen;
struct Scene {int image, x,y,w,h; bool cover; Box placement{};};
const Scene trials[]={
 {0,90,110,1280,720,false},{0,785,385,1280,720,true},{0,200,250,960,540,true},
 {0,60,60,1600,900,false},{0,140,70,1440,900,true},{0,65,85,1680,720,false},
 {1,90,270,1024,576,false},{1,125,90,1280,720,true},
 {2,410,175,1280,720,false},{2,135,230,960,540,true},
 {3,280,310,1280,720,false},{4,140,100,1280,720,false},
 {0,75,90,1440,900,false,{41,23,1216,684}},
 {1,77,91,1400,900,true,{87,134,1088,612}},
 {0,50,50,1400,900,false,{98,76,1176,662}},
 {5,0,0,1843,1152,false,{0,0,1843,1152}},
 {5,15,60,1440,900,true,{0,0,1440,900}}
};
const wchar_t *inputs[]={L"card.png",L"detail.png",L"soup.png",L"no-selection.png",L"outside.png"};
Gdiplus::Bitmap *pictures[6]{};
HWND win{},cover{};
int current=0;
HANDLE ready=CreateEventW(nullptr,TRUE,FALSE,nullptr);
LRESULT CALLBACK display(HWND h,UINT m,WPARAM wp,LPARAM lp) {
 if(m==WM_ERASEBKGND)return 1;
 if(m==WM_PAINT){
  PAINTSTRUCT p{};auto dc=BeginPaint(h,&p);RECT r{};GetClientRect(h,&r);
  auto back=CreateCompatibleDC(dc); auto im=CreateCompatibleBitmap(dc,r.right,r.bottom);auto orig=SelectObject(back,im);
  {Gdiplus::Graphics g(back);g.Clear(Gdiplus::Color(255,0,0,0));
   if(h==win){
    auto v=trials[current].placement;
    if(!v.w)v=view(r.right,r.bottom);
    g.SetInterpolationMode(Gdiplus::InterpolationModeBilinear);
    g.DrawImage(pictures[trials[current].image],v.x,v.y,v.w,v.h);
    // 试验中不显示账号信息
    Gdiplus::SolidBrush brush(Gdiplus::Color(255,0,0,0));
    g.FillRectangle(&brush,v.x+v.w*80/100,v.y+v.h*95/100,v.w/5+1,v.h/20+1);
   }else{g.Clear(Gdiplus::Color(255,42,53,71));}
  }
  BitBlt(dc,0,0,r.right,r.bottom,back,0,0,SRCCOPY);SelectObject(back,orig);DeleteObject(im);DeleteDC(back);
  EndPaint(h,&p);return 0;
 }
 if(m==WM_APP+5){
  current=(int)wp;auto c=trials[current];
  SetWindowPos(win,HWND_BOTTOM,c.x,c.y,c.w,c.h,SWP_NOACTIVATE|SWP_SHOWWINDOW);
  InvalidateRect(win,nullptr,FALSE);UpdateWindow(win);
  if(c.cover){
   auto v=view(c.w,c.h);int x=c.image==1?100:560,y=c.image==1?37:175;
   SetWindowPos(cover,HWND_BOTTOM,c.x+v.x+x*v.w/1600,c.y+v.y+y*v.h/900,382,200,SWP_NOACTIVATE|SWP_SHOWWINDOW);
   SetWindowPos(win,HWND_BOTTOM,0,0,0,0,SWP_NOACTIVATE|SWP_NOMOVE|SWP_NOSIZE);
  }else ShowWindow(cover,SW_HIDE);
  return 0;
 }
 if(m==WM_APP+6){InvalidateRect(h,nullptr,FALSE);UpdateWindow(h);return 0;}
 if(m==WM_CLOSE){DestroyWindow(cover);DestroyWindow(h);PostQuitMessage(0);return 0;}
 return DefWindowProcW(h,m,wp,lp);
}
void replay(){
 SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
 WNDCLASSW klass{};klass.lpszClassName=L"KitchenReplayLab";klass.hInstance=GetModuleHandleW(nullptr);klass.lpfnWndProc=display;
 RegisterClassW(&klass);
 auto create=[&](wchar_t const* n){return CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,klass.lpszClassName,n,WS_POPUP,0,0,640,360,nullptr,nullptr,klass.hInstance,nullptr);};
 win=create(L"星布小厨 仅回放自有截图");cover=create(L"遮挡测试");
 SendMessageW(win,WM_APP+5,0,0);SetEvent(ready);
 MSG m{};
 while(GetMessageW(&m,0,0,0)>0){TranslateMessage(&m);DispatchMessageW(&m);}
}

static double cpuMs(){
    FILETIME start{},exit{},kernel{},user{};
    GetProcessTimes(GetCurrentProcess(),&start,&exit,&kernel,&user);
    auto ticks=[](FILETIME t){return (t.dwHighDateTime*4294967296.0+t.dwLowDateTime)/10000.;};
    return ticks(kernel)+ticks(user);
}
int wmain(int argc,wchar_t** argv){
    init_apartment(apartment_type::multi_threaded);
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    ULONG_PTR token{};Gdiplus::GdiplusStartupInput si;
    Gdiplus::GdiplusStartup(&token,&si,nullptr);
    for(int i=0;i<5;i++){
        pictures[i]=new Gdiplus::Bitmap(inputs[i]);
        if(pictures[i]->GetLastStatus()!=Gdiplus::Ok)return 2;
    }
    if(argc>1){
        pictures[5]=new Gdiplus::Bitmap(argv[1]);
        if(pictures[5]->GetLastStatus()!=Gdiplus::Ok)return 2;
    }
    std::thread present(replay);WaitForSingleObject(ready,5000);
    int errors=0;
    try {
        GameFrame capture(win,layoutScore);
        DishReader reader;
        Pixels pixels;
        Pixels rice,soup;
        for(int i=0;i<(int)std::size(trials);i++){
            auto t=trials[i];
            if(!pictures[t.image])continue;
            SendMessageW(win,WM_APP+5,i,0);
            reader.reset();
            std::string status;
            int count=0;
            auto reads=reader.reads;
            double firstUs=0;
            std::string first;
            for(int tries=0;tries<28 && count<5;++tries){
                SendMessageW(win,WM_APP+6,0,0);
                if(!capture.wait())continue;
                auto st=capture.next(pixels);
                if(st!=GameFrame::Fresh)continue;
                int wanted=t.placement.w?t.placement.w:view(t.w,t.h).w;
                if(abs(pixels.v.w-wanted)>wanted/35)continue;
                if(++count<=2)continue; // drain surfaces from the previous window position
                auto start=std::chrono::steady_clock::now();
                status=reader.sample(pixels);
                if(count==3){
                    firstUs=std::chrono::duration<double,std::micro>(std::chrono::steady_clock::now()-start).count();
                    first=status;
                }
            }
            std::string expected=t.image==5?"d558":t.image==2?"d581":t.image<2?"d2446":"ready";
            bool ok=status==expected && count==5 && reader.reads==reads && first==expected;
            errors+=!ok;
            printf("%s %d %dx%d cover=%d first=%s final=%s OCR=%d first-us=%.1f\n",ok?"PASS":"FAIL",i+1,t.w,t.h,t.cover,first.c_str(),status.c_str(),reader.reads-reads,firstUs);
            fflush(stdout);
            if(!ok)continue;
            if(i==0)rice=pixels;
            if(i==8)soup=pixels;
            int n=reader.reads,k=reader.comparisons;
            for(int j=0;j<100;++j)reader.sample(pixels);
            if(n!=reader.reads || k!=reader.comparisons)++errors;
            if(i==3){
                auto cpu=cpuMs();auto start=GetTickCount64();
                int fresh=0;
                for(int j=0;j<42;j++){
                    SendMessageW(win,WM_APP+6,0,0);
                    if(capture.wait() && capture.next(pixels,reader.stable())==GameFrame::Unchanged)++fresh;
                }
                double elapsed=double(GetTickCount64()-start);
                printf("steady frames=%d wall=%.0f ms cpu=%.1f ms (includes replay rendering) OCR=%d searches=%d\n",
                    fresh,elapsed,cpuMs()-cpu,reader.reads-n,reader.comparisons-k);
                if(fresh<5 || n!=reader.reads || k!=reader.comparisons)++errors;
            }
        }
        if(rice.v.w && soup.v.w){
            DishReader switcher;
            if(switcher.sample(rice)!="d2446" || switcher.sample(soup)!="d581" ||
               switcher.sample(rice)!="d2446" || switcher.hits!=1 || switcher.quick!=2)++errors;
            // A title and a different dish's icon must not pass the fast path.
            auto mixed=rice;
            int split=210*rice.v.h/900-rice.card.rect.y;
            std::copy_n(soup.card.bytes.begin(),split*rice.card.rect.w*4,mixed.card.bytes.begin());
            if(quickMatch(mixed,Panel::Card)!=nullptr)++errors;
            DishReader conflict;
            if(conflict.sample(mixed)!="ready" || !conflict.settling)++errors;
            if(conflict.sample(mixed)!="uncertain" || !conflict.reads)++errors;
        }
        printf("lookups=%d quick=%d cached=%d OCR=%d searches=%d errors=%d\n",reader.lookups,reader.quick,reader.hits,reader.reads,reader.comparisons,errors);
    } catch(hresult_error const& e){
        printf("WinRT %08x %s\n",(unsigned)e.code().value,to_string(e.message()).c_str());++errors;
    } catch(...){ ++errors; }
    PostMessageW(win,WM_CLOSE,0,0);present.join();
    for(auto* p:pictures)delete p;
    Gdiplus::GdiplusShutdown(token);
    return errors;
}
