#pragma once
#define NOMINMAX
#include <windows.h>
#include <dwmapi.h>
#include <d3d11.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Metadata.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <algorithm>
#include <chrono>
#include <memory>
#include <vector>
#include "PanelGeometry.h"
#pragma comment(lib,"windowsapp.lib")
#pragma comment(lib,"user32.lib")
#pragma comment(lib,"dwmapi.lib")
#pragma comment(lib,"d3d11.lib")

namespace kitchen {
using namespace winrt;
using namespace winrt::Windows::Graphics;
using namespace winrt::Windows::Graphics::Capture;
using namespace winrt::Windows::Graphics::DirectX;
using namespace winrt::Windows::Graphics::DirectX::Direct3D11;
constexpr auto captureFmt=DirectXPixelFormat::B8G8R8A8UIntNormalized;


// WGC can include the non-client frame. Use physical client coordinates, never desktop-relative ROIs.
inline Box content(HWND window,SizeInt32 size) {
    RECT outer{},client{};
    POINT origin{};
    if(SUCCEEDED(DwmGetWindowAttribute(window,DWMWA_EXTENDED_FRAME_BOUNDS,&outer,sizeof outer)) &&
       GetClientRect(window,&client) && ClientToScreen(window,&origin) &&
       abs(outer.right-outer.left-size.Width)<=2 && abs(outer.bottom-outer.top-size.Height)<=2) {
        int left=origin.x-outer.left,top=origin.y-outer.top;
        if(left>=0 && top>=0 && client.right>0 && client.bottom>0 &&
           left+client.right<=size.Width && top+client.bottom<=size.Height){
            return {left,top,client.right,client.bottom};
        }
    }
    return {0,0,size.Width,size.Height};
}

struct Patch {
    Box rect{};
    std::vector<uint8_t> bytes;
    const uint8_t* at(int x,int y) const {
        int col=std::clamp(x-rect.x,0,rect.w-1),row=std::clamp(y-rect.y,0,rect.h-1);
        return bytes.data()+4*(col+row*rect.w);
    }
};
struct Pixels {
    Box v{};
    Patch card,header;
    const uint8_t* pixel(int x,int y) const {
        return (x<540?header:card).at(v.x+x*v.w/1600,v.y+y*v.h/900);
    }
};

class GameFrame {
    HWND window;
    int (*score)(Pixels&,Panel,int);
    Box client{};
    Pixels alternate;
    ULONGLONG nextSearch=0;
    com_ptr<ID3D11Texture2D> scanTexture;
    int scanWidth=0,scanHeight=0;
    com_ptr<ID3D11Device> gpu;
    com_ptr<ID3D11DeviceContext> context;
    com_ptr<ID3D11Texture2D> staging;
    IDirect3DDevice device{nullptr};
    GraphicsCaptureItem item{nullptr};
    Direct3D11CaptureFramePool pool{nullptr};
    GraphicsCaptureSession session{nullptr};
    std::shared_ptr<winrt::handle> arrived;
    winrt::event_token subscription{};
    bool rateControl=false;
    int interval=0;
    ULONGLONG nextLayout=0,quietAfter=0;
    void setInterval(int ms){
        if(ms==interval)return;
        interval=ms;
        if(rateControl){
            try {session.MinUpdateInterval(std::chrono::milliseconds(ms));}
            catch(const hresult_error&){rateControl=false;}
        }
    }
    SizeInt32 size{};
    int width=0,height=0;
    void allocate(int w,int h) {
        if(staging && w<=width && h<=height)return;
        D3D11_TEXTURE2D_DESC desc{};
        desc.Width=width=w; desc.Height=height=h;
        desc.MipLevels=desc.ArraySize=desc.SampleDesc.Count=1;
        desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.Usage=D3D11_USAGE_STAGING;desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        staging=nullptr;
        check_hresult(gpu->CreateTexture2D(&desc,nullptr,staging.put()));
    }
    Landmark search(ID3D11Texture2D* tex,int step){
        // One thin row per step, including the upper part of letterboxed
        // windows. Never copy the whole frame to system memory.
        const int rows=(client.h*2/3+step-1)/step;
        if(!scanTexture || scanWidth!=client.w || scanHeight!=rows){
            D3D11_TEXTURE2D_DESC desc{};
            desc.Width=scanWidth=client.w;desc.Height=scanHeight=rows;
            desc.MipLevels=desc.ArraySize=desc.SampleDesc.Count=1;
            desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
            desc.Usage=D3D11_USAGE_STAGING;desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
            scanTexture=nullptr;
            check_hresult(gpu->CreateTexture2D(&desc,nullptr,scanTexture.put()));
        }
        for(int i=0;i<rows;i++){
            UINT y=client.y+i*step;
            D3D11_BOX row{(UINT)client.x,y,0,(UINT)(client.x+client.w),y+1,1};
            context->CopySubresourceRegion(scanTexture.get(),0,0,i,0,tex,0,&row);
        }
        D3D11_MAPPED_SUBRESOURCE map{};
        check_hresult(context->Map(scanTexture.get(),0,D3D11_MAP_READ,0,&map));
        ScanRows samples{client,step,rows,static_cast<const uint8_t*>(map.pData),map.RowPitch};
        auto found=samples.find();
        context->Unmap(scanTexture.get(),0);
        return found;
    }
public:
    GameFrame(HWND target,int (*layoutScore)(Pixels&,Panel,int)):window(target),score(layoutScore) {
        auto make=get_activation_factory<GraphicsCaptureItem,IGraphicsCaptureItemInterop>();
        check_hresult(make->CreateForWindow(window,guid_of<GraphicsCaptureItem>(),put_abi(item)));
        check_hresult(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            nullptr,0,D3D11_SDK_VERSION,gpu.put(),nullptr,context.put()));
        auto surface=gpu.as<IDXGIDevice>(); com_ptr<::IInspectable> inspect;
        check_hresult(CreateDirect3D11DeviceFromDXGIDevice(surface.get(),inspect.put()));
        device=inspect.as<IDirect3DDevice>();
        size=item.Size();
        pool=Direct3D11CaptureFramePool::CreateFreeThreaded(device,captureFmt,2,size);
        session=pool.CreateCaptureSession(item);
        using winrt::Windows::Foundation::Metadata::ApiInformation;
        constexpr auto api=L"Windows.Graphics.Capture.GraphicsCaptureSession";
        if(ApiInformation::IsPropertyPresent(api,L"IsCursorCaptureEnabled"))session.IsCursorCaptureEnabled(false);
        rateControl=ApiInformation::IsPropertyPresent(api,L"MinUpdateInterval");
        setInterval(8);
        // FrameArrived may outlive unsubscription. The callback owns the signal,
        // never a pointer to this object or to the UI.
        arrived=std::make_shared<winrt::handle>(CreateEventW(nullptr,FALSE,FALSE,nullptr));
        if(!*arrived)throw_last_error();
        subscription=pool.FrameArrived([signal=arrived](auto const&,auto const&) noexcept{
            SetEvent(signal->get());
        });
        session.StartCapture();
    }
    ~GameFrame() noexcept {
        try {pool.FrameArrived(subscription);} catch(...) {}
        try { session.Close();pool.Close(); } catch(...) {}
    }
    void cooking(bool on){
        if(on)quietAfter=GetTickCount64()+2400;
        setInterval(on?8:125);
    }
    bool wait(){
        if(interval==125 && !rateControl)Sleep(105);
        return WaitForSingleObject(arrived->get(),145)==WAIT_OBJECT_0;
    }
    enum Result { Fresh, Waiting, Changed, Small, Unchanged };
    Result next(Pixels& pixels,Panel stable=Panel::None){
        auto frame=pool.TryGetNextFrame();
        if(!frame)return Waiting;
        if(auto newer=pool.TryGetNextFrame()){ frame.Close();frame=std::move(newer); }
        auto now=frame.ContentSize();
        if(now.Width<=0 || now.Height<=0)return Changed;
        if(size.Width!=now.Width || size.Height!=now.Height){
            frame.Close(); size=now;nextLayout=0;
            pool.Recreate(device,captureFmt,2,size);
            return Changed;
        }
        const auto tick=GetTickCount64();
        auto v=pixels.v;
        if(!client.w || !v.w || tick>=nextLayout){
            auto current=content(window,size);
            if(current!=client || !v.w){
                stable=Panel::None;
                client=current;
                v=view(client.w,client.h);
                v.x=client.x;v.y=client.y;
                nextSearch=0;
            }
            nextLayout=tick+250;
        }
        if(client.w<800 || client.h<450){pixels.v={};return Small;}
        auto patch=[&](int x,int y,int w,int h){
            return localRect(v,{x,y,w,h});
        };
        auto access=frame.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>();
        com_ptr<ID3D11Texture2D> tex;
        check_hresult(access->GetInterface(IID_PPV_ARGS(tex.put())));
        auto copy=[&](Box r,int offset) {
            D3D11_BOX region{(UINT)r.x,(UINT)r.y,0,(UINT)(r.x+r.w),(UINT)(r.y+r.h),1};
            context->CopySubresourceRegion(staging.get(),0,0,offset,0,tex.get(),0,&region);
        };
        D3D11_MAPPED_SUBRESOURCE mapped{};
        if(stable!=Panel::None && staging && !pixels.card.bytes.empty()){
            // A stationary selection only needs a few scanlines. Compare to
            // the last full sample, never to an accumulating chain of deltas.
            bool head=stable==Panel::Explore;
            auto& old=head?pixels.header:pixels.card;
            auto title=patch(head?166:571,head?62:238,274,1);
            auto portrait=patch(head?81:680,head?46:154,head?34:56,1);
            Box strips[]={title,title,portrait};
            strips[1].y+=16*v.h/900;
            bool contained=true;
            for(auto& r:strips){r.h=1;contained=contained && old.rect.contains(r);}
            if(contained){
                for(int i=0;i<3;i++)copy(strips[i],i);
                check_hresult(context->Map(staging.get(),0,D3D11_MAP_READ,0,&mapped));
                int differences=0;
                for(int i=0;i<3;i++){
                    const auto& r=strips[i];
                    auto prev=old.at(r.x,r.y);
                    auto row=static_cast<const uint8_t*>(mapped.pData)+i*mapped.RowPitch;
                    for(int x=0;x<r.w;++x)
                        if(abs(prev[4*x+1]-row[4*x+1])>16 && ++differences>=4)break;
                    if(differences>=4)break;
                }
                context->Unmap(staging.get(),0);
                if(differences<4){
                    if(tick>=quietAfter)setInterval(30);
                    return Unchanged;
                }
            }
        }
        auto panels=[&](Pixels& out,Box canvas){
            auto a=clipped(localRect(canvas,{544,85,329,253}),client);
            auto b=clipped(localRect(canvas,{45,1,490,111}),client);
            allocate(std::max(a.w,b.w),a.h+b.h);
            copy(a,0);copy(b,a.h);
            out.v=canvas;out.card.rect=a;out.header.rect=b;
            for(auto* p:{&out.card,&out.header})p->bytes.resize(p->rect.w*p->rect.h*4);
            check_hresult(context->Map(staging.get(),0,D3D11_MAP_READ,0,&mapped));
            auto row=static_cast<const uint8_t*>(mapped.pData);
            for(auto* p:{&out.card,&out.header}){
                for(int y=0;y<p->rect.h;++y,row+=mapped.RowPitch)
                    memcpy(p->bytes.data()+4*y*p->rect.w,row,4*p->rect.w);
            }
            context->Unmap(staging.get(),0);
        };
        panels(pixels,v);
        // Reacquire only when the cheap path fails. Do not keep a desktop
        // screenshot, or rescan a known layout on each animation frame.
        if(tick>=nextSearch || stable!=Panel::None){
            const int initial=score(pixels,Panel::None,0);
            if(initial<4){
                nextSearch=tick+95;
                const int step=std::max(2,std::min(client.h,client.w*9/16)/180);
                auto hint=search(tex.get(),step);
                if(hint.panel!=Panel::None){
                    panels(alternate,hint.canvas);
                    if(score(alternate,hint.panel,step)>initial)
                        std::swap(pixels,alternate);
                }
            }
        }
        frame.Close();
        return Fresh;
    }
};
}
