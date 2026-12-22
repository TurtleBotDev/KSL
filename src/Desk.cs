using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace KSL
{
    internal sealed partial class Desk : MonoBehaviour
    {
        const string LockName = "KSL.editor";
        static Desk instance;
        Computer owner;
        readonly Document doc = new Document();
        string[] programs=Array.Empty<string>();
        internal static bool IsOpen => instance!=null && instance.visible && instance.owner!=null;
        internal static void Hide()
        {
            if(instance==null) return;
            instance.visible=false;
            instance.Unlock();
        }
        readonly List<string> tree = new List<string>();
        string folder, command = "", draft = "", banner = "", lastLog;
        bool visible, creating, newProject, locked, focusCreate, focusTerminal;
        float nextScan;
        Vector2 codeScroll, treeScroll, logScroll, panelScroll;
        Rect bounds;
        int window;
        Font mono;
        GUIStyle normal, small, title, button, code, colorCode, number, console;
        string highlighted, cached, gutter;
        float width, height, side, split;
        static readonly Color Canvas = Hex(0x0d111a), Panel = Hex(0x151b28), Bar = Hex(0x1d2636),
            Edge = Hex(0x2a354a), Ink = Hex(0xdce5f6), Sub = Hex(0x93a6c3), Mint = Hex(0x58e0bf),
            Orange = Hex(0xffb974), Red = Hex(0xff818d), Blue = Hex(0x99bcff);
        static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        public static void Show(Computer computer)
        {
            if (computer==null || !computer.Attached) return;
            if (instance == null) instance = new GameObject("KSL Workbench").AddComponent<Desk>();
            instance.Open(computer);
        }
        void Open(Computer computer)
        {
            if (owner != computer && doc.Dirty) banner = "Unsaved buffer retained. Now editing for the selected computer.";
            owner = computer;
            visible = true;
            compact = settings = false;
            panelScroll=Vector2.zero;
            window = GetInstanceID();
            if (bounds.width == 0)
                LoadLayout();
            if (owner.Log.Count == 0) owner.Write("KSL   /   Type help for commands.   Ctrl+S saves.");
            Scan();
        }
        void Scan()
        {
            try
            {
                Directory.CreateDirectory(Computer.Root);
                programs = Projects.List(Computer.Root);
                tree.Clear();
                foreach (var path in programs)
                {
                    if (!owner.Loaded.Contains(Path.GetFileName(path))) continue;
                    tree.Add(path);
                    tree.AddRange(Projects.Sources(path));
                }
                if (doc.FilePath != null && tree.Contains(doc.FilePath)) doc.Refresh();
                if (!doc.Dirty && (doc.FilePath == null || folder==null || !tree.Contains(doc.FilePath)))
                {
                    string first = programs.FirstOrDefault(x => Path.GetFileName(x)==owner.RunningName && tree.Contains(x)) ?? tree.FirstOrDefault();
                    if (first != null) Select(first);
                    else folder = null;
                }
            }
            catch (IOException) { /* An external editor may still have the file open. Retry. */ }
            catch (Exception e) { banner = e.Message; }
        }
        void Select(string path)
        {
            if (Directory.Exists(path)) path = Path.Combine(path,"main.ts");
            if (doc.Dirty && doc.FilePath != path) throw new Exception("Save or reload your edits before switching files.");
            if (doc.FilePath == path && doc.Dirty) return;
            doc.Open(path);
            folder = tree.Last(x => Directory.Exists(x) && path.StartsWith(x+Path.DirectorySeparatorChar,StringComparison.Ordinal));
            banner = "";
            codeScroll = Vector2.zero;
        }
        void Save(bool overwrite = false)
        {
            if (doc.FilePath == null || folder == null) return;
            doc.Save(overwrite);
            banner = "";
            owner.Write("Saved " + Projects.Relative(folder,doc.FilePath) + (owner.Busy ? "   /   Restart to apply." : ""));
        }
        void Play(string path)
        {
            if (path == null) throw new Exception("Create a program first");
            if (doc.Dirty || doc.Conflict) Save();
            owner.Run(path);
            GUI.FocusControl("");
        }
        void Execute()
        {
            string line = command.Trim();
            command = "";
            if (line.Length==0) return;
            owner.Write("> "+line);
            if (owner.Current?.Input == true)
            {
                owner.Response = line;
                return;
            }
            var parts = line.Split(new[]{' '},2);
            switch(parts[0])
            {
                case "clear": owner.Log.Clear(); break;
                case "ls": owner.Write(string.Join("   ",Projects.List(Computer.Root).Select(Path.GetFileName))); break;
                case "load": case "unload":
                    if(parts.Length!=2) throw new Exception("Supply a program name");
                    SetSelection(programs.FirstOrDefault(p=>Path.GetFileName(p)==parts[1]) ?? throw new Exception("Unknown program"),parts[0]=="load");
                    break;
                case "status": owner.Write(owner.status+"   "+owner.RunningName+"   "+owner.SimTime.ToString("0.00")+" s"); break;
                case "run":
                    if (parts.Length == 1) Play(folder);
                    else Play(Projects.List(Computer.Root).FirstOrDefault(x => Path.GetFileName(x)==parts[1])
                              ?? throw new Exception("Unknown program. Try ls."));
                    break;
                case "stop": owner.StopComputer(); break;
                case "help": owner.Write("ls    load / unload <name>    run [folder]    stop    status    clear    help"); break;
                default: owner.Write("Unknown command. Try help."); break;
            }
            focusTerminal = true;
        }

        void Unlock()
        {
            if (!locked) return;
            InputLockManager.RemoveControlLock(LockName);
            locked = false;
        }
        void OnDestroy()
        {
            FlushLayout(true);
            Unlock();
            if (mono != null) Destroy(mono);
            if (instance==this) instance=null;
        }
        void Update()
        {

            FlushLayout();
            if (!visible || owner == null) { Unlock(); return; }
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel!=owner.vessel)
            {
                var next=Computer.Active();
                if(next==null || !next.Attached) { Hide(); return; }
                bool followWidget=compact && next.Busy;
                Open(next);
                if(followWidget)SetCompact(true);
            }
            if (!owner.Attached) { Hide(); return; }
            if (Time.unscaledTime >= nextScan) { nextScan=Time.unscaledTime+0.55f; Scan(); }
        }

        static GUIStyle TextStyle(Font font, int size, TextAnchor anchor, bool bold=false)
        {
            var s = new GUIStyle {font=font, fontSize=size, alignment=anchor, clipping=TextClipping.Clip,
                fontStyle=bold ? FontStyle.Bold : FontStyle.Normal, wordWrap=false};
            s.normal.textColor=Color.white;
            s.hover.textColor=s.active.textColor=s.focused.textColor=Color.white;
            return s;
        }
        void Init()
        {
            mono=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Courier New"},15);
            var sans=GUI.skin.label.font ?? GUI.skin.font;
            normal=TextStyle(sans,14,TextAnchor.MiddleLeft);
            small=TextStyle(sans,12,TextAnchor.MiddleLeft,true);
            title=TextStyle(sans,17,TextAnchor.MiddleLeft,true);
            button=TextStyle(sans,13,TextAnchor.MiddleCenter,true);
            code=TextStyle(mono,15,TextAnchor.UpperLeft);
            colorCode=new GUIStyle(code){richText=true};
            number=TextStyle(mono,15,TextAnchor.UpperRight);
            console=TextStyle(mono,14,TextAnchor.MiddleLeft);
        }
        void Box(Rect r,Color c)
        {
            var old=GUI.color;
            if (c==Canvas || c==Panel || c==Bar) c.a=opacity;
            GUI.color=c;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=old;
        }
        void Label(Rect r,string text,Color c,GUIStyle style=null)
        {
            var old=GUI.contentColor;
            GUI.contentColor=c;
            GUI.Label(r,text,style ?? normal);
            GUI.contentColor=old;
        }
        bool Button(Rect r,string text,Color? fg=null,Color? bg=null,GUIStyle style=null,string fullLabel=null)
        {
            Color fill=bg ?? Bar;
            if (r.Contains(Event.current.mousePosition)) fill=Color.Lerp(fill,Color.white,.12f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, fill, 0, 3f);
            if(fullLabel!=null && button.CalcSize(new GUIContent(text)).x>r.width-8)
            {
                while(text.Length>5 && button.CalcSize(new GUIContent(text+"...")).x>r.width-8)
                    text=text.Substring(0,text.Length-1);
                text+="...";
                if(r.Contains(Event.current.mousePosition))
                    playHint=fullLabel;
            }
            Label(r,text,fg ?? Ink,style ?? button);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        string Field(Rect r,string id,string value)
        {
            Box(r,Canvas);
            GUI.SetNextControlName(id);
            var s=new GUIStyle(console){padding=new RectOffset(6,4,0,0)};
            return GUI.TextField(r,value,s);
        }

        void OnGUI()
        {
            if (!visible || owner==null) return;
            if (normal==null) Init();
            var layout=CalculateLayout();
            width=layout.width;
            height=layout.height;
            side=Narrow ? 184 : 215;
            split=height-Mathf.Clamp(height*.29f,114,212);
            var matrix=GUI.matrix;
            var old=GUI.color;
            var content=GUI.contentColor;
            GUI.color=GUI.contentColor=Color.white;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            try
            {
                var moved=GUI.Window(window,layout,Draw,"",GUIStyle.none);
                if (moved.position!=layout.position && !resizing)
                {
                    if (compact) {mini=moved.position*scale; LayoutChanged();}
                    else if (!maximized) {bounds.position=moved.position*scale;LayoutChanged();}
                }
            }
            finally { GUI.matrix=matrix; GUI.color=old; GUI.contentColor=content; }
        }

        string playHint;
        void Draw(int id)
        {
            if (compact) { DrawMini(); return; }
            playHint=null;
            Backdrop();
            Box(new Rect(1,1,width-2,49),Panel);
            Box(new Rect(1,51,side-1,height-76),Panel);
            Box(new Rect(side,51,width-side-1,height-76),Canvas);
            Label(new Rect(15,0,45,49),"KSL",Mint,title);
            Label(new Rect(56,1,40,47),":::",Sub,console);
            try
            {
                var e=Event.current;
                LayoutControls();
                if(Button(new Rect(side-87,10,80,29),settings?"Done":"Settings",settings?Canvas:Blue,settings?Mint:Bar))
                { settings=!settings; GUI.FocusControl(""); }
                if (e.type==EventType.KeyDown && e.control && e.keyCode==KeyCode.S) {e.Use();Save();}
                if (e.type==EventType.KeyDown && e.keyCode==KeyCode.Return)
                {
                    if (GUI.GetNameOfFocusedControl()=="terminal") {e.Use();Execute();}
                    else if (creating && GUI.GetNameOfFocusedControl()=="draft") {e.Use();Create();}
                }
                if (Button(new Rect(side+(Narrow?6:10),10,Narrow?52:64,29),"Save")) Save();
                if (!Narrow) OpenFolderButton(new Rect(side+80,10,107,29));
                var runButton=new Rect(width-(Narrow?177:194),10,139,29);
                if (owner.Busy)
                {
                    if (Button(runButton,"Stop    F8",Canvas,Red)) owner.StopComputer();
                }
                else if (HighLogic.LoadedSceneIsFlight && folder!=null)
                {
                    string caption="Play "+Path.GetFileName(folder);
                    if (Button(runButton,caption,Canvas,Mint,null,caption)) Play(folder);
                }
                else Label(runButton,folder==null?"Load a program":"Run in flight",Sub,button);
                if (Button(new Rect(width-(Narrow?35:42),10,30,29),"X",Sub,Panel))
                {
                    visible=false; GUI.FocusControl(""); Unlock(); return;
                }
                Sidebar();
                if(settings) SettingsView(); else Editor();
                Terminal();
                Box(new Rect(1,height-25,width-2,24),Bar);
                Label(new Rect(13,height-25,side-15,24),HighLogic.LoadedSceneIsFlight ? owner.status.ToUpperInvariant()+"  "+owner.RunningName : "EDITOR",Mint,small);
                string info=playHint ?? (owner.vessel==null ? "Build mode" : owner.CraftName);
                Label(new Rect(side+10,height-25,width-side-(Narrow?157:235),24),info,Sub);
                if(Narrow) ZoomButtons(width-141,height-24,22);
                else Label(new Rect(width-229,height-25,205,24),"TypeScript    /    "+(owner.StepLength>0 ? (1/owner.StepLength).ToString("0")+" Hz" : "offline")+"    /    UTF-8",Blue,small);
                bool hover=new Rect(0,0,width,height).Contains(e.mousePosition);
                bool typing=GUI.GetNameOfFocusedControl()!="";
                if (typing || hover)
                {
                    ControlTypes mask=HighLogic.LoadedSceneIsEditor ? ControlTypes.EDITOR_LOCK : ControlTypes.CAMERACONTROLS;
                    if (typing) mask |= ControlTypes.KEYBOARDINPUT;
                    InputLockManager.SetControlLock(mask,LockName);
                    locked=true;
                }
                else Unlock();
                ResizeGrip();
                if (!maximized) GUI.DragWindow(new Rect(0,0,side-88,49));
            }
            catch (ExitGUIException) {throw;}
            catch (Exception e) {banner=e.Message;}
        }

        void Create()
        {
            if (doc.Dirty) throw new Exception("Save or reload the current file first.");
            if (!newProject && folder==null) throw new Exception("Create a program first");
            var path=Projects.Create(newProject ? Computer.Root : folder, draft.Trim(),newProject);
            if(newProject) owner.SetLoaded(draft.Trim(),true);
            creating=false;Scan();Select(path);
        }

        void OpenFolderButton(Rect rect)
        {
            if (Button(rect,"Open folder"))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Computer.Root){UseShellExecute=true});
        }
        void Sidebar()
        {
            if (Narrow) OpenFolderButton(new Rect(side-99,55,92,26));
            Label(new Rect(13,53,side-20,32),"PROGRAMS",Sub,small);
            if (Button(new Rect(10,86,side-84,27),"+ Program"))
            { creating=focusCreate=newProject=true; draft=""; }
            if (Button(new Rect(side-69,86,59,27),"+ File"))
            { creating=focusCreate=true; newProject=false; draft=""; }
            float top=122;
            if (creating)
            {
                Label(new Rect(10,top,side-20,22),newProject ? "Program name" : "File name (without .ts)",Sub,small);
                draft=Field(new Rect(10,top+24,side-20,25),"draft",draft);
                if (focusCreate) {GUI.FocusControl("draft");focusCreate=false;}
                if (Button(new Rect(10,top+52,side-80,24),"Create",Mint)) Create();
                if (Button(new Rect(side-66,top+52,56,24),"Cancel")) creating=false;
                top+=84;
            }
            var items=owner.Current?.Widgets;
            float bottom=height-29;
            if(items!=null && items.Count>0)
                bottom=Mathf.Max(top+45,Mathf.Max(height*.43f,height-58-PanelHeight(items)));
            Library(top,bottom);
            if (items!=null && items.Count>0 && height-bottom>80)
            {
                Label(new Rect(12,bottom+1,side-15,28),"INSTRUMENTS",Mint,small);
                DrawInstruments(items,new Rect(6,bottom+30,side-10,height-bottom-58),true);
            }
        }
    }
}
