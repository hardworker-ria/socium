using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Globalization;
using System.Numerics;
using Socium;
using static Raylib_cs.Raylib;

internal static unsafe partial class Program
{
    // Offline capture at exactly one simulation tick per frame. Use the same input paths as manual play.
    static void Record(Game game,Canvas ui,bool dry)
    {
        int width=GetScreenWidth(),height=GetScreenHeight();
        var ffmpeg=new ProcessStartInfo("ffmpeg",
            $"-v error -y -f rawvideo -pixel_format rgba -video_size {width}x{height} -framerate 20 -i pipe:0 -an -c:v libx264 -threads 2 -preset veryfast -crf 17 -pix_fmt yuv420p capture.mp4")
            { UseShellExecute=false,RedirectStandardInput=true };
        bool route=game.State.District!=null;
        bool shift=!route && game.State.Shop!=null;
        using var encoder=dry?null:Process.Start(ffmpeg) ?? throw new Exception("FFmpeg");
        using var cues=new StreamWriter("events.tsv");
        int frame=0;
        game.Sound+=(name,level)=>cues.WriteLine($"{frame}\t{name}\t{level.ToString(CultureInfo.InvariantCulture)}");
        var size=new Vector2(width,height);
        var input=new InputFrame { Size=size };
        var start=new Orbit();
        void Button(string caption)
        {
            var op=ui.Items.Last(v=>v.Text==caption);
            input.Mouse=new Vector2(op.X,op.Y+6)*ui.Scale;
            input.Left=true;
        }
        void Aim(int begin,int hold,int end,int finish,Vector3 center,float angle,float zoom,float tilt)
        {
            if(frame<begin || frame>finish) return;
            float t=frame<hold ? (frame-begin)/(float)(hold-begin):frame<=end?1:(finish-frame)/(float)(finish-end);
            t=t*t*(3-2*t);
            game.Camera.Center=Vector3.Lerp(start.Center,center,t);
            game.Camera.Height=start.Height+(zoom-start.Height)*t;
            game.Camera.Angle=start.Angle+(angle-start.Angle)*t;
            game.Camera.Tilt=start.Tilt+(tilt-start.Tilt)*t;
        }
        int nextRain=0;
        void Output()
        {
            if(game.RainLevel>0 && frame>=nextRain)
            {
                cues.WriteLine($"{frame}\tShower\t{game.RainLevel.ToString(CultureInfo.InvariantCulture)}");
                nextRain=frame+160;
            }
            if(dry) return;
            Render(game,ui);
            var shot=LoadImageFromScreen();
            try { encoder.StandardInput.BaseStream.Write(new ReadOnlySpan<byte>(shot.Data,width*height*4)); }
            finally { UnloadImage(shot); }
        }
        if(route) Evening(game,ui,null,()=>{ Output(); frame++; });
        else for(;frame<(shift?700:440);frame++)
        {
            if(shift) ShiftInput(frame,game,ui,input);
            else
            {
                input.Left=false;
                input.Speed=-1;
                Aim(57,125,155,205,new Vector3(10.5f,.98f,12.76f),2.15f,3.98f,.54f);
                Aim(334,393,418,439,new Vector3(13.45f,.68f,13.89f),.51f,5.3f,.84f);
                if(frame>=57 && frame<=205)
                {
                    float side=MathF.Min(1,MathF.Abs(game.Camera.Angle-1.55f)/.58f);
                    game.Camera.Tilt+=(1-side*side)*.27f;
                }
                if(frame==11) { input.Mouse=game.Project(10.5f,1.31f,9.5f); input.Left=true; }
                if(frame==24) { input.Mouse=game.Project(10.5f,.95f,13.31f); input.Left=true; }
                if(frame==44) Button("Съесть яблоко");
                if(frame==238) Button("Помогу");
                if(frame==255) { input.Mouse=game.Project(13.5f,1.31f,9.5f); input.Left=true; }
                if(frame==269) { input.Mouse=game.Project(13.5f,.56f,14.5f); input.Left=true; }
                if(frame==288) Button("Поспать");
                if(frame==295) input.Speed=2;
                if(frame==361) input.Speed=1;
            }
            game.Frame(input,ui,.05f);
            Output();
        }
        if(!dry)
        {
            encoder.StandardInput.Close();
            encoder.WaitForExit();
            if(encoder.ExitCode!=0) throw new IOException("FFmpeg");
        }
        if(route) Console.WriteLine("ROUTE FRAMES "+frame);
        else if(shift)
        {
            var s=game.State;
            if(s.Shop.Sold!=1 || !s.Shop.Quiet || s.Find(2).Upset(1,s.Tick) ||
                s.Doors.Count!=1 || game.ViewMap.RoomArea(s.Bed)!=15 || s.Balance!=41500)
                throw new InvalidOperationException($"Не завершена смена {s.Tick} · {game.Message} · {s.Find(1).Thought}");
        }
        else if (game.State.Find(1).Satiety!=60 || game.State.Roof.State!=Reply.Promised ||
            game.Selected.Id!=2 || game.Selected.Doing?.Kind!=Order.Sleep || game.Selected.Doing.Phase!=Phase.Using)
            throw new InvalidOperationException("Сценарий записи не завершён");
        Console.WriteLine("REPLAY OK "+game.State.Tick);
    }
}
