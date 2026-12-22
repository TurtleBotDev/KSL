using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Desk
    {
        static readonly Regex Tokens = new Regex(@"//[^\n]*|""[^""\n]*""|'[^'\n]*'|\b(?:const|let|export|from|import|async|function|await|return|if|else|while|for|true|false|class|new|throw|interface|type)\b|\b(?:vessel|controls|terminal|ui|wait|autopilot|time|console)\b|\b\d[\d_.]*\b");

        void RefreshHighlight()
        {
            if (cached==doc.Text) return;
            cached=doc.Text;
            gutter=string.Join("\n",Enumerable.Range(1,cached.Count(c => c=='\n')+1));
            // Never interpret authored rich text as GUI markup.
            highlighted=Tokens.Replace(cached.Replace('<','‹').Replace('>','›'),m =>
            {
                char c=m.Value[0];
                string color=c=='/' ? "788eac" : (c=='"'||c=='\'') ? "80dcb1" :
                    char.IsDigit(c) ? "ffbf86" : "vessel controls terminal ui wait autopilot time console".Split(' ').Contains(m.Value)
                    ? "82c6ff" : "c7a2ff";
                return "<color=#"+color+">"+m.Value+"</color>";
            });
        }
        void Editor()
        {
            float x=side+1, w=width-x-1, y=51;
            Box(new Rect(x,y,w,34),Panel);
            if (folder!=null)
            {
                string path=Path.GetFileName(folder)+"  /  "+Projects.Relative(folder,doc.FilePath);
                Label(new Rect(x+14,y,w-110,34),path+(doc.Dirty ? "  *" : ""),Blue,console);
                if (Button(new Rect(width-83,y+4,72,25),"Reload",Sub)) {doc.Open(doc.FilePath);banner="";GUI.FocusControl("");}
            }
            y+=35;
            if (doc.Conflict && folder!=null)
            {
                Label(new Rect(x+12,y,w-140,30),"File changed on disk.",Orange);
                if (Button(new Rect(width-115,y+2,102,25),"Overwrite",Orange)) Save(true);
                y+=32;
            }
            else if (banner!="")
            {
                Label(new Rect(x+12,y,w-64,30),banner,Orange);
                if (Button(new Rect(width-45,y+2,35,25),"X")) banner="";
                y+=32;
            }
            else if (folder!=null && Path.GetFileName(folder)=="assent" && !owner.Busy)
            {
                Label(new Rect(x+12,y,w-20,26),Narrow?"Play fires one stage after 3 s. Use liquid engines.":"Play starts a 3 s countdown and fires one stage. Use a liquid rocket on the pad.",Orange,small);
                y+=26;
            }
            else if (folder!=null && Path.GetFileName(folder)=="grassHopper" && !owner.Busy)
            {
                Label(new Rect(x+12,y,w-20,26),Narrow?"3 s launch • Level 3 VAB only":"Launches after 3 s. May fire one stage. Needs the stock level 3 VAB.",Orange,small);
                y+=26;
            }
            if (folder==null) {Label(new Rect(x+20,y+20,w-50,40),"Load a program or create one.",Sub);return;}
            RefreshHighlight();
            var extent=code.CalcSize(new GUIContent(doc.Text+" "));
            float h=split-y-4;
            var area=new Rect(0,0,Mathf.Max(w-20,extent.x+90),Mathf.Max(h-20,extent.y+42));
            codeScroll=GUI.BeginScrollView(new Rect(x,y,w,h),codeScroll,area);
            if(lines) Label(new Rect(0,9,Narrow?33:42,area.height-9),gutter,Sub,number);
            if(lines) Box(new Rect(Narrow?39:51,0,1,area.height),Bar);
            float inset=lines?(Narrow?47:64):12;
            var r=new Rect(inset,9,area.width-inset-1,area.height-9);
            bool focus=GUI.GetNameOfFocusedControl()=="source";
            GUI.SetNextControlName("source");
            var old=GUI.contentColor;
            GUI.contentColor=focus || !syntax ? Ink : Color.clear;
            doc.Text=GUI.TextArea(r,doc.Text,code);
            GUI.contentColor=old;
            if (!focus && syntax) Label(r,highlighted,Ink,colorCode);
            GUI.EndScrollView();
        }
        void Terminal()
        {
            float x=side+1, w=width-x-1;
            Box(new Rect(x,split,w,1),Edge);
            Label(new Rect(x+14,split+1,122,29),"TERMINAL",Mint,small);
            if (Button(new Rect(width-72,split+4,60,22),"Clear",Sub,Panel)) owner.Log.Clear();
            string messages=string.Join("\n",owner.Log);
            var style=new GUIStyle(console){alignment=TextAnchor.UpperLeft,wordWrap=true};
            float ch=style.CalcHeight(new GUIContent(messages),w-45)+8;
            if (messages!=lastLog) {logScroll.y=ch;lastLog=messages;}
            logScroll=GUI.BeginScrollView(new Rect(x+12,split+32,w-16,height-split-94),logScroll,new Rect(0,0,w-45,ch));
            Label(new Rect(0,0,w-45,ch),messages,Sub,style);
            GUI.EndScrollView();
            Box(new Rect(x+10,height-58,w-20,27),Panel);
            Label(new Rect(x+17,height-58,18,27),owner.Current?.Input==true ? "?" : ">",Mint,console);
            command=Field(new Rect(x+35,height-56,w-47,23),"terminal",command);
            if (focusTerminal) { GUI.FocusControl("terminal");focusTerminal=false; }
        }
    }
}
