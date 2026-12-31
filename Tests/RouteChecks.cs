using System;
using System.Collections.Generic;
using System.Linq;
using Socium;

internal static class RouteChecks
{
    static void Check(bool ok,string s) { if(!ok) throw new Exception(s); }
    static World New() => new World(Terminus.Create());
    static void To(World w,int time)
    {
        while(w.State.Tick<District.First+time) w.Step();
    }
    static void Send(World w,Order kind,int id,int index=0)
    {
        w.Submit(new Command { Actor=id, Kind=kind, Index=index,Version=(int)w.State.District.Revision });
        w.Step();
        var r=w.State.Processed.Last();
        Check(r.Accepted,$"{w.State.Tick-District.First} {id} {kind} {index} {r.Reason} {w.State.Find(id).Doing?.Kind}");
    }
    static void Job(World w,int id,Repair task) => Send(w,Order.TownWork,id,(int)task);
    static void Say(World w,int choice) => Send(w,Order.Answer,1,choice);
    static World Reload(World w)
    {
        Saves.Validate(w.State);
        var copy=Wire<WorldState>.Decode(Wire<WorldState>.Encode(w.State));
        Saves.Validate(copy);
        return new World(copy);
    }
    public static void Navigation()
    {
        var world=New();
        var map=world.Grid;
        var state=world.State;
        var rng=new Random(104);
        var path=new List<Cell>();
        var moves=new Queue<Cell>();
        Cell FreePoint()
        {
            while(true)
            {
                var cell=new Cell(rng.Next(128),rng.Next(128));
                if(map.Free(cell)) return cell;
            }
        }
        // Compare an indexed A* frontier with an independent breadth-first search,
        // including occupied destinations and goals on the far side of the district.
        for(int i=0;i<32;i++)
        {
            bool avoid=i%2==0;
            var start=i==0?new Cell(127,127):FreePoint();
            var end=i<2?state.Find(1).At:FreePoint();
            var distance=new int[128,128];
            distance[start.X,start.Z]=1;
            moves.Clear();
            moves.Enqueue(start);
            while(moves.Count!=0)
            {
                var from=moves.Dequeue();
                if(from==end) break;
                foreach(var dir in Rules.Directions)
                {
                    var to=from.Offset(dir.X,dir.Z);
                    if(!map.Free(to) || distance[to.X,to.Z]!=0 || avoid && map.Busy(to) ||
                        map.Closed(Edge.Between(from,to))) continue;
                    distance[to.X,to.Z]=distance[from.X,from.Z]+1;
                    moves.Enqueue(to);
                }
            }
            bool found=map.Path(start,end,path,avoid);
            Check((found?path.Count+1:0)==distance[end.X,end.Z],"Длина пути отличается от обхода в ширину");
            var snapshot=path.ToArray();
            map.Path(start,end,path,avoid);
            Check(path.SequenceEqual(snapshot),"Недетерминированный путь");
            var at=start;
            for(int j=path.Count-1;j>=0;j--)
            {
                var next=path[j];
                Check(at.Distance(next)==1 && !map.Closed(Edge.Between(at,next)) && (!avoid || !map.Busy(next)),"Срезан путь");
                at=next;
            }
            Check(!found || at==end,"Не дошёл до цели");
        }
    }

