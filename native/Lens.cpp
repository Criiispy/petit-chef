// Private child of the widget. No arbitrary capture input, file logging or desktop fallback.
#include "DishReader.h"
#include <memory>
#include <cstdio>

using namespace kitchen;

static HWND activeGame(DWORD owner,HWND bound,DWORD& gamePid) {
    auto window=bound && IsWindow(bound)?bound:FindWindowW(nullptr,L"星布谷地");
    if(!window || !IsWindowVisible(window) || IsIconic(window))return nullptr;
    auto front=GetForegroundWindow();
    DWORD pid=0;
    GetWindowThreadProcessId(front,&pid);
    if(front!=window && pid!=owner)return nullptr;
    if(!GetWindowThreadProcessId(window,&pid))return nullptr;
    if(bound==window && pid==gamePid)return window;
    HANDLE proc=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
    if(!proc)return nullptr;
    wchar_t path[2048]{};
    DWORD n=std::size(path);
    bool ok=QueryFullProcessImageNameW(proc,0,path,&n)!=FALSE;
    CloseHandle(proc);
    auto name=wcsrchr(path,L'\\');
    if(!ok || !name || _wcsicmp(name+1,L"PetitPlanet.exe"))return nullptr;
    gamePid=pid;
    return window;
}

static void send(const std::string& status){
    static std::string previous;
    if(previous==status)return;
    std::puts(status.c_str());fflush(stdout);
    previous=status;
}

static bool running() {
    DWORD bytes=0;
    return PeekNamedPipe(GetStdHandle(STD_INPUT_HANDLE),nullptr,0,nullptr,&bytes,nullptr) && !bytes;
}

int main(int argc,char** argv) {
    if(argc!=2 || !running())return 1;
    auto owner=strtoul(argv[1],nullptr,10);
    if(!owner)return 1;
    try {
        init_apartment(apartment_type::multi_threaded);
        SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        if(!GraphicsCaptureSession::IsSupported()){send("unsupported");return 2;}
        std::unique_ptr<GameFrame> capture;
        DishReader reader;
        Pixels pixels;
        HWND bound=nullptr;
        DWORD gamePid=0;
        int failures=0;
        ULONGLONG started=0;
        while(running()){
            HWND game=activeGame(owner,bound,gamePid);
            if(game!=bound){
                capture.reset();reader=DishReader{};bound=game;failures=0;
            }
            if(!game){send("idle");Sleep(120);continue;}
            try{
                if(!capture){
                    capture=std::make_unique<GameFrame>(game,layoutScore);
                    started=GetTickCount64();send("ready");
                }
                auto state=capture->wait()?capture->next(pixels,reader.stable()):GameFrame::Waiting;
                if(state==GameFrame::Fresh){
                    if(!running())break;
                    if(!activeGame(owner,bound,gamePid))continue;
                    failures=0;started=0;
                    capture->cooking(hasMenu(pixels) || detect(pixels)!=Panel::None);
                    auto status=reader.sample(pixels);
                    send(status);
                }else if(state==GameFrame::Changed || state==GameFrame::Small){
                    capture->cooking(false);
                    reader.reset();send(state==GameFrame::Small?"small":"ready");
                    started=state==GameFrame::Small?0:GetTickCount64();
                }else if(started && GetTickCount64()-started>3000){
                    throw hresult_error(E_FAIL);
                }
            }catch(const hresult_error&){
                capture.reset();reader.reset();
                if(++failures>=3){send("blocked");return 4;}
                send("ready");Sleep(550);
            }
        }
        return 0;
    }catch(...){send("unsupported");return 5;}
}
