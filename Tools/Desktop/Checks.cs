using System;
using System.Linq;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Socium;
using static Raylib_cs.Raylib;

internal static partial class Program
{
    static void CheckCoop(Game game,Canvas ui,bool host,bool bedrooms)
    {
        var time=Stopwatch.StartNew();
        var input=new InputFrame { Size=new Vector2(GetScreenWidth(),GetScreenHeight()) };
        void Wait(Func<bool> done,float dt)
        {
            while(!done())
            {
                if(time.ElapsedMilliseconds>30000)
                    throw new TimeoutException(game.State.Tick+" · "+game.Message+" · "+
                        string.Join(", ",game.State.People.Select(p=>p.FirstName+" "+p.Doing?.Kind)));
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
        if(bedrooms)
        {
            var w=game.State;
            game.Camera=new Orbit { Center=new Vector3(11.45f,.65f,13.2f),Height=7.6f,Angle=.14f,Tilt=.88f };
            game.PersonId=host?4:1;
            game.Frame(input,ui,0);
            void Hit(string title)
            {
                var item=ui.Items.LastOrDefault(x=>x.Text==title);
                if(item.Text==null) throw new Exception("Нет кнопки "+title+" · "+game.Message);
                Click(new Vector2(item.X,item.Y+5)*ui.Scale);
            }
            if(host)
            {
                Hit("Перегородка   /   5 досок");
                Click(game.Project(12,0,13));
                Wait(()=>game.Server.Pending==2,0);
                game.SpeedTo(4);
            }
            else
            {
                Hit("Строить");
                Hit("+ Кровать");
                Hit("Повернуть   /   R");
                Hit("Повернуть   /   R");
                Click(game.Project(8.5f,0,12.5f));
            }
            Wait(()=>w.ExtraBeds.Count==1 && !w.ExtraBeds[0].Building && w.Doors.Count==1 && w.Projects==0,.1f);
            if(w.Balance!=20000 || w.Planks!=0 || w.ExtraBeds[0].Foot!=new Cell(8,12) ||
                game.ViewMap.SameRoom(w.Bed,w.ExtraBeds[0].Foot)) throw new Exception("Разная планировка спальни");
            if(host)
            {
                game.SpeedTo(0);
                Wait(()=>game.Server.Pending==1,0);
                game.SpeedTo(1);
            }
            else
            {
                Click(game.Project(8.5f,.56f,11.5f));
                Hit("Закрепить · Лев");
            }
            Wait(()=>w.ExtraBeds[0].Resident==1,.1f);
            if(host)
            {
                game.SpeedTo(0);
                Hit("Лечь спать");
                Wait(()=>game.Server.Pending==2,0);
                game.SpeedTo(2);
            }
            else
            {
                Click(game.Project(8.5f,.56f,11.5f));
                Hit("Поспать");
            }
            bool Asleep(int key,int actor) => w.AtBed(key)?.Id==actor && w.Find(actor).Doing.Elapsed>=55;
            Wait(()=>Asleep(0,4) && Asleep(w.ExtraBeds[0].Key,1),.05f);
            if(host)
            {
                if(w.Processed.Count!=5 || w.Processed.Any(r=>!r.Accepted)) throw new Exception("Очередь приказов спальни");
                game.SpeedTo(0);
                for(int i=0;i<8;i++) { game.Frame(input,ui,0); Thread.Sleep(20); }
            }
            Render(game,ui);
            TakeScreenshot(host?"bed-host.png":"bed-guest.png");
            Console.WriteLine("COOP BEDROOMS OK "+(host?"host":"client")+" tick "+w.Tick+" balance "+w.Balance);
            return;
        }
        if(game.State.District!=null)
        {
            void Push(string label)
            {
                var button=ui.Items.Last(x=>x.Text==label);
                Click(new Vector2(button.X+2,button.Y+5)*ui.Scale);
            }
            Push(host?RouteStories.Scenes[0].Left:RouteStories.Scenes[0].Right);
            Push(host?"Вернуть табличку":"Заделать щели");
            if(host)
            {
                Wait(()=>game.Server.Pending==4,0);
                game.SpeedTo(4);
            }
            Wait(()=>game.State.District.Board && game.State.District.Sealed,.15f);
            var shared=game.State;
            if(shared.District.Answer!=0 || shared.Balance!=24000 || shared.Planks!=3 || shared.Air.Count<2)
                throw new Exception("Состояние зала расходится");
            Push("Строить");
            Click(game.Project(host?17.5f:18.5f,0,10));
            Wait(()=>shared.MapVersion>=2 && shared.Projects==0,.15f);
            if(shared.Planks!=1 || shared.Balance!=21000 || shared.District.Answer!=0 && shared.District.Chapter==0)
                throw new Exception("Расходы на общую стройку расходятся");
            if(host)
            {
                if(shared.Processed.Count!=6 || shared.Processed.Count(r=>r.Accepted)!=5) throw new Exception("Конфликт не разрешён");
                for(int i=0;i<8;i++) { game.Frame(input,ui,.1f); Thread.Sleep(20); }
            }
            Render(game,ui);
            TakeScreenshot(host?"route-host.png":"route-guest.png");
            Console.WriteLine("COOP ROUTE OK "+(host?"host":"client")+" tick "+shared.Tick);
            return;
        }
        if(game.State.Shop!=null)
        {
            void Press(string title)
            {
                var item=ui.Items.Last(x=>x.Text==title);
                Click(new Vector2(item.X,item.Y+5)*ui.Scale);
            }
            if(!host) game.PersonId=4;
            Press("Взять заказ");
            if(host)
            {
                Wait(()=>game.Server.Pending==2,0);
                game.SpeedTo(4);
            }
            Wait(()=>game.State.Shop.Sold==1,.15f);
            var paid=game.State;
            if(paid.Balance!=49000 || paid.Find(1).Wallet!=6000 || paid.Find(4).Wallet!=3000 || paid.Planks!=5 || paid.Shop.Lead!=1)
                throw new Exception("Состояние мастерской расходится");
            if(!host)
            {
                Press("Перегородка   /   5 досок");
                Click(game.Project(12,0,13));
            }
            Wait(()=>game.State.Doors.Count==1 && game.State.Projects==0,.15f);
            if(game.ViewMap.RoomArea(game.State.Bed)!=15 || game.State.Balance!=41500)
                throw new Exception("Разные спальни");
            if(host)
            {
                var decisions=game.State.Processed;
                if(decisions.Count!=3 || decisions.Count(r=>r.Accepted)!=2) throw new Exception("Нет решения по чертежу гостя");
                for(int i=0;i<10;i++) { game.Frame(input,ui,.1f); Thread.Sleep(20); }
            }
            Render(game,ui);
            TakeScreenshot(host?"foreman.png":"guest.png");
            Console.WriteLine("COOP WORKSHOP OK "+(host?"host":"client")+" tick "+game.State.Tick);
            return;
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