    public static void Win()
    {
        var w=New();
        Check(w.State.People.Count==10 && w.State.Span==128,"Карта и жители");
        Say(w,0);
        Job(w,1,Repair.Sign);
        Job(w,2,Repair.Glazing);
        Job(w,4,Repair.Salvage);
        To(w,197);
        w=Reload(w);
        To(w,1580);
        Say(w,1);
        Job(w,1,Repair.Stove);
        Job(w,4,Repair.Light);
        Job(w,2,Repair.SplitLogs);
        To(w,3200);
        Say(w,0);
        To(w,4100);
        Say(w,0);
        Job(w,1,Repair.Fuel);
        To(w,5500);
        Say(w,0);
        Check(w.Climate.At(District.Hall)>16,"Зал не прогрелся");
        To(w,6700);
        Job(w,4,Repair.Fuel);
        To(w,7150);
        Say(w,1);
        To(w,8450);
        Say(w,0);
        To(w,9000);
        Job(w,1,Repair.Fuel);
        To(w,9750);
        Say(w,0);
        To(w,11000);
        Say(w,0);
        To(w,11980);
        Say(w,0);
        To(w,12599);
        var again=Reload(w);
        To(w,12600);
        To(again,12600);
        var d=w.State.District;
        Console.WriteLine(d.Result+" Зал "+w.Climate.At(District.Hall).ToString("0.0"));
        Check(d.Service==Service.Running && d.Seats>=6 && d.Routes==1 && d.Outage && d.Lit && d.Board,"Не состоялся рейс");
        Check(again.State.District.Result==d.Result && again.Climate.At(District.Hall)==w.Climate.At(District.Hall),"Смена результата при загрузке");
        int cash=w.State.Balance,wood=w.State.Planks;
        To(w,14500);
        Check(w.State.People.Count(p=>p.Away)==d.Seats,"Не все вышли на посадку");
        w=Reload(w);
        d=w.State.District;
        To(w,57610);
        Check(w.State.Balance==cash+14000 && w.State.Planks==wood+4,"Нет утренней доставки");
        To(w,57890);
        Check(w.State.People.All(p=>!p.Away),"Утренний рейс не вернул соседей");
        To(w,86401);
        Check(!d.Settled && d.Days==1 && d.Board && d.Heater && d.Routes==1 && d.Inside==0,"Следующая смена");
        Reload(w);
    }
    public static void Table()
    {
        var w=New();
        var s=w.State.Shop;
        void Make(Order order)
        {
            w.Submit(new Command { Actor=1,Kind=order,Version=s.Revision });
            w.Step();
            Check(w.State.Processed.Last().Accepted,"Отказ мастерской");
        }
        Make(Order.Furnish);
        Check(w.State.Funds==15000 && w.State.AvailableWood==4 && !s.InHall,"Неверный резерв стола");
        To(w,315);
        w=Reload(w);
        s=w.State.Shop;
        To(w,1400);
        Check(!s.Active && s.InHall && s.Sold==0 && w.State.Balance==15000 && w.State.Planks==4 &&
            w.State.People.Sum(p=>p.Wallet)==9000,"Нет стола в зале");
        var dismantle=Reload(w);
        Job(dismantle,4,Repair.Reclaim);
        dismantle.Submit(new Command { Actor=1,Kind=Order.Resell,Version=s.Revision },2);
        dismantle.Step();
        Check(!dismantle.State.Processed.Last().Accepted,"Стол одновременно разобран и продан");
        To(dismantle,2410);
        Check(dismantle.State.Planks==6 && !dismantle.State.Shop.InHall && dismantle.State.Balance==15000,"Неверная разборка");
        var serve=Reload(w);
        To(serve,6220);
        Check(serve.State.District.Rider(5).Warmth>63,"Пассажиры не пользуются новым столом");
        Make(Order.Resell);
        To(w,1520);
        w=Reload(w);
        To(w,2800);
        s=w.State.Shop;
        Check(!s.InHall && s.Sold==1 && w.State.Planks==4 && w.State.People.Sum(p=>p.Wallet)==12000 &&
            w.State.Balance==38000 && s.LastNet==23000,"Двойная зарплата или продажа");
    }
    public static void Cold()
    {
        var w=New();
        To(w,6850);
        Check(w.State.District.Inside>=1 && w.Climate.At(District.Hall)<7,"Температура во время дождя");
        To(w,12610);
        var d=w.State.District;
        Check(!d.Lit && d.Service==Service.Bypassed && d.Rider(5).Left && d.Seats<4,"Дождь не повлиял на ожидание");
        To(w,14500);
        Check(w.State.People.Count(p=>p.Away)==d.Seats,"Не все вышли на посадку");
        w=Reload(w);
        d=w.State.District;
        To(w,57610);
        Check(w.State.Balance==24000 && d.Routes==0,"Оплата без рейса");
        Reload(w);
    }
    public static void Race()
    {
        var w=New();
        var guest=new WorldState();
        void FrameAt(long last)
        {
            Wire<Frame>.Decode(Wire<Frame>.Encode(Frame.Capture(w.State,2,1,last,last<0?-1:guest.MapVersion))).Apply(guest);
        }
        FrameAt(-1);
        var a=new Command { Actor=2,Kind=Order.Answer,Index=1 };
        w.Submit(a,2);
        w.Submit(new Command { Actor=1,Kind=Order.Answer },1);
        w.Submit(a,2);
        w.Step();
        Job(w,4,Repair.Sign);
        FrameAt(District.First);
        Check(w.State.Processed.Count==3 && !w.State.Processed[1].Accepted && guest.Balance==42000 && guest.District.Kiosk
            && guest.AvailableWood==5 && guest.People.Count==10 && guest.Air.Count>0,"Неверный резерв/ответ в кооперативе");
        w.Submit(new Command { Actor=1,Kind=Order.TownWork,Index=(int)Repair.Sign });
        w.Step();
        Check(!w.State.Processed.Last().Accepted && w.State.AvailableWood==5,"Двойной ремонт");
        Send(w,Order.Stop,4);
        Check(w.State.AvailableWood==7 && !w.State.District.Board,"Отмена ремонта");
        To(w,4150);
        Say(w,1);
        Check(w.State.Find(6).Owner==1,"Наём");
        w.Submit(new Command { Actor=4,Kind=Order.BuildBed,At=new Cell(8,12),Index=2 });
        To(w,5200);
        Check(w.State.ExtraBeds.Count==1 && !w.State.ExtraBeds[0].Building,"Кровать для сменщика");
        w.Submit(new Command { Actor=6,Kind=Order.ClaimBed,Index=w.State.ExtraBeds[0].Key,Version=w.State.BedVersion });
        w.Step();
        Check(w.State.ExtraBeds[0].Resident==6,"Электрик не занял личное место");
        To(w,86500);
        Check(w.State.Find(6).Owner==2 && w.State.ExtraBeds[0].Resident==0,"Завершение найма и освобождение кровати");
        Reload(w);
    }
    public static void Interact()
    {
        var w=New();
        Send(w,Order.Talk,1,5);
        To(w,320);
        Check(w.State.District.Rider(5).Served && w.State.District.Rider(5).Support==4,"Разговор с кондуктором");
        Job(w,1,Repair.Salvage);
        To(w,1950);
        Job(w,1,Repair.Light);
        To(w,7500);
        Check(w.State.District.Lit,"Нет фонаря");
        To(w,8000);
        Check(!w.State.District.Lit,"Авария");
        Send(w,Order.Restock,2);
        Job(w,4,Repair.Generator);
        To(w,10600);
        Check(w.State.District.Lit && w.State.Spares==0,"Нет резервного питания");
        Check(Climate.Flow(10,30,3)==-Climate.Flow(30,10,3),"Утечка тепла");
        Reload(w);
    }
}
