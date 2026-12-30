using System;
using System.IO;
using System.Linq;
using Socium;

internal static class FoodStorageChecks
{
    static void Check(bool success,string what)
    { if(!success) throw new Exception(what); }

    static void Refuses(Action action)
    {
        try { action(); }
        catch(InvalidOperationException) { return; }
        throw new Exception("Недопустимая операция склада принята");
    }

    public static void FoodLots()
    {
        var f=new Pantry();
        Refuses(()=>f.Add(0));
        Refuses(()=>f.Add(-1));
        Refuses(()=>f.Add(Pantry.Capacity+1));
        Refuses(f.TakeMeal);
        Refuses(f.TakeDelivery);
        Check(f.Quantity==0 && f.Revision==0,"Отказ изменил кладовую");
        f.Add(3);
        f.Add(5);
        Refuses(()=>f.Add(Pantry.Capacity-f.Quantity+1));
        f.Lots[0].Exposure=Pantry.Limit-1;
        f.Booked=true;
        f.Temperature=20;
        int revision=f.Revision;
        f.TakeMeal();
        Check(f.Lots[0].Count==2 && f.Lots[0].Exposure==Pantry.Limit-1 &&
            f.Lots[1].Count==5 && f.Lots[1].Exposure==0 && f.Revision==revision+1,
            "Нарушена очередь партий");
        revision=f.Revision;
        Check(f.Chill(20,false,1)==2 && f.Quantity==5 && f.Available==1 &&
            f.Reserve==4 && f.Spoiled==2 && f.Revision==revision+1,
            "Частичная порча не должна отменять достаточный резерв");
        double exposure=f.Lots[0].Exposure;
        f.Chill(4,true,600);
        Check(f.Lots[0].Exposure>=exposure && f.Temperature<20 &&
            f.Quantity==5 && f.Reserve==4,"Охлаждение сбросило порчу или резерв");
        var delivery=Wire<Pantry>.Decode(Wire<Pantry>.Encode(f));
        f.TakeMeal();
        revision=f.Revision;
        Refuses(f.TakeMeal);
        Refuses(()=>f.Take(2));
        Check(f.Quantity==4 && f.Available==0 && f.Revision==revision && f.Booked,
            "Съедена зарезервированная порция");
        f.Lots[0].Exposure=Pantry.Limit-1;
        f.Temperature=20;
        Check(f.Chill(20,false,1)==4 && f.Quantity==0 && f.Available==0 && !f.Booked &&
            f.Reserve==0 && f.Spoiled==6 && f.Revision==revision+1,
            "Порча последней партии не отменила резерв");
        Refuses(f.TakeDelivery);
        revision=delivery.Revision;
        delivery.TakeDelivery();
        Check(delivery.Quantity==1 && !delivery.Booked && delivery.Reserve==0 &&
            delivery.Available==1 && delivery.Revision==revision+1,"Доставка должна забрать ровно четыре порции");

        var w=Fixture();
        var state=w.State;
        var food=state.District.Food;
        state.Tick=District.First+13709;
        food.Booked=true;
        food.Temperature=20;
        food.Lots[0].Exposure=Pantry.Limit-1;
        revision=food.Revision;
        w.Step();
        Check(state.Pies==3 && food.Quantity==state.Pies && food.Spoiled==2 &&
            !food.Booked && food.Reserve==0 && food.Revision==revision+1,
            "Резерв посёлка не отменён после порчи одной партии");
        Saves.Validate(state);
    }

    static World Fixture(bool legacy=false,bool doorBlocked=false)
    {
        var s=Terminus.Create();
        s.Tick=District.First+13700;
        foreach(var p in s.People) if(p.Owner==1) p.Autonomous=false;
        s.District.Service=Service.Running;
        s.Stock=0;
        s.DoorBlocked=doorBlocked;
        s.Pies=5;
        if(!legacy)
        {
            s.District.Food.Add(2);
            s.District.Food.Add(3);
        }
        Saves.Validate(s);
        if(legacy)
        {
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
            try
            {
                Saves.Save(path,s);
                return new World(Saves.Load(path));
            }
            finally { File.Delete(path); }
        }
        return new World(s);
    }

    static Command C(int actor,Order kind,int revision=0,int index=0,bool append=false) =>
        new Command { Actor=actor,Kind=kind,Version=revision,Index=index,Append=append };

