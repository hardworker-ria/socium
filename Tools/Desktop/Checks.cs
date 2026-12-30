using System;
using System.Linq;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Socium;
using static Raylib_cs.Raylib;

internal static partial class Program
{
    static void CheckCoop(Game game,Canvas ui,bool host)
    {
        var time=Stopwatch.StartNew();
        var input=new InputFrame { Size=new Vector2(GetScreenWidth(),GetScreenHeight()) };
        void Wait(Func<bool> done,float dt)
        {
            while(!done())
            {
                if(time.ElapsedMilliseconds>30000) throw new TimeoutException(game.Message);
                game.Frame(input,ui,dt);
                Thread.Sleep(4);
            }
        }
        if(host)
        {
            if(!game.Hosting) throw new Exception(game.Message);
            game.SpeedTo(0);
        }
        else
        {
            Wait(()=>game.Connected,0);
            game.PersonId=2;
        }
        game.Frame(input,ui,0);
        void Click(Vector2 pos)
        {
            input.Mouse=pos;
            input.Left=true;
            game.Frame(input,ui,0);
            input.Left=false;
            game.Frame(input,ui,0);
        }
        Click(game.Project(10.5f,.95f,13.31f));
        var button=ui.Items.Last(x=>x.Text=="Съесть яблоко");
        Click(new Vector2(button.X,button.Y+5)*ui.Scale);
        if(host)
        {
            Wait(()=>game.Server.Pending==2,0);
            game.SpeedTo(1);
        }
        Wait(()=>game.State.Stock==0,.05f);
        if(game.State.Find(1).Satiety!=60 || game.State.Find(2).Satiety!=80) throw new Exception("Спор не разрешён");
        if(host)
        {
            var results=game.State.Processed;
            if(results.Count!=2 || results.Count(r=>r.Accepted)!=1) throw new Exception("Неверное число решений");
            Console.WriteLine("Traffic bytes "+game.NetworkBytes);
            for(int i=0;i<8;i++) { game.Frame(input,ui,.05f); Thread.Sleep(15); }
        }
        Render(game,ui);
        TakeScreenshot(host?"host.png":"client.png");
        Console.WriteLine("COOP OK "+(host?"host":"client")+" tick "+game.State.Tick);
    }

    static void Benchmark(Game game,Canvas ui)
    {
        var input=new InputFrame { Size=new Vector2(GetScreenWidth(),GetScreenHeight()) };
        void Step()
        {
            game.Frame(input,ui,.05f);
            Render(game,ui);
        }
        game.Send(Order.Eat);
        for(int i=0;i<4;i++) Step();
        double[] durations=new double[30];
        var start=Stopwatch.StartNew();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<durations.Length;i++)
        {
            var t=Stopwatch.GetTimestamp();
            Step();
            durations[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }
        long allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Array.Sort(durations);
        Console.WriteLine($"BENCH frames=30 warmup=4 median={durations[15]:F2} p95={durations[28]:F2} alloc={allocated} managed={GC.GetTotalMemory(false)} elapsed={start.Elapsed.TotalSeconds:F2}s");
    }
}
