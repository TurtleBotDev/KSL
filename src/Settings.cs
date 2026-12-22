using UnityEngine;

namespace KSL
{
    internal sealed partial class Desk
    {
        internal bool settings;
        internal float opacity=DefaultOpacity;
        Vector2 settingsScroll;
        bool syntax=true, lines=true;
        void Backdrop()
        {
            Box(new Rect(0,0,width,1),Edge); Box(new Rect(0,height-1,width,1),Edge);
            Box(new Rect(0,0,1,height),Edge); Box(new Rect(width-1,0,1,height),Edge);
        }

        void SettingsView()
        {
            float w=width-side-2, h=split-52;
            float x=16, labelWidth=Narrow?122:155;
            float track=Mathf.Min(220,w-labelWidth-102);
            settingsScroll=GUI.BeginScrollView(new Rect(side+1,51,w,h),settingsScroll,new Rect(0,0,w-20,209));
            Label(new Rect(x,5,w-42,29),"Editor settings",Ink,title);
            Label(new Rect(x,40,labelWidth,28),"Transparency",Ink);
            var value=GUI.HorizontalSlider(new Rect(x+labelWidth,48,track,22),1-opacity,0,.75f);
            float rounded=1-Mathf.Round(value*100)/100;
            if(Mathf.Abs(rounded-opacity)>.001f) { opacity=rounded; LayoutChanged(); }
            Label(new Rect(x+labelWidth+track+10,40,50,28),Mathf.RoundToInt((1-opacity)*100)+"%",Mint,console);
            ToggleSetting("Line numbers",ref lines,x,76,labelWidth);
            ToggleSetting("Syntax colours",ref syntax,x,111,labelWidth);
            if(Button(new Rect(x,146,122,28),"Reset layout",Blue))
            {
                preferred=1;
                opacity=DefaultOpacity;
                maximized=false;
                lines=syntax=true;
                mini=new Vector2(95,90);
                bounds=new Rect(42,42,1080,720);
                LayoutChanged();
            }
            Label(new Rect(x,179,w-42,24),"Drag the title to move. Drag the corner to resize.",Sub,small);
            GUI.EndScrollView();
        }
        void ToggleSetting(string label,ref bool on,float x,float y,float labelWidth)
        {
            Label(new Rect(x,y,150,28),label,Ink);
            if(Button(new Rect(x+labelWidth,y,66,27),on?"On":"Off",on?Canvas:Sub,on?Mint:Bar))
            { on=!on; LayoutChanged(); }
        }
    }
}
