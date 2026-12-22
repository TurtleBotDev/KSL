using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Desk
    {
        // Save dimensions in pixels, render in logical units. Clamp temporarily when
        // the display changes so the original preferred scale survives a small screen.
        const float MinWidth = 560, MinHeight = 340, MinZoom = .6f;
        const float DefaultOpacity = .8f;
        bool Narrow => width < 900;
        float preferred = 1, scale = 1, saveAt;
        bool compact, maximized, resizing, layoutDirty;
        Vector2 mini = new Vector2(95,90), initialPointer, initialSize;
        static string LayoutFile => Path.Combine(Computer.Data,"layout.txt");
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static float Read(string s)
        {
            float n=float.Parse(s,Invariant);
            if (float.IsNaN(n) || float.IsInfinity(n)) throw new FormatException();
            return n;
        }
        void LoadLayout()
        {
            bounds = new Rect(Mathf.Max(8,(Screen.width-1080)/2),Mathf.Max(8,(Screen.height-720)/2),1080,720);
            try
            {
                if (!File.Exists(LayoutFile)) return;
                var p = File.ReadAllText(LayoutFile).Split(',');
                if(p.Length!=6 && p.Length!=11) return;
                var rect=new Rect(Read(p[0]),Read(p[1]),Read(p[2]),Read(p[3]));
                preferred=Mathf.Clamp(Read(p[4]),MinZoom,2f);
                maximized=p[5]=="1";
                bounds=rect;
                if(p.Length==11)
                {
                    opacity=Mathf.Clamp(Mathf.Round(Read(p[6])*100)/100,.25f,1);
                    lines=p[7]=="1";
                    syntax=p[8]=="1";
                    mini=new Vector2(Read(p[9]),Read(p[10]));
                }
            }
            catch (Exception e) { Debug.LogWarning("[KSL] Ignoring invalid layout: "+e.Message); }
        }
        void LayoutChanged() { layoutDirty=true; saveAt=Time.unscaledTime+.35f; }
        void FlushLayout(bool force=false)
        {
            if (!layoutDirty || (!force && Time.unscaledTime<saveAt)) return;
            layoutDirty=false;
            try
            {
                File.WriteAllText(LayoutFile,string.Format(Invariant,"{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",
                    bounds.x,bounds.y,bounds.width,bounds.height,preferred,maximized?1:0,opacity,lines?1:0,syntax?1:0,mini.x,mini.y));
            }
            catch (Exception e) { banner="Cannot save layout. "+e.Message; }
        }
        float MaxScale => Mathf.Min(2f,(Screen.width-16)/MinWidth,(Screen.height-16)/MinHeight);
        Rect CalculateLayout()
        {
            scale=Mathf.Max(.1f,Mathf.Min(preferred,MaxScale));
            float w=Screen.width/scale, h=Screen.height/scale;
            float pad=8/scale;
            var size=compact ? new Vector2(310,Mathf.Clamp(PanelHeight(MiniItems)+99,178,h-2*pad))
                             : bounds.size/scale;
            if (!compact && maximized) return new Rect(pad,pad,w-2*pad,h-2*pad);
            if (!compact)
            {
                size.x=Mathf.Clamp(size.x,MinWidth,w-2*pad);
                size.y=Mathf.Clamp(size.y,MinHeight,h-2*pad);
            }
            var position=(compact ? mini : bounds.position)/scale;
            return new Rect(Mathf.Clamp(position.x,pad,w-pad-size.x),Mathf.Clamp(position.y,pad,h-pad-size.y),size.x,size.y);
        }
        internal void Zoom(float value)
        {
            preferred=Mathf.Clamp(Mathf.Round(value*10)/10,MinZoom,Mathf.Max(MinZoom,MaxScale));
            LayoutChanged();
        }
        internal void SetCompact(bool state)
        {
            panelScroll=Vector2.zero;
            compact=state;
            Unlock();
        }
        void LayoutControls()
        {
            if (!Narrow) ZoomButtons(side+199,10,29);
            if (Button(new Rect(width-(Narrow?312:347),10,Narrow?64:76,29),"Widget",Canvas,Mint))
            {
                GUI.FocusControl(""); SetCompact(true);
            }
            if (Button(new Rect(width-(Narrow?244:266),10,Narrow?62:67,29),maximized ? "Restore" : "Max"))
            {
                maximized=!maximized; LayoutChanged();
            }
            var e=Event.current;
            if (e.type==EventType.ScrollWheel && e.control)
            {
                Zoom(scale-.1f*Mathf.Sign(e.delta.y)); e.Use();
            }
        }
        void ZoomButtons(float x,float y,float h)
        {
            if (Button(new Rect(x,y,28,h),"-")) Zoom(scale-.1f);
            if (Button(new Rect(x+30,y,54,h),Mathf.RoundToInt(scale*100)+"%",Blue)) Zoom(1);
            if (Button(new Rect(x+86,y,28,h),"+")) Zoom(scale+.1f);
        }

        void ResizeGrip()
        {
            if (maximized) return;
            var r=new Rect(width-24,height-24,24,24);
            var active=r.Contains(Event.current.mousePosition);
            for(int i=0;i<3;i++)
                for (int j=0;j<=i;j++)
                    Box(new Rect(width-7-j*5,height-17+i*5,3,3),active || resizing ? Mint : Sub);
            int id=GUIUtility.GetControlID(79232,FocusType.Passive);
            var e=Event.current;
            if (e.type==EventType.MouseDown && active && e.button==0)
            {
                GUIUtility.hotControl=id;
                resizing=true;
                var actual=CalculateLayout();
                bounds.position=actual.position*scale;
                initialPointer=Input.mousePosition;
                initialSize=actual.size*scale;
                e.Use();
            }
            if (!resizing) return;
            if (e.type==EventType.MouseDrag)
            {
                Vector2 delta=(Vector2)Input.mousePosition-initialPointer;
                bounds.width=Mathf.Clamp(initialSize.x+delta.x,MinWidth*scale,Screen.width-bounds.x-8);
                bounds.height=Mathf.Clamp(initialSize.y-delta.y,MinHeight*scale,Screen.height-bounds.y-8);
                LayoutChanged(); e.Use();
            }
            if (e.rawType==EventType.MouseUp || !Input.GetMouseButton(0))
            {
                resizing=false;
                GUIUtility.hotControl=0;
            }
        }
        List<Instrument> MiniItems => owner.Current?.Widgets ?? owner.CompletedPanel;
        GUIStyle readout, smallReadout, caption;
        static float RowHeight(Instrument x) => x.IsButton?34:x.IsSection?29:25;
        static float PanelHeight(List<Instrument> items)
        {
            float total=0;
            if(items!=null) foreach(var x in items) total+=RowHeight(x);
            return total;
        }
        static Color MetricColor(string tone)
        {
            switch(tone)
            {
                case "accent": return Mint;
                case "info": return Blue;
                case "warning": return Orange;
                case "danger": return Red;
                default: return Ink;
            }
        }
        void DrawInstruments(List<Instrument> items,Rect area,bool slim)
        {
            if(readout==null)
            {
                readout=TextStyle(mono,15,TextAnchor.MiddleRight,true);
                smallReadout=TextStyle(mono,12,TextAnchor.MiddleRight,true);
                caption=TextStyle(small.font,12,TextAnchor.MiddleLeft);
            }
            float total=PanelHeight(items);
            float w=area.width-(total>area.height?18:0);
            panelScroll=GUI.BeginScrollView(area,panelScroll,new Rect(0,0,w,total));
            float y=0;
            for(int i=0;i<items.Count;i++)
            {
                var item=items[i];
                var row=new Rect(0,y,w,RowHeight(item));
                y+=row.height;
                if(item.IsSection)
                {
                    Box(new Rect(0,row.y+4,w,1),Edge);
                    Label(new Rect(6,row.y+3,w-12,26),item.Value,Mint,small);
                }
                else if(item.IsButton)
                {
                    if(Button(new Rect(4,row.y+2,w-8,row.height-5),item.Value,Orange)) owner.Click=i;
                }
                else if(item.Reading!=null)
                {
                    var style=slim?smallReadout:readout;
                    float right=Mathf.Clamp(style.CalcSize(new GUIContent(item.Reading)).x+2,w*.30f,w*.64f);
                    Label(new Rect(6,row.y,w-right-14,row.height),item.Title,Sub,slim?caption:normal);
                    Label(new Rect(w-right-6,row.y,right,row.height),item.Reading,MetricColor(item.Tone),style);
                }
                else Label(new Rect(6,row.y,w-12,row.height),item.Value,Ink,console);
            }
            GUI.EndScrollView();
        }
        void DrawMini()
        {
            Backdrop();
            Box(new Rect(1,1,width-2,38),Panel);
            Box(new Rect(1,39,width-2,height-40),Canvas);
            Label(new Rect(12,1,55,38),"KSL",Mint,title);
            Label(new Rect(57,1,width-142,38),owner.RunningName ?? owner.CompletedName ?? "Flight computer",Ink);
            if (Button(new Rect(width-78,6,70,27),"Editor",Blue))
            { GUI.FocusControl(""); SetCompact(false); }
            var items=MiniItems;
            if(items!=null && items.Count>0)
                DrawInstruments(items,new Rect(8,44,width-16,height-98),false);
            else Label(new Rect(12,48,width-24,70),owner.vessel!=null ? owner.CraftName : "Build mode",Sub);
            Box(new Rect(1,height-47,width-2,46),Panel);
            bool finished=owner.CompletedPanel!=null && !owner.Busy;
            Label(new Rect(13,height-46,width-125,44),(finished?"Final":owner.status)+"   "+owner.SimTime.ToString("0.0")+" s",finished?Blue:Mint,console);
            if (owner.Busy && Button(new Rect(width-107,height-39,96,30),"Stop   F8",Canvas,Red)) owner.StopComputer();
            if (finished && Button(new Rect(width-87,height-39,76,30),"Dismiss",Sub))
            { owner.CompletedPanel=null; owner.CompletedName=null; }
            GUI.DragWindow(new Rect(0,0,width-82,38));
        }
    }
}
