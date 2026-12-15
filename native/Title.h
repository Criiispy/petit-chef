#pragma once
#include "GameFrame.h"
#include <array>
#include <string_view>
#include <emmintrin.h>

namespace kitchen {
struct Dot {
    float x,y; int b,g,r;
    constexpr Dot(int dx,int dy,int span,int B,int G,int R):
        x(dx/float(span)),y(dy/float(span)),b(B),g(G),r(R){}
};
struct Entry { std::wstring_view name; const char* id; int start,count; };
#include "lens.inl"
static_assert(std::size(spelling)==std::size(dishes));

struct TitleMatch {
    const Entry* entry=nullptr;
    double error=255,runnerUp=255;
};

// Match an entire title against a closed vocabulary. Template and samples use
// grayscale coverage, so a slight difference in font weight or DPI is tolerable.
inline TitleMatch readTitle(const Pixels& p,bool header){
    const auto& area=header?p.header:p.card;
    int centerY=header?71:248;
    int x0=header?164:571,x1=header?454:845;
    auto v=p.v;
    int first=x1,last=x0;
    for(int y=centerY-14;y<=centerY+14;y+=2){
        int row=v.y+y*v.h/900;
        for(int x=x0;x<x1;x+=2){
            auto pt=area.at(v.x+x*v.w/1600,row);
            if(header?pt[2]>211:pt[1]<134){
                first=std::min(first,x);
                last=std::max(last,x);
            }
        }
    }
    int span=last-first+1;
    int count=(span+16)/33;
    if(count<1 || count>8 || abs(count*33-span)>10)return {};
    if(header?abs(first-174)>6:abs(first+last-1417)>9)return {};

    // A glyph occupies about 33.3 logical pixels in a 1600x900 viewport.
    // Integrate 2x2 samples per cell. 16-byte rows allow SSE2 on all x64 PCs.
    alignas(16) unsigned char observed[8][256];
    int cols[8*32],rows[32];
    const double start=header?172.7:708.4-count*100./6;
    for(int x=0;x<count*32;x++)
        cols[x]=v.x+int((start+(x+.5)*100./96)*v.w/1600.);
    for(int y=0;y<32;y++)
        rows[y]=v.y+int((centerY+(y+.5-16)*100./96)*v.h/900.);
    for(int i=0;i<count;++i){
        for(int y=0;y<32;y+=2)for(int x=0;x<32;x+=2){
            int col=i*32+x;
            auto ink=[&](int dx,int dy){
                auto a=area.at(cols[col+dx],rows[y+dy]);
                return std::clamp(header?(a[2]-116)*2:(214-a[1])*2,0,255);
            };
            observed[i][y*8+x/2]=(unsigned char)((ink(0,0)+ink(1,0)+ink(0,1)+ink(1,1))/4);
        }
    }
    TitleMatch best;
    for(size_t i=0;i<std::size(dishes);i++){
        if(dishes[i].name.size()!=size_t(count))continue;
        auto sum=_mm_setzero_si128();
        for(int j=0;j<count;j++){
            auto src=reinterpret_cast<const __m128i*>(observed[j]);
            auto ref=reinterpret_cast<const __m128i*>(letters[spelling[i][j]]);
            for(int k=0;k<16;k++)
                sum=_mm_add_epi64(sum,_mm_sad_epu8(_mm_load_si128(src+k),_mm_load_si128(ref+k)));
        }
        int score=_mm_cvtsi128_si32(_mm_add_epi64(sum,_mm_srli_si128(sum,8)));
        double delta=score/(256.*count);
        if(delta<best.error)best={&dishes[i],delta,best.error};
        else if(delta<best.runnerUp)best.runnerUp=delta;
    }
    return best;
}
}
