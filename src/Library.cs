using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Desk
    {
        internal void SetSelection(string path,bool load)
        {
            if(doc.Dirty && (load || path==folder)) throw new Exception("Save or reload your edits first.");
            string name=Path.GetFileName(path);
            owner.SetLoaded(name,load);
            Scan();
            if(load) Select(path);
            settings=false;
            owner.Write((load?"Loaded ":"Unloaded ")+name);
        }
        void Library(float top,float bottom)
        {
            int loaded=programs.Count(p=>tree.Contains(p));
            float total=64+programs.Length*34+(tree.Count-loaded)*26+(loaded==0 ? 26:0)+(loaded==programs.Length?26:0);
            float w=side-20;
            treeScroll=GUI.BeginScrollView(new Rect(1,top,side-1,Mathf.Max(22,bottom-top)),treeScroll,new Rect(0,0,w,total));
            float y=0;
            string path=null, action=null;
            bool load=false;
            for(int pass=0;pass<2;pass++)
            {
                bool onboard=pass==0;
                int count=onboard?loaded:programs.Length-loaded;
                Label(new Rect(12,y,w-12,31),(onboard?"LOADED   ":"LIBRARY   ")+count,onboard?Mint:Sub,small);
                y+=32;
                if(count==0)
                {
                    Label(new Rect(12,y,w-12,22),onboard?"No programs loaded":"All loaded",Sub,normal);
                    y+=26;
                }
                foreach(var dir in programs)
                {
                    if(tree.Contains(dir)!=onboard) continue;
                    string name=Path.GetFileName(dir);
                    if(onboard)
                    {
                        if(Button(new Rect(6,y,w-73,29),"  "+name,name==owner.RunningName?Mint:Ink,dir==folder?Edge:Panel,small)) path=dir;
                    }
                    else Label(new Rect(12,y,w-75,29),name,Ink,small);
                    if(Button(new Rect(w-64,y,61,27),onboard?"Unload":"Load",onboard?Sub:Mint))
                    { action=dir; load=!onboard; }
                    y+=34;
                    if(!onboard) continue;
                    foreach(var file in tree)
                    {
                        if(!file.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.Ordinal)) continue;
                        if(Button(new Rect(9,y,w-10,24),"   "+Projects.Relative(dir,file),
                            file==doc.FilePath?Blue:Sub,file==doc.FilePath?Bar:Panel,console)) path=file;
                        y+=26;
                    }
                }
            }
            GUI.EndScrollView();
            if(action!=null) SetSelection(action,load);
            else if(path!=null) { Select(path); settings=false; }
        }
    }
}
