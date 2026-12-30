using System;
using System.Linq;
using System.Numerics;
using Socium;

internal static partial class Program
{
    // Replay the public controls without editing the simulation or moving the camera by script.
    static void ShiftInput(int frame,Game game,Canvas ui,InputFrame input)
    {
        void Press(string title)
        {
            var op=ui.Items.LastOrDefault(v=>v.Text==title);
            if(op.Text==null) throw new InvalidOperationException($"Кадр {frame} · нет кнопки {title} · {game.Message}");
            input.Mouse=new Vector2(op.X,op.Y+5)*ui.Scale;
            input.Left=true;
        }
        input.Left=input.Right=false;
        input.Wheel=0;
        input.Move=Vector2.Zero;
        input.Speed=-1;
        switch(frame)
        {
            case 20: Press("Взять заказ"); break;
            case 30: Press("2×"); break;
            case 124: Press("В 08:50"); break;
            case 151: case 204: case 552: case 591: Press("Шум"); break;
            case 197: Press("4×"); break;
            case 238: input.Mouse=input.Size*.5f; input.Wheel=-1.5f; break;
            case 349: Press("Домой"); break;
            case 380: Press("Перегородка   /   5 досок"); break;
            case 409: input.Mouse=game.Project(12,0,13); input.Left=true; break;
            case 597:
                var nina=game.State.Find(2);
                input.Mouse=game.Project(nina.X,1.31f,nina.Z);
                input.Right=true;
                break;
            case 613: Press("Извиниться и не шуметь"); break;
        }
        if(frame>238 && frame<242) input.Move=-Vector2.UnitY;
    }
}
