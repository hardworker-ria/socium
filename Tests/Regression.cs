using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Socium;
using System.Numerics;

internal static class Regression
{
    static void Check(bool success,string reason)
    {
        if(!success) throw new Exception(reason);
    }
    public static void Sound()
    {
        var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h/2 };
        using var g=new Game(dir);
        var cues=new List<string>();
        g.Sound+=(name,level)=>cues.Add(name);
        var input=new InputFrame { Size=new Vector2(1366,768) };
        g.Frame(input,ui,0);
        g.Send(Order.Eat);
        for(int i=0;i<110;i++) g.Frame(input,ui,.05f);
        Check(cues.Count(x=>x=="Bite")==1 && cues.Count(x=>x=="Latch")==1 && cues.Contains("PathStep") && cues.Contains("FloorStep"),"Звуки пути");
        Check(g.Save(),"Сохранение");
        g.Frame(input,ui,.10f);
        cues.Clear();
        Check(g.Load(),"Загрузка");
        for(int i=0;i<55;i++) g.Frame(input,ui,.05f);
        Check(cues.Count==0,"Загрузка повторила старую реплику");
        File.Delete(Path.Combine(dir,"yard-1.sav"));
        Directory.Delete(dir);
    }

    public static void Cameras()
    {
        var input=new InputFrame { Size=new Vector2(1440,810) };
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h/2 };
        using var a=new Game(Path.GetTempPath());
        using var b=new Game(Path.GetTempPath());
        for(int i=0;i<500;i++)
        {
            input.Move=Vector2.Zero;
            input.Turn=0;
            a.Frame(input,ui,.05f);
            input.Move=Vector2.UnitX;
            input.Turn=1;
            b.Frame(input,ui,.05f);
        }
        Check(!a.Camera.Eye.Equals(b.Camera.Eye),"Камеры совпадают");
        Check(Wire<WorldState>.Encode(a.State).SequenceEqual(Wire<WorldState>.Encode(b.State)),"Камера изменила мир");
    }

    public static void RoomDelta()
    {
        var w=new World(Yard.Create());
        var client=new WorldState();
        Frame Copy(long since)
        {
            var f=Frame.Capture(w.State,2,1,since,client.MapVersion);
            return Wire<Frame>.Decode(Wire<Frame>.Encode(f));
        }
        Copy(-1).Apply(client);
        w.Step();
        var idle=Copy(0);
        Check(idle.People.Count==0,"Повтор неподвижных жителей");
        idle.Apply(client);
        w.Submit(new Command { Actor=2,Kind=Order.Outfit });
        w.Step();
        var change=Copy(1);
        Check(change.People.Count==1 && change.People[0].Id==2,"Другой житель изменён");
        change.Apply(client);
        Check(client.Find(2).Outfit==0 && client.Walls.Count==w.State.Walls.Count && client.Processed.Count==0,"Проекция клиента");
    }

    public static void NewSession()
    {
        using var g=new Game(Path.GetTempPath());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h/2 };
        var f=new InputFrame { Size=new Vector2(1440,810) };
        void Paint() => g.Frame(f,ui,.016f);
        void Click(string text)
        {
            var op=ui.Items.Last(x=>x.Text==text);
            f.Mouse=new Vector2(op.X+6,op.Y+5)*ui.Scale;
            f.Left=true;
            Paint();
            f.Left=false;
            Paint();
        }
        Paint();
        Click("Новая игра");
        var roster=Roster.Candidates(4207);
        foreach(var p in roster.Take(3)) Click(p.Name);
        Click("Начать втроём");
        Check(g.State.People.Count==3 && !g.State.Training && g.State.Roof.To==roster[0].Id,"Новая игра");
        Click("Строить");
        f.Mouse=g.Project(14.45f,0,12);
        f.Left=true;
        Paint();
        f.Left=false;
        for(int i=0;i<12;i++) Paint();
        Check(g.Selected.Doing?.Kind==Order.Haul,$"Чертёж из интерфейса {f.Mouse} {g.Selected.Doing?.Kind} {g.Tool} {g.Message} {g.State.Processed.Count}");
    }
}
