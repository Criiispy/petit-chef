#pragma once
#include "Title.h"
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Graphics.Imaging.h>
#include <winrt/Windows.Media.Ocr.h>
#include <winrt/Windows.Globalization.h>
#include <winrt/Windows.Security.Cryptography.h>
#include <winrt/Windows.Storage.Streams.h>

namespace kitchen {
using namespace winrt::Windows::Graphics::Imaging;
using winrt::Windows::Media::Ocr::OcrEngine;
using winrt::Windows::Globalization::Language;

inline Panel detect(const Pixels& p) {
    int sea=0,edge=0,beige=0,cream=0;
    for(int i=0;i<18;i++){
        auto a=p.pixel(337+8*i,37);
        if(abs(a[0]-185)<24 && abs(a[1]-192)<24 && abs(a[2]-100)<26)sea++;
        auto side=p.pixel(142,26+3*i);
        if(abs(side[0]-166)<20 && abs(side[1]-167)<20 && abs(side[2]-69)<20)edge++;
        auto b=p.pixel(583+15*i,313);
        if(b[2]>219 && b[1]>205 && b[0]<235 && b[2]-b[0]>13)beige++;
        auto c=p.pixel(580+15*i,210);
        if(c[2]>220 && c[1]>206 && c[2]-c[0]>12)cream++;
    }
    if(beige>=6 && cream>=10)return Panel::Card;
    if(sea>=13 && edge>=11)return Panel::Explore;
    return Panel::None;
}

// The ochre tabs are visible even before the first recipe is selected.
inline bool hasMenu(const Pixels& p){
    int warm=0;
    for(int i=0;i<22;i++){
        auto c=p.pixel(59+21*i,44);
        if(c[2]>155 && c[2]-c[1]>28 && c[1]-c[0]>39)++warm;
    }
    return warm>=12;
}

// Small tolerant fingerprint. Skip animated scenery, proficiency, quantities and tooltips.
struct Fingerprint {
    Panel panel=Panel::None;
    std::array<unsigned char,60*10+13*13*3> samples{};
    Fingerprint()=default;
    Fingerprint(const Pixels& p,Panel kind):panel(kind) {
        bool header=kind==Panel::Explore;
        auto out=samples.begin();
        for(int y=0;y<10;y++)for(int x=0;x<60;x++){
            auto a=p.pixel((header?170:574)+x*(header?5:4),(header?55:227)+y*4);
            *out++=a[1];
        }
        for(int y=-6;y<=6;y++)for(int x=-6;x<=6;x++){
            auto a=p.pixel(header?97+x*4:708+x*5,header?46+y*4:153+y*5);
            for(int j=0;j<3;j++)*out++=a[j];
        }
    }
    bool similar(const Fingerprint& other) const {
        if(panel!=other.panel)return false;
        int changes=0;
        for(size_t i=0;i<samples.size();i++)
            if(abs(samples[i]-other.samples[i])>26 && ++changes>19)return false;
        return true;
    }
};

inline double distance(const Pixels& p,bool header,const Entry& icon,float sc=1,int dx=0,int dy=0){
    const auto& patch=header?p.header:p.card;
    float s=p.v.w/1600.f;
    float zoom=s*sc*(header?60.f:86.f);
    float cx=p.v.x+s*((header?97:708)+dx),cy=p.v.y+s*((header?46:153)+dy);
    int cost=0;
    for(int i=icon.start;i<icon.start+icon.count;++i){
        auto& q=dots[i];
        auto a=patch.at(int(cx+zoom*q.x),int(cy+zoom*q.y));
        cost+=std::min(260,abs(q.r-a[2])+abs(q.g-a[1])+abs(q.b-a[0]));
    }
    return cost/(3.*icon.count);
}
inline double refine(const Pixels& p,bool header,const Entry& icon){
    double cost=1e9;
    for(float sc:{.87f,.94f,1.f,1.07f,1.14f})for(int dy:{-3,0,3})for(int dx:{-2,0,2})
        cost=std::min(cost,distance(p,header,icon,sc,dx,dy));
    return cost;
}

// The compact title matcher and the dish portrait must independently agree.
// Search only one portrait at the scale/offset of the two cooking panels.
inline const Entry* quickMatch(const Pixels& p,Panel kind){
    bool header=kind==Panel::Explore;
    auto title=readTitle(p,header);
    if(!title.entry || title.error>55 || title.runnerUp-title.error<8)return nullptr;
    for(float scale:{1.14f,1.08f,1.20f})for(int y:{3,5,1})for(int x:{0,2,-2,5,-4}){
        if(distance(p,header,*title.entry,scale,x,y)<30)return title.entry;
    }
    return nullptr;
}

// A color band is only a lead. Refine the transform using the title and
// require its own dish portrait before trusting a relocated fast match.
inline int layoutScore(Pixels& p,Panel expected,int step) {
    if(expected==Panel::None){
        auto kind=detect(p);
        if(kind==Panel::None)return hasMenu(p)?1:0;
        return quickMatch(p,kind)?4:2;
    }
    const auto initial=p.v;
    const bool header=expected==Panel::Explore;
    const int xRadius=std::clamp((initial.w+799)/800,2,6);
    const int yRadius=std::clamp((step+1)/2+xRadius,3,12);
    Box fit=initial;
    double best=256;
    int rank=0;
    for(int iy=0;iy<=yRadius*2;iy++)for(int ix=0;ix<=xRadius*2;ix++){
        p.v.y=initial.y+(iy%2?-(iy+1)/2:iy/2);
        p.v.x=initial.x+(ix%2?-(ix+1)/2:ix/2);
        if(detect(p)!=expected)continue;
        auto title=readTitle(p,header);
        if(!title.entry || title.error>=best || title.runnerUp-title.error<8)continue;
        if(title.error<=55 && quickMatch(p,expected))return 4;
        if(title.error<85){rank=3;best=title.error;fit=p.v;}
    }
    p.v=fit;
    return rank;
}

class DishReader {
    OcrEngine engine{nullptr};
    Fingerprint last,pending;
    std::string result="ready";
    int misses=0;
    struct Known { Fingerprint frame; std::string id; };
    std::array<Known,16> recent{};
    size_t cursor=0;
    using Candidate=std::pair<double,const Entry*>;
    Candidate compare(const Pixels& p,bool header) {
        ++comparisons;
        std::array<Candidate,std::size(dishes)> best;
        int k=0;
        for(auto& d:dishes)best[k++]={distance(p,header,d),&d};
        // Only refine the best few, not 45 alignments of every dish.
        constexpr int finalists=8;
        std::partial_sort(best.begin(),best.begin()+finalists,best.end());
        for(int j=0;j<finalists;j++){
            auto& current=best[j];
            current.first=refine(p,header,*current.second);
        }
        std::sort(best.begin(),best.begin()+finalists);
        return best[0].first<38 && best[1].first>best[0].first*1.16 ? best[0]:Candidate{100,nullptr};
    }
    std::wstring read(std::vector<uint8_t> const& data,int w,int h){
        ++reads;
        auto buf=winrt::Windows::Security::Cryptography::CryptographicBuffer::CreateFromByteArray(data);
        auto bitmap=SoftwareBitmap::CreateCopyFromBuffer(buf,BitmapPixelFormat::Bgra8,w,h,BitmapAlphaMode::Ignore);
        auto o=engine.RecognizeAsync(bitmap).get();
        std::wstring text;
        for(auto c:o.Text())if(c>=0x3400 && c<=0x9fff)text+=c;
        return text;
    }
    std::string identify(const Pixels& p,Panel kind) {
        bool header=kind==Panel::Explore;
        auto& patch=header?p.header:p.card;
        auto v=p.v;
        Box place=header ? Box{162,52,353,44} : Box{570,222,275,52};
        int w=place.w*2,h=place.h*2;
        std::vector<uint8_t> data(w*h*4,255);
        int ink=0,x0=w,x1=0,y0=h,y1=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            auto pt=patch.at(v.x+((2*place.x+x)*v.w/3200),v.y+((2*place.y+y)*v.h/1800));
            int val=header?255-int(pt[2]):(pt[2]+2*pt[1]+pt[0])/4;
            int gray=std::clamp((val-(header?37:117))*5,0,255);
            if(gray<100){
                ++ink;x0=std::min(x0,x);x1=std::max(x1,x);y0=std::min(y0,y);y1=std::max(y1,y);
            }
            for(int k=0;k<3;k++)data[(y*w+x)*4+k]=(uint8_t)gray;
        }
        if(ink<w*h/95 || ink>w*h/2 || y1-y0<12 || x1-x0<22)return "ready";
        if(!engine)engine=OcrEngine::TryCreateFromLanguage(Language(L"zh-Hans"));
        if(!engine)return "language";
        auto exact=[](const std::wstring& plain)->const Entry*{
            for(auto& d:dishes)if(d.name==plain)return &d;
            return nullptr;
        };
        auto plain=read(data,w,h);
        auto match=exact(plain);
        // A known name only needs its own icon checked. Search the catalogue on doubt.
        auto confirm=[&](const Entry& known)->std::string {
            if(distance(p,header,known)<28 || refine(p,header,known)<32)return known.id;
            auto candidate=compare(p,header).second;
            return !candidate || candidate==&known ? known.id:"uncertain";
        };
        if(match)return confirm(*match);

