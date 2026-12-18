using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Snow {
internal static class Contact {
    const int Vertices=12, Stride=(4+2*Vertices)*2;
    static readonly Dictionary<int,Dictionary<string,byte[]>> Maps=new Dictionary<int,Dictionary<string,byte[]>>();
    static readonly Dictionary<int,Dictionary<string,byte[]>> Parts=new Dictionary<int,Dictionary<string,byte[]>>();
    static byte[] Get(int skin,string anim){
        Dictionary<string,byte[]> clips;
        if(!Maps.TryGetValue(skin,out clips)){
            clips=File.ReadAllLines(Path.Combine(Assets.Folder(skin),"touch.tsv"))
                      .Select(s=>s.Split('\t')).ToDictionary(a=>a[0],a=>Convert.FromBase64String(a[1]));
            var regions=File.ReadAllLines(Path.Combine(Assets.Folder(skin),"parts.tsv"))
                .Select(s=>s.Split('\t')).ToDictionary(a=>a[0],a=>Convert.FromBase64String(a[1]));
            if(clips.Keys.Any(k=>!regions.ContainsKey(k)))throw new InvalidDataException("parts.tsv");
            Parts.Add(skin,regions);
            Maps.Add(skin,clips);
        }
        return clips[anim];
    }
    internal static int Count(int skin,string anim){
        var b=Get(skin,anim);
        if(b.Length%Stride!=0)throw new InvalidDataException("touch.tsv: "+anim);
        return b.Length/Stride;
    }
    // Use the last *displayed* frame at mouse-down. Dragging discards the result.
    public static string Hit(int skin,string anim,int frame,double x,double y){
        var b=Get(skin,anim);
        int o=Math.Max(0,frame)*Stride;
        double px=x*8192,py=y*8192;
        int part=Engine.Pick(frame,(float)x,(float)y);
        var roles=Parts[skin][anim];
        if(part>=0&&part<roles.Length){
            switch(roles[part]){
                case 1:return "battle";
                case 2:return "affinity";
                case 3:return "main";
                case 4:return "touch_head";
                case 5:return "touch_1";
                case 6:case 7:
                    // Some hairpins and earpieces share a mesh with the hair.
                    // Project onto the current brow axis to follow head tilt.
                    if(o+Stride>b.Length)return "touch_head";
                    double left=BitConverter.ToInt16(b,o+8),top=BitConverter.ToInt16(b,o+10);
                    double dx=BitConverter.ToInt16(b,o+24)-left,dy=BitConverter.ToInt16(b,o+26)-top;
                    double d=dx*dx+dy*dy;
                    if(d<1)return "touch_head";
                    double u=((px-left)*dx+(py-top)*dy)/d,v=((py-top)*dx-(px-left)*dy)/d;
                    bool ornament=roles[part]==6?u<.14&&v<-.11&&v>-.65:v>-.86;
                    return ornament?"affinity":"touch_head";
            }
        }
        if(o+Stride<=b.Length&&px>=BitConverter.ToInt16(b,o)&&py>=BitConverter.ToInt16(b,o+2)
             &&px<BitConverter.ToInt16(b,o+4)&&py<BitConverter.ToInt16(b,o+6)){
            bool inside=false;
            for(int i=0,j=Vertices-1;i<Vertices;j=i++){
                int u=o+8+4*i,v=o+8+4*j;
                int ay=BitConverter.ToInt16(b,u+2),by=BitConverter.ToInt16(b,v+2);
                if((ay>py)==(by>py))continue;
                int ax=BitConverter.ToInt16(b,u),bx=BitConverter.ToInt16(b,v);
                if(px<ax+(py-ay)*(bx-ax)/(by-ay))inside=!inside;
            }
            return inside?"touch_2":"touch_head";
        }
        return Assets.Looks[skin].Actor==0&&y>.84?"main":"touch_1";
    }
}
}
