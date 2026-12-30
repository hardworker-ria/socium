using System;
using System.IO;
using System.Linq;
using Socium;

internal static class Winter
{
    static void Check(bool success,string what)
    { if(!success) throw new Exception(what); }
    static void Through(World sim,long time)
    { while(sim.State.Tick<District.First+time) sim.Step(); }
    static World Copy(World world)
    {
        var s=Wire<WorldState>.Decode(Wire<WorldState>.Encode(world.State));
        Saves.Validate(s);
        return new World(s);
    }
    static Command C(int actor,Order kind,int index=0,int revision=0) =>
        new Command { Actor=actor,Kind=kind,Index=index,Version=revision };
    static void Act(World sim,Command command)
    {
        sim.Submit(command);
        sim.Step();
        var result=sim.State.Processed.Last();
        Check(result.Accepted,result.Reason);
    }
    static World Night()
    {
        var w=Terminus.Create();
        foreach(var p in w.People) if(p.Owner==1) p.Autonomous=false;
        w.District.Backup=true;
        w.District.Light=true;
        w.District.Parts=1;
        var sim=new World(w);
        Act(sim,C(2,Order.TownWork,(int)Repair.Insulate));
        Through(sim,17000);
        Check(w.District.Insulated && w.District.Lit && w.Planks==4 && !w.District.Circuit.Radiator,"Причина отключения отопления");
        return sim;
    }
    public static void Sleep()
    {
        var cold=Night();
        var hot=Copy(cold);
        var jacket=Copy(cold);
        Act(jacket,C(1,Order.Outfit));
        Act(hot,C(1,Order.PowerPriority,1));
        hot.Submit(C(2,Order.PowerPriority,0),2);
        hot.Step();
        Check(!hot.State.Processed.Last().Accepted && !hot.State.District.Lit && hot.State.District.Circuit.Radiator,"Два переключения");
        (double temp,int gain) Rest(World sim)
        {
            Through(sim,32500);
            var p=sim.State.Find(1);
            // Equal fatigue isolates the effect of exposure and the warm outfit.
            p.Energy=20;
            Act(sim,C(1,Order.Sleep));
            Through(sim,32860);
            sim=Copy(sim);
            Through(sim,33500);
            p=sim.State.Find(1);
            Check(p.Doing==null && p.LastGain>0,"Не добрался до кровати");
            return (sim.Climate.At(sim.State.Bed),p.LastGain);
        }
        var a=Rest(cold);
        var b=Rest(hot);
        var c=Rest(jacket);
        Console.WriteLine($"Ночь. Без отопления {a.temp:0.0} °C, сон +{a.gain}. В свитере +{c.gain}. С батареей {b.temp:0.0} °C, сон +{b.gain}.");
        Check(a.temp<0 && b.temp>16 && b.gain==68 && a.gain<c.gain && c.gain<b.gain,"Тепло и качество сна");
        Act(cold,C(4,Order.Eat));
        Through(cold,33900);
        Act(cold,C(4,Order.TownWork,(int)Repair.GridRepair));
        Through(cold,36300);
        var circuit=cold.State.District.Circuit;
        Check(circuit.Radiator && circuit.Street && circuit.Used==3080 && cold.State.Spares==0,"Восстановление сети "+cold.State.Find(4).Thought);
    }
    public static void Divide()
    {
        var sim=new World(Terminus.Create());
        var w=sim.State;
        double Heat()=>w.Air.Sum(a=>a.Celsius*a.Volume);
        var hall=District.Hall;
        var bed=w.Bed;
        var first=sim.Climate.At(bed);
        double total=Heat();
        Check(Climate.Flow(first,first,4)==0,"Ненулевой поток");
        for(int z=11;z<=15;z++) w.Walls.Add(new Edge(new Cell(12,z),true));
        sim.Grid.Rebuild();
        sim.Climate.Rebuild(sim.Grid);
        Check(!sim.Grid.SameRoom(bed,Rules.Table) && sim.Climate.At(bed)==first && Math.Abs(Heat()-total)<1e-8,"Разделение комнаты");
        sim.Climate.Step(2000);
        Check(sim.Climate.At(bed)<first && sim.Climate.At(bed)<sim.Climate.At(Rules.Table),"Потери через стену");
        total=Heat();
        w.Walls.Remove(new Edge(new Cell(12,13),true));
        sim.Grid.Rebuild();
        sim.Climate.Rebuild(sim.Grid);
        Check(sim.Grid.SameRoom(bed,Rules.Table) && Math.Abs(Heat()-total)<1e-8,"Энергия при слиянии");
        var test=Copy(sim);
        var visitor=test.State.Find(1);
        visitor.At=new Cell(19,9);
        visitor.Next=new Cell(20,9);
        visitor.Stride=1;
        test.State.Air.Find(a=>test.Grid.SameRoom(a.Anchor,hall)).Celsius=34;
        var shut=Copy(sim);
        shut.State.Air.Find(a=>shut.Grid.SameRoom(a.Anchor,hall)).Celsius=34;
        test.Climate.Step(10);
        shut.Climate.Step(10);
        Check(test.Climate.At(hall)<shut.Climate.At(hall),"Открытая дверь");
        var heater=new World(Terminus.Create());
        Act(heater,C(1,Order.TownWork,(int)Repair.Radiator));
        Through(heater,600);
        Check(heater.State.District.HeaterAt==heater.State.Bed,"Монтаж радиатора");
    }
    public static void Food()
    {
        var s=Terminus.Create();
        s.Tick=District.First+13700;
        foreach(var p in s.People) if(p.Owner==1) p.Autonomous=false;
        var d=s.District;
        d.Service=Service.Running;
        d.Outage=d.Backup=d.Light=d.Board=d.Insulated=true;
        var w=new World(s);
        Act(w,C(1,Order.TownWork,(int)Repair.Kitchen));
        Through(w,15000);
        Check(s.Pies==5 && s.Balance==22000 && d.Circuit.Fridge,"Выпечка");
        int rev=d.Food.Revision;
        Act(w,C(1,Order.Pack,1,rev));
        w.Submit(C(2,Order.Pack,1,rev),2);
        w.Step();
        Check(!s.Processed.Last().Accepted && d.Food.Reserve==4,"Конкурирующие заказы");
        var meal=Copy(w);
        Act(meal,C(1,Order.Eat));
        Through(meal,15450);
        Act(meal,new Command { Actor=1,Kind=Order.Walk,At=new Cell(11,14) });
        Act(meal,C(2,Order.ServePie,0,meal.State.District.Food.Revision));
        Through(meal,16000);
        Check(meal.State.Pies==4 && !meal.State.District.Food.OnPlate && meal.State.Stock==0,"Пирожок не съеден "+meal.State.Find(2).Thought);
        meal.Submit(C(2,Order.ServePie,0,meal.State.District.Food.Revision));
        meal.Step();
        Check(!meal.State.Processed.Last().Accepted && meal.State.Pies==4,"Съеден чужой заказ");
        var warm=Copy(w);
        Act(warm,C(1,Order.PowerPriority,1));
        Through(warm,17800);
        double exposure=warm.State.District.Food.Lots[0].Exposure;
        var repair=Copy(warm);
        Check(exposure>0 && repair.State.District.Food.Lots[0].Exposure==exposure,"Сброс истории при загрузке");
        Act(repair,C(1,Order.Restock));
        Act(repair,C(1,Order.TownWork,(int)Repair.GridRepair));
        Through(w,57610);
        Through(warm,57610);
        Through(repair,57610);
        Check(d.Food.Delivered==1 && s.Pies==1 && s.Balance==47500 && d.Food.Paid,"Утренний заказ");
        Check(warm.State.Pies==0 && warm.State.District.Food.Spoiled==5 && !warm.State.District.Food.Booked &&
            warm.State.Balance==36000,"Нет порчи при потере питания");
        Check(repair.State.District.Food.Paid && repair.State.Pies==1 && repair.State.Balance==40000,
            "Ремонт до срока не помог "+repair.State.District.Food.Spoiled+" "+repair.State.Find(1).Thought);
        var again=Copy(w);
        Through(again,86500);
        Check(again.State.District.Reputation==2 && !again.State.District.Food.Paid &&
            again.State.Ledger.Count(x=>x.Description=="Завтрак для больницы")==1,"Следующий вечер или двойная оплата");
    }
    public static void Persistence()
    {
        var sim=Night();
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        try
        {
            Saves.Save(path,sim.State);
            var restored=Saves.Load(path);
            Check(restored.District.Circuit.Street && restored.Air.Count>1,"Нет данных сети");
            void Bad()
            {
                try { Saves.Validate(restored); }
                catch(InvalidDataException) { return; }
                throw new Exception("Принят повреждённый слот");
            }
            var a=restored.Air[0];
            a.Celsius=double.NaN;
            Bad();
            a.Celsius=12;
            restored.District.Neighbours[0].Seat=12;
            Bad();
        }
        finally { File.Delete(path); }
    }
}
