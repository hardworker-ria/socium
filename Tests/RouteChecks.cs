using System;
using System.IO;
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
        To(w,57610);
        Check(w.State.Balance==cash+14000 && w.State.Planks==wood+4,"Нет утренней доставки");
        To(w,86401);
        Check(!d.Settled && d.Days==1 && d.Board && d.Heater && d.Routes==1 && d.Inside==0,"Следующая смена");
        Reload(w);
    }
    public static void Cold()
    {
        var w=New();
        To(w,6850);
        Check(w.State.District.Inside>=1 && w.Climate.At(District.Hall)<7,"Температура во время дождя");
        To(w,12610);
        var d=w.State.District;
        Check(!d.Lit && d.Service==Service.Bypassed && d.Rider(5).Left && d.Seats<4,"Дождь не повлиял на ожидание");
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
        To(w,86500);
        Check(w.State.Find(6).Owner==2,"Завершение найма");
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
