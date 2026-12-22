using UnityEngine;
using KSP.UI.Screens;

namespace KSL
{
    [KSPAddon(KSPAddon.Startup.EveryScene,false)]
    public sealed class Launcher : MonoBehaviour
    {
        ApplicationLauncherButton app;
        Texture2D icon;
        bool selected;
        void Update()
        {
            if ((!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) ||
                !ApplicationLauncher.Ready || ApplicationLauncher.Instance==null) return;
            if (app==null)
            {
                icon=MakeIcon();
                const ApplicationLauncher.AppScenes scenes=ApplicationLauncher.AppScenes.FLIGHT |
                    ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.VAB |
                    ApplicationLauncher.AppScenes.SPH;
                app=ApplicationLauncher.Instance.AddModApplication(Open,Close,null,null,null,null,scenes,icon);
            }
            if (app!=null && Desk.IsOpen!=selected)
            {
                selected=Desk.IsOpen;
                if (selected) app.SetTrue(false); else app.SetFalse(false);
            }
        }
        internal void Open()
        {
            selected=true;
            var host=Computer.Active();
            if (host==null || !host.Attached)
            {
                ScreenMessages.PostScreenMessage("KSL  /  Attach a KSL Flight Computer in Control.",3);
                app?.SetFalse(false);
                selected=false;
                return;
            }
            Desk.Show(host);
        }
        void Close() { selected=false; Desk.Hide(); }
        void OnDestroy()
        {
            if (app!=null && ApplicationLauncher.Instance!=null) ApplicationLauncher.Instance.RemoveModApplication(app);
            if (icon!=null) Destroy(icon);
        }

        // Native 38 px stock toolbar icon, drawn on a pixel grid.
        static Texture2D MakeIcon()
        {
            var tex=new Texture2D(38,38,TextureFormat.RGBA32,false){name="KSL terminal"};
            Color mint=new Color32(92,243,209,255), bg=new Color32(12,21,32,255);
            void Fill(int x,int y,int w,int h,Color c)
            {
                for (int i=x;i<x+w;i++) for (int j=y;j<y+h;j++) tex.SetPixel(i,j,c);
            }
            Fill(0,0,38,38,Color.clear); Fill(1,3,36,32,mint); Fill(3,5,32,28,bg);
            Fill(5,28,28,3,mint); Fill(7,7,14,2,mint); Fill(25,7,5,2,new Color32(255,174,85,255));
            var letters=new[]{"100010011010110010101001","111100001100001000011110","100100100100100111"};
            for(int k=0;k<3;k++){
                int n=letters[k].Length/6;
                for(int i=0;i<letters[k].Length;i++) if(letters[k][i]=='1') Fill(6+10*k+2*(i%n),23-2*(i/n),2,2,Color.white);
            }
            tex.Apply();
            return tex;
        }
    }
}