    static World Reload(World w)
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        try
        {
            Saves.Save(path,w.State);
            return new World(Saves.Load(path));
        }
        finally { File.Delete(path); }
    }

    public static void QueuedMeals()
    {
        var migrated=Fixture(true);
        var legacy=migrated.State.District.Food;
        Check(legacy.Quantity==5 && legacy.Lots.Count==1 && legacy.Available==5,
            "Старые запасы не восстановлены");

        var w=Fixture();
        var s=w.State;
        var f=s.District.Food;
        var person=s.Find(1);
        w.Submit(new Command { Actor=1,Kind=Order.Walk,At=new Cell(18,6) });
        w.Step();
        Check(s.Processed.Last().Accepted && person.Doing?.Kind==Order.Walk,
            "Не началась ходьба");
        var queued=C(1,Order.ServePie,f.Revision,append:true);
        w.Submit(queued);
        w.Step();
        Check(s.Processed.Last().Accepted && person.Doing?.Kind==Order.Walk &&
            person.Queue.Count==1 && person.Queue[0].Id==queued.Id && s.Stock==0 &&
            s.Pies==5 && f.Available==5,"Команда в очереди преждевременно взяла порцию");
        var resumed=Reload(w);
        var stale=Reload(w);
        var direct=Reload(w);

        // A normal (non-Shift) command replaces the pending queue like Eat.
        direct.Submit(C(1,Order.ServePie,direct.State.District.Food.Revision));
        direct.Step();
        Check(direct.State.Processed.Last().Accepted && direct.State.Find(1).Queue.Count==0 &&
            direct.State.Stock==1 && direct.State.Pies==4 &&
            direct.State.Find(1).Doing?.Kind==Order.Eat,"Прямой приказ не заменил очередь");

        for(int i=0;i<1000 && resumed.State.Stock==0;i++) resumed.Step();
        Check(resumed.State.Stock==1 && resumed.State.Pies==4 && resumed.State.District.Food.OnPlate &&
            resumed.State.District.Food.Quantity==4 && resumed.State.Find(1).Doing?.Kind==Order.Eat &&
            resumed.State.Find(1).Queue.Count==0,"Пирожок не выдан после загрузки очереди");
        Saves.Validate(resumed.State);

        var sf=stale.State.District.Food;
        int rev=sf.Revision;
        stale.Submit(C(2,Order.Pack,rev,1),2);
        stale.Submit(C(4,Order.ServePie,rev),1);
        stale.Step();
        Check(stale.State.Processed[stale.State.Processed.Count-2].Accepted &&
            !stale.State.Processed.Last().Accepted && sf.Reserve==4 && stale.State.Pies==5,
            "Устаревшая команда обошла резерв");
        for(int i=0;i<1000 && stale.State.Find(1).Queue.Count!=0;i++) stale.Step();
        Check(stale.State.Find(1).Queue.Count==0 && stale.State.Stock==0 &&
            stale.State.Pies==5 && sf.Available==1,"Устаревшая команда из очереди сняла порцию");

        rev=sf.Revision;
        stale.Submit(C(1,Order.ServePie,rev),1);
        stale.Submit(C(2,Order.ServePie,rev),2);
        stale.Step();
        Check(stale.State.Processed[stale.State.Processed.Count-2].Accepted &&
            !stale.State.Processed.Last().Accepted && stale.State.Stock==1 &&
            sf.Reserve==4 && sf.Available==0 && sf.Quantity==stale.State.Pies &&
            stale.State.Pies==4,"Два клиента получили одну порцию или сняли резерв");
        Saves.Validate(stale.State);
    }

    public static void SleepBeforeFood()
    {
        var w=Fixture();
        var s=w.State;
        var resident=s.Find(1);
        resident.Autonomous=true;
        resident.DecideAt=s.Tick;
        resident.Energy=10;
        resident.Satiety=25;
        int revision=s.District.Food.Revision;
        w.Step();
        Check(resident.Doing?.Kind==Order.Sleep && s.Stock==0 && !s.District.Food.OnPlate &&
            s.Pies==5 && s.District.Food.Quantity==5 && s.District.Food.Revision==revision,
            "Перед сном без причины выдана еда");
        Saves.Validate(s);

        var blocked=Fixture(doorBlocked:true);
        var bs=blocked.State;
        var food=bs.District.Food;
        revision=food.Revision;
        blocked.Submit(C(1,Order.ServePie,revision));
        blocked.Step();
        Check(!bs.Processed.Last().Accepted && bs.Stock==0 && bs.Pies==5 && food.Revision==revision,
            "Недоступный стол забрал порцию");
        var hungry=bs.Find(1);
        hungry.Autonomous=true;
        hungry.DecideAt=bs.Tick;
        hungry.Satiety=20;
        hungry.Energy=60;
        blocked.Step();
        Check(hungry.Doing==null && hungry.Blocked && bs.Stock==0 && !food.OnPlate &&
            bs.Pies==5 && food.Revision==revision,"Автономия достала еду без доступного стола");
        Saves.Validate(bs);
    }
}
