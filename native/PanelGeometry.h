#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>

namespace kitchen {
struct Box {
    int x,y,w,h;
    bool operator==(const Box&) const = default;
    bool contains(Box r) const {
        return r.x>=x && r.y>=y && r.x+r.w<=x+w && r.y+r.h<=y+h;
    }
};
enum class Panel { None, Card, Explore };

// One logical unit is 1/900 of the UI's reference height. The transform
// describes the UI, not the monitor; its origin may lie outside the client.
inline Box view(int w,int h) {
    int a=std::min(w,(h*16+4)/9), b=std::min(h,(w*9+8)/16);
    return {(w-a)/2,(h-b)/2,a,b};
}

inline Box localRect(Box v,Box r) {
    return {v.x+r.x*v.w/1600,v.y+r.y*v.h/900,
            (r.w*v.w+1599)/1600,(r.h*v.h+899)/900};
}
inline Box clipped(Box r,Box bounds){
    int x=std::clamp(r.x,bounds.x,bounds.x+bounds.w-1);
    int y=std::clamp(r.y,bounds.y,bounds.y+bounds.h-1);
    return {x,y,std::max(1,std::min(r.x+r.w,bounds.x+bounds.w)-x),
                std::max(1,std::min(r.y+r.h,bounds.y+bounds.h)-y)};
}

struct Landmark {
    Panel panel=Panel::None;
    Box canvas{};
    double quality=0;
};

// A sparse set of BGRA rows. A card has a cream band just above a centered
// dark title. The exploration ribbon has white type above a solid teal edge.
// The text and its background provide independent scale and position cues.
struct ScanRows {
    Box client;
    int step,rows;
    const uint8_t* data;
    size_t pitch;
    const uint8_t* at(int x,int line) const {return data+line*pitch+4*x;}
    static int band(const uint8_t* c){
        int b=c[0],g=c[1],r=c[2];
        if(r>216 && g>204 && b>170 && r-b>9 && r-b<55)return 1;
        if(r>37 && r<142 && g>133 && g<224 && g-r>58 && abs(g-b)<26)return 2;
        return 0;
    }
    static bool ink(const uint8_t* c,bool white){
        int b=c[0],g=c[1],r=c[2];
        return white ? r>203 && g>201 && b>174 : g<139 && r>42 && r<162 && r>=g && g>=b;
    }

    void candidate(Landmark& best,int a,int b,int line,bool white) const {
        double scale=(b-a)/(white?554.:294.);
        int lo=a+int(scale*(white?153:7)), hi=a+int(scale*(white?461:293));
        int first=-1,last=-1,left=hi,right=lo,points=0;
        int direction=white?-1:1;
        for(int j=line+direction;j>=0 && j<rows && abs(j-line)*step<=scale*68;j+=direction){
            int l=hi,r=lo,n=0;
            for(int x=lo;x<hi;x++)if(ink(at(x,j),white)){
                if(!n++)l=x;
                r=x;
            }
            if(n<2){
                if(first>=0)break;
                if(abs(j-line)*step>scale*(white?18:29))return;
                continue;
            }
            if(first<0)first=j;
            last=j;
            left=std::min(left,l);right=std::max(right,r);
            points+=n;
        }
        if(first<0)return;
        if(white){
            // A safe area can extend the ribbon to the left of its icon.
            double measured=(b-left)/380.;
            if(measured<scale*.74 || measured>scale*1.08)return;
            scale=measured;
        }
        double height=(1+abs(last-first))*step/scale;
        if(height<19 || height>43 || scale<.4)return;
        double width=(right-left+1)/scale;
        int count=int(std::round(width/33.333));
        if(count<2 || count>8 || abs(width-count*33.333)>11)return;
        double cx=(left+right+1)*.5;
        double err=white?0:abs((cx-a)/scale-150);
        if(err>9 || points*step<scale*scale*count*85)return;
        double q=100-abs(height-30)-abs(width+2-count*33.333)-2*err;
        if(q<=best.quality)return;
        double cy=(first+last)*.5*step+.5;
        double origin=white ? left-scale*174 : cx-scale*708.4;
        int x=client.x+int(std::round(origin)),y=client.y+int(std::round(cy-scale*(white?71:248)));
        Box v{x,y,int(std::round(1600*scale)),int(std::round(900*scale))};
        if(!client.contains(localRect(v,white?Box{58,8,408,88}:Box{570,96,278,180})))return;
        best={white?Panel::Explore:Panel::Card,v,q};
    }

    Landmark find() const {
        Landmark best{};
        const int sample=std::max(1,step/2);
        int unit=std::min(client.w*9/16,client.h);
        for(int line=0;line<rows;line++){
            int a=0,k=0;
            for(int x=0;x<client.w+sample;x+=sample){
                int next=x<client.w?band(at(x,line)):0;
                if(next==k)continue;
                int span=x-a;
                if((k==1 && span>=unit/7 && span<=unit*2/3) ||
                   (k==2 && span>=unit/4 && span<=unit*5/4)){
                    int b=std::min(x,client.w);
                    while(a>0 && band(at(a-1,line))==k)a--;
                    while(b>a && band(at(b-1,line))!=k)b--;
                    candidate(best,a,b,line,k==2);
                }
                a=x;k=next;
            }
        }
        return best;
    }
};
}
