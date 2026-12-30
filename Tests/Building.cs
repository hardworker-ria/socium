using System;
using System.Linq;
using Socium;

internal static class Building
{
    static void Check(bool success,string text)
    {
        if(!success) throw new Exception(text);
    }
    static void Run(World w,long end)
    {
        while(w.State.Tick<end) w.Step();
    }
    public static void Rooms()
    {
        var world=new World(Yard.Create());
        var s=world.State;
        Check(world.Grid.RoomArea(s.Bed)==35 && world.Grid.RoomArea(new Cell(11,10))==0,"Площадь");
        world.Submit(new Command { Actor=1,Kind=Order.Remove,At=new Cell(9,11) });
        world.Submit(new Command { Actor=2,Kind=Order.Sleep });
        Run(world,550);
        Check(world.Grid.RoomArea(s.Bed)==0 && s.Find(2).Energy==56 && s.Find(2).Comfort==61,"Сквозняк");
        world.Submit(new Command { Actor=1,Kind=Order.Build,At=new Cell(9,11) });
        world.Step();
        Check(world.Grid.RoomArea(s.Bed)==35 && world.Grid.Sheltered(s.Bed),"Восстановление комнаты");
    }
    public static void Draft()
    {
        var a=Roster.Candidates(728);
        var b=Roster.Candidates(728);
        Check(a.Count==8 && a.Select(p=>p.Name).Distinct().Count()==8,"Имена");
        Check(a.Select(p=>p.Name).SequenceEqual(b.Select(p=>p.Name)),"Повтор seed");
        var w=new World(Roster.Create(728,new[]{a.First(x=>x.Skill==1).Id,a.First(x=>x.Skill==3).Id,a.First(x=>x.Skill==0).Id}));
        Check(w.State.Balance==50000 && !w.State.Training && w.State.People.Count==3,"Навык бухгалтера");
        w.State.Stock=0;
        w.Submit(new Command { Actor=w.State.People[1].Id,Kind=Order.Buy });
        w.Submit(new Command { Actor=w.State.People[0].Id,Kind=Order.Build,At=new Cell(7,8) });
        w.Step();
        Check(w.State.Balance==48200 && !w.State.Processed.Last().Accepted,"Цена продавца и запрет мгновенной стройки");
        Run(w,2200);
        Saves.Validate(w.State);
    }
    public static void Work()
    {
        var world=new World(Yard.Create());
        var p=world.State.Find(1);
        var s=world.State;
        var site=new Cell(13,8);
        var job=new Command { Actor=1,Kind=Order.Plan,At=site };
        world.Submit(job);
        world.Submit(new Command { Actor=2,Kind=Order.Plan,At=site },2);
        world.Step();
        Check(p.Doing?.Kind==Order.Haul && s.AvailableWood==11 && s.Funds==30500 && !s.Processed.Last().Accepted,"Резервы");
        Run(world,65);
        Check(p.Doing?.Kind==Order.Work && s.Ledger.Count==0,"Доставка");
        var other=new World(Wire<WorldState>.Decode(Wire<WorldState>.Encode(s)));
        other.Submit(new Command { Actor=2,Kind=Order.Remove,At=site },2);
        other.Step();
        Check(other.State.AvailableWood==12 && other.State.Funds==32000 && !other.Grid.Closed(new Edge(site)),"Отмена");
        var saved=new World(Wire<WorldState>.Decode(Wire<WorldState>.Encode(s)));
        Run(world,185);
        Run(saved,185);
        Check(s.Projects==0 && s.Ledger.Count==1 && s.Planks==11 && world.Grid.Closed(new Edge(site)),"Готовая стена");
        Check(Wire<WorldState>.Encode(saved.State).SequenceEqual(Wire<WorldState>.Encode(s)),"Загрузка на доставке");
        saved.Submit(job);
        saved.Step();
        Check(saved.State.Ledger.Count==1,"Повтор проекта");
    }
}