        // Retry difficult small glyphs at a normalized height with clean margins.
        for(int px:{42,60}){
            double factor=(1+y1-y0)/(double)px;
            int rows=px+26,cols=26+int((1+x1-x0)/factor);
            if(cols>1500)continue;
            std::vector<uint8_t> padded(cols*rows*4,255);
            for(int y=13;y<rows-13;y++)for(int x=13;x<cols-13;x++){
                double u=v.x+(place.x+(x0+(x-13+.5)*factor)*.5)*v.w/1600.-.5;
                double z=v.y+(place.y+(y0+(y-13+.5)*factor)*.5)*v.h/900.-.5;
                int i=int(u),j=int(z);
                auto tone=[&](int xx,int yy){auto a=patch.at(xx,yy);return header?255-int(a[2]):int(a[1]);};
                double g=(1-(z-j))*((1-(u-i))*tone(i,j)+(u-i)*tone(i+1,j))
                        +(z-j)*((1-(u-i))*tone(i,j+1)+(u-i)*tone(i+1,j+1));
                int gray=std::clamp(int(header?(g-19)*3.1:(g-90)*2.35),0,255);
                for(int k=0;k<3;k++)padded[(y*cols+x)*4+k]=(uint8_t)gray;
            }
            auto alt=read(padded,cols,rows);
            match=exact(alt);
            if(match)return confirm(*match);
            if(alt.size()>plain.size())plain=alt;
        }
        if(plain.size()<2)return "uncertain";
        auto candidate=compare(p,header).second;
        if(candidate){
            int present=0;
            size_t at=0;
            for(wchar_t c:plain){
                auto pos=candidate->name.find(c,at);
                if(pos!=std::wstring_view::npos){present++;at=pos+1;}
            }
            if(present>=2 && 2*present>=int(candidate->name.size()))return candidate->id;
        }
        return "uncertain";
    }
public:
    int reads=0,comparisons=0,lookups=0,quick=0,hits=0;
    bool settling=false;
    Panel stable() const{
        return !settling && !misses && result[0]=='d'?last.panel:Panel::None;
    }
    void reset(){
        last={};pending={};misses=0;settling=false;result="ready";
    }
    std::string sample(const Pixels& p) {
        Panel kind=detect(p);
        if(kind==Panel::None){
            pending={};settling=false;
            if(!hasMenu(p) || ++misses>=5)reset();
            return result;
        }
        misses=0;
        Fingerprint current(p,kind);
        if(current.similar(last)){pending={};settling=false;return result;}
        if(!settling || !current.similar(pending)){
            // Cache only confirmed positive matches, scoped to this capture.
            for(const auto& known:recent)if(current.similar(known.frame)){
                last=current;settling=false;++hits;
                return result=known.id;
            }
            ++lookups;
            auto fast=quickMatch(p,kind);
            if(!fast){
                // Let incomplete animation frames pass before invoking Windows OCR.
                pending=current;settling=true;
                return result;
            }
            ++quick;result=fast->id;
        }else{
            try {result=identify(p,kind);}
            catch(const hresult_error&){engine=nullptr;result="uncertain";}
        }
        settling=false;last=current;
        if(!result.empty() && result[0]=='d'){
            recent[cursor]={current,result};
            cursor=(cursor+1)%recent.size();
        }
        return result;
    }
};
}
