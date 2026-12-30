using System.Numerics;
using System.IO;
using System.Collections.Generic;
using Socium;
using static Raylib_cs.Raylib;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;

internal static unsafe partial class Program
{
    // One offline draw for the whole roster, using the same poses and meshes as gameplay.
    static void PortraitSheet(Game g,Canvas ui)
    {
        const float span=.583f;
        g.Camera=new Orbit { Angle=0, Tilt=0, Height=span*6, Center=new V(12,2,12) };
        var parts=new List<Part>();
        var p=g.Selected;
        g.State.People.RemoveAt(1);
        for(int i=0;i<48;i++)
        {
            p.Hair=i/16;
            p.Outfit=i/8%2;
            p.Style=i/4%2;
            g.Emotion=i%4;
            g.Stage.Build(g,1f);
            var position=M.CreateTranslation(-p.X,-1.521f,-p.Z)
                *M.CreateRotationY(-.275f)*M.CreateRotationX(.065f)
                *M.CreateTranslation(12+(i%8-3.5f)*span,2+(2.5f-i/8)*span,12);
            bool face=false;
            foreach(var part in g.Stage.Parts)
            {
                if(part.Name.StartsWith("Chest")) face=true;
                if(!face) continue;
                if(part.Name.StartsWith("Chest") || part.Name.StartsWith("Upper") || part.Name.StartsWith("Head") || part.Name.StartsWith("Hair") || part.Name.StartsWith("Brow") ||
                    part.Name.StartsWith("Eye") || part.Name.StartsWith("Mouth") || part.Name=="Specs" || part.Name=="Neck")
                    parts.Add(new Part(part.Name,part.Matrix*position));
            }
        }
        g.Stage.Shadows.Clear();
        g.Stage.Parts.Clear();
        g.Stage.Parts.AddRange(parts);
        Render(g,ui);
        TakeScreenshot("Portraits.png");
    }
}
