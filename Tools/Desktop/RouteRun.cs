using System;
using System.Linq;
using System.Numerics;
using Socium;
using static Raylib_cs.Raylib;

internal static partial class Program
{
    // All decisions use the same rendered labels and mouse hit boxes as the player.
    // Time between clips advances on the authoritative clock, including NPC decisions.
    static void Evening(Game game,Canvas ui,Action<string> capture,Action frame=null)
    {
        var input=new InputFrame { Size=new Vector2(GetScreenWidth(),GetScreenHeight()) };
        var w=game.State;
        var d=w.District;
        void Sync() => game.Frame(input,ui,0);
        void Until(int tick)
        {
            while(w.Tick<d.Start+tick) game.Server.Step();
            Sync();
        }
        void Clip(int count)
        {
            if(frame==null)
            {
                Until((int)(w.Tick-d.Start)+count-1);
                game.Frame(input,ui,.05f);
                return;
            }
            for(int i=0;i<count;i++) { game.Frame(input,ui,.05f); frame(); }
        }
        void Press(string caption,bool member=false)
        {
            var op=ui.Items.LastOrDefault(x=>x.Text==caption && (!member || x.X>910 && x.Y<270));
            if(op.Text==null) throw new Exception($"Нет кнопки {caption} · {w.Tick} · {game.Message}");
            input.Mouse=new Vector2(op.X+3,op.Y+5)*ui.Scale;
            input.Left=true;
            game.Frame(input,ui,0);
            input.Left=false;
            input.Mouse=Vector2.Zero;
            game.Frame(input,ui,.05f);
            if(w.Processed.Count!=0 && !w.Processed.Last().Accepted) throw new Exception(caption+" · "+game.Message);
        }
        void Say(int chapter,int answer)
        {
            var scene=RouteStories.Scenes[chapter];
            Press(answer==0?scene.Left:scene.Right);
            if(d.Answer!=answer || d.Chapter!=chapter) throw new Exception("Пропущен разговор "+chapter);
        }
        void Job(int actor,Repair repair)
        {
            if(game.PersonId!=actor) Press(w.Find(actor).FirstName,true);
            Press(Tasks.Get(repair).Name);
            if(w.Assigned(repair)?.Id!=actor) throw new Exception($"Работа {repair} не начата в {w.Tick} · {game.Message}");
        }
        Sync();
        Clip(34);
        Say(0,0);
        Clip(19);
        Job(1,Repair.Sign);
        Clip(17);
        Job(2,Repair.Glazing);
        Clip(22);
        Press("Запасы");
        Clip(12);
        Job(4,Repair.Salvage);
        Clip(48);
        Until(390);
        Press("Зал");
        Clip(57);
        capture?.Invoke("repair");
        Until(580);
        Clip(24);
        Press("Не смогу");
        Until(1510);
        Clip(16);
        Say(1,1);
        Job(1,Repair.Stove);
        Job(4,Repair.Light);
        Press("Запасы");
        Job(2,Repair.SplitLogs);
        Press("Зал");
        Clip(37);
        Until(3100);
        Say(2,0);
        Until(4200);
        Say(3,0);
        Job(1,Repair.Fuel);
        Until(4790);
        Clip(53);
        capture?.Invoke("stove");
        Until(5580);
        Say(4,0);
        Until(6700);
        Job(4,Repair.Fuel);
        Until(7180);
        Say(5,1);
        Until(8520);
        Say(6,0);
        Until(9050);
        Job(1,Repair.Fuel);
        Until(9750);
        Clip(27);
        Say(7,0);
        Press("Люди");
        Clip(40);
        capture?.Invoke("rain");
        Until(11050);
        Say(8,0);
        Until(11990);
        Say(9,0);
        Until(12536);
        Clip(63);
        capture?.Invoke("wait");
        Clip(93);
        capture?.Invoke("bus");
        if(capture!=null)
        {
            game.Frame(new InputFrame { Size=input.Size,Hide=true },ui,0);
            if(ui.Items.Count!=0 || !game.Hidden) throw new Exception("Панели не скрыты");
            capture("station");
            game.Frame(new InputFrame { Size=input.Size,Hide=true },ui,0);
        }
        Until(12928);
        Clip(38);
        capture?.Invoke("aboard");
        if(d.Service!=Service.Running || d.Seats<6 || !d.Lit || !d.Board) throw new Exception(d.Result);
        if(capture!=null)
        {
            Press("Дом");
            Press("Утеплить дом");
            Press("К спальне");
            Until(18010);
            if(!d.Insulated) throw new Exception("Пропущено утепление");
            Press("Показать сеть");
            capture("winter");
            Press("Показать сеть");
            Press("До 08:00");
            for(int i=0;i<100 && game.Waiting;i++) game.Frame(input,ui,.05f);
            if(!d.Dividend || w.Balance!=14000) throw new Exception("Пропущена утренняя выплата");
            capture("morning");
        }
        Console.WriteLine($"ROUTE OK {d.Result} · {w.Processed.Count} команд");
    }
}
