using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Socium;

internal static class BedroomChecks
{
    static void Check(bool success,string detail)
    {
        if(!success) throw new Exception(detail);
    }
    static void Until(World w,Func<bool> done,int limit=3000)
    {
        while(limit-->0 && !done()) w.Step();
        Check(done(),"Таймаут спален "+w.State.Tick+" "+string.Join(" | ",w.State.People.Select(p=>p.At+" "+p.Thought)));
        Saves.Validate(w.State);
    }
    static World Copy(World w)
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        try { Saves.Save(path,w.State); return new World(Saves.Load(path)); }
        finally { File.Delete(path); }
    }
    static Command C(World w,Order kind,int actor=1,int index=0,Cell at=default) =>
        new Command { Kind=kind,Actor=actor,Version=w.State.BedVersion,Index=index,At=at };
    static void Act(World w,Command c,bool ok=true)
    {
        w.Submit(c);
        w.Step();
        var last=w.State.Processed.Last();
        Check(last.Id==c.Id && last.Accepted==ok,c.Kind+" "+last.Reason+" "+c.At);
        Saves.Validate(w.State);
    }
    static void SendFrame(World w,WorldState guest)
    {
        var f=Frame.Capture(w.State,2,1,guest.Tick==0?-1:guest.Tick,guest.MapVersion);
        Wire<Frame>.Decode(Wire<Frame>.Encode(f)).Apply(guest);
        Check(guest.BedVersion==w.State.BedVersion && guest.ExtraBeds.SequenceEqual(w.State.ExtraBeds) &&
            guest.Funds==w.State.Funds && guest.AvailableWood==w.State.AvailableWood,"Спальня у гостя");
    }

    public static void Build()
    {
        var w=new World(Yard.Shift());
        var at=new Cell(8,12);
        var work=C(w,Order.BuildBed,1,2,at);
        w.Submit(work);
        w.Submit(C(w,Order.BuildBed,4,2,at),2);
        w.Step();
        var guest=new WorldState();
        SendFrame(w,guest);
        var bed=w.State.ExtraBeds.Single();
        Check(w.State.Processed[0].Accepted && !w.State.Processed[1].Accepted && bed.Building &&
            guest.Funds==27500 && guest.Balance==32000 && guest.AvailableWood==5 && guest.Planks==8 &&
            !new Map(guest).Free(at) && !w.Grid.Free(bed.Head) && w.Grid.Free(bed.Side),"Резерв чертежа");
        Act(w,C(w,Order.MoveBed,4,2,at),false);
        Act(w,C(w,Order.BuildBed,4,2,at),false);
        Act(w,C(w,Order.Sleep,4,bed.Key),false);
        Check(w.Grid.BuildError(Edge.Between(bed.Foot,bed.Side),false)!=null,"Перекрыли подход");
        Until(w,()=>w.State.Find(1).Doing?.Stage==1);
        var cancel=Copy(w);
        Act(cancel,C(cancel,Order.Stop));
        SendFrame(cancel,guest);
        Check(guest.ExtraBeds.Count==0 && guest.AvailableWood==8 && guest.Funds==32000 &&
            new Map(guest).Free(at) && cancel.State.Ledger.Count==0,"Отмена сборки в пути");
        Until(w,()=>w.State.Find(1).Doing?.Elapsed>50);
        w=Copy(w);
        Until(w,()=>!w.State.ExtraBeds[0].Building);
        var s=w.State;
        w.Submit(work);
        w.Step();
        Check(s.Planks==5 && s.Balance==27500 && s.Ledger.Single().Operation==work.Id && s.Projects==0,"Платёж за сборку");
        guest=new WorldState();
        SendFrame(w,guest);
        w.Submit(C(w,Order.ClaimBed,2,bed.Key),2);
        w.Submit(C(w,Order.ClaimBed,4,bed.Key));
        w.Step();
        SendFrame(w,guest);
        Check(guest.ExtraBeds.Single().Resident==2 && !s.Processed.Last().Accepted,"Двойное назначение");
        Act(w,C(w,Order.Sleep,4,bed.Key),false);
        Act(w,C(w,Order.DismantleBed,4,bed.Key),false);
        Act(w,C(w,Order.ClaimBed,2,bed.Key));
        Act(w,C(w,Order.DismantleBed,1,bed.Key));
        Act(w,C(w,Order.Sleep,4,bed.Key),false);
        var interrupted=Copy(w);
        Act(interrupted,C(interrupted,Order.Stop));
        Check(interrupted.State.ExtraBeds.Count==1 && interrupted.State.Planks==5,"Прерван демонтаж");
        w=Copy(w);
        Until(w,()=>w.State.ExtraBeds.Count==0);
        SendFrame(w,guest);
        Check(guest.Planks==7 && guest.Funds==27500 && new Map(guest).Free(at),"Двойной возврат материала");
        Act(w,C(w,Order.Sleep,4,bed.Key),false);
    }

    public static void Rest()
    {
        var w=new World(Yard.Shift());
        var s=w.State;
        Act(w,new Command { Actor=1,Kind=Order.Contract,Version=s.Shop.Revision });
        Until(w,()=>s.Shop.Sold==1);
        Act(w,C(w,Order.Timber));
        // Hold the three residents for a repeatable comparison after actual construction.
        foreach(var p in s.People) p.Autonomous=false;
        Act(w,C(w,Order.Timber));
        var room=new Cell(2,8);
        Act(w,new Command { Actor=1,Kind=Order.Room,At=room,End=new Cell(3,9) });
        Until(w,()=>s.Projects==0);
        Act(w,C(w,Order.Cover,at:room));
        Until(w,()=>s.Projects==0);
        Act(w,C(w,Order.BuildBed,at:new Cell(3,8)));
        Until(w,()=>s.Projects==0);
        var bed=s.ExtraBeds.Single();
        Check(w.Grid.Sheltered(bed.Foot) && !w.Grid.SameRoom(bed.Foot,Workshop.Bench),"Комната с крышей");
        foreach(var p in s.People)
        {
            p.Autonomous=true;
            p.DecideAt=s.Tick+1;
            p.Energy=p.Id==1?85:20;
            p.LastGain=0;
            p.Satiety=70;
            p.NextBreak=s.Tick+2000;
        }
        Act(w,new Command { Actor=1,Kind=Order.Contract,Version=s.Shop.Revision });
        Check(s.Find(2).Doing?.BedKey==bed.Key && s.Find(4).Doing?.BedKey==0 &&
            s.Find(2).Doing.Why.Contains("Тихая") && s.Find(4).Doing.Kind==Order.Sleep,"Выбор спален под шум пилы");
        Act(w,C(w,Order.DismantleBed,1,bed.Key),false);
        Until(w,()=>s.Find(2).Doing?.Phase==Phase.Using && s.Find(4).Doing?.Noise>0);
        var copy=Copy(w);
        var guest=new WorldState();
        SendFrame(copy,guest);
        Check(guest.AtBed(bed.Key).Id==2 && guest.AtBed(0).Id==4,"Сон не передан гостю");
        var bad=Copy(w).State;
        bad.Find(2).Doing.BedKey=0;
        bad.Find(2).Doing.Target=bad.BedSide;
        bool rejected=false;
        try { Saves.Validate(bad); } catch(InvalidDataException) { rejected=true; }
        Check(rejected,"Двойная бронь в сохранении");
        Until(w,()=>s.Find(2).LastGain>0 && s.Find(4).LastGain>0);
        Until(copy,()=>copy.State.Tick==s.Tick);
        Check(Wire<WorldState>.Encode(s).SequenceEqual(Wire<WorldState>.Encode(copy.State)),"Загрузка во время сна");
        var quiet=s.Find(2);
        var loud=s.Find(4);
        var fact=s.Journal.Last(f=>f.Actor==2 && f.Change==quiet.LastGain);
        Check(quiet.LastGain==68 && quiet.LastLoss==0 && loud.LastGain<68 && loud.LastLoss>0 &&
            s.Journal.Single(f=>f.Id==fact.Cause).Cause==bed.Cause,"Причина спокойного сна");
        Console.WriteLine($"Две спальни. Нина +{quiet.LastGain}, Вадим +{loud.LastGain}, пила −{loud.LastLoss}.");
    }

    public static void WinterNight()
    {
        var w=new World(Terminus.Create());
        var s=w.State;
        var at=new Cell(14,8);
        Act(w,C(w,Order.BuildBed,1,0,at));
        Until(w,()=>s.Projects==0);
        int key=s.ExtraBeds.Single().Key;
        Act(w,C(w,Order.ClaimBed,1,key));
        var p=s.Find(1);
        p.Autonomous=false;
        Until(w,()=>s.Tick>=District.First+21000,22000);
        p.Energy=20;
        p.Comfort=30;
        p.Satiety=80;
        var manual=Copy(w);
        Act(w,C(w,Order.Resume));
        Check(p.Doing?.Kind==Order.Sleep && p.Doing.BedKey==0 && w.Climate.At(s.Bed)>w.Climate.At(at),
            "Холодная личная кровать предпочтена тёплой общей");
        Act(manual,C(manual,Order.Sleep,1,key));
        Until(manual,()=>manual.State.Find(1).LastGain>0);
        Until(w,()=>p.LastGain>0);
        var outside=manual.State.Find(1);
        Check(outside.LastCold>0 && outside.LastGain<p.LastGain &&
            manual.State.Journal.Exists(f=>f.Actor==1 && f.Text.Contains("Своя кровать, комфорт")),"Холод или личное место не влияют на сон");
        Console.WriteLine($"Мороз. Выбор жителя +{p.LastGain} сил, приказ лечь снаружи +{outside.LastGain}.");
    }

    public static void Controls()
    {
        foreach(var size in new[]{new Vector2(1366,768),new Vector2(1920,1080),new Vector2(2560,1080)})
        {
            using var g=new Game(Path.GetTempPath(),Yard.Shift());
            var s=g.State;
            var ui=new Canvas { Measure=(label,h,b)=>label.Length*h*.53f };
            var input=new InputFrame { Size=size };
            g.SpeedTo(0);
            g.Camera=new Orbit { Center=new Vector3(10.5f,.64f,12.5f),Height=8,Angle=.1f,Tilt=.88f };
            void Sync() => g.Frame(input,ui,0);
            void Click(Vector2 pos)
            {
                input.Mouse=pos;
                input.Left=true;
                Sync();
                input.Left=false;
                Sync();
            }
            void Press(string title)
            {
                var op=ui.Items.LastOrDefault(x=>x.Text==title);
                Check(op.Text!=null,"Нет кнопки "+title+" "+size+" "+g.Message);
                Click(new Vector2(op.X,op.Y+5)*ui.Scale);
            }
            Sync();
            Press("Строить");
            Press("+ Кровать");
            input.ToggleRoof=true;
            Sync();
            input.ToggleRoof=false;
            Press("Повернуть   /   R");
            Check(!g.Roof && g.BedRotation==2,"Поворот кнопкой и клавишей");
            Click(g.Project(8.5f,0,12.5f));
            Check(g.Server.Pending==1 && g.Tool==Order.None,"Нет проекта "+g.PreviewError);
            g.Server.Step();
            Until(g.Server,()=>s.ExtraBeds.Count==1 && !s.ExtraBeds[0].Building);
            Sync();
            Check(g.Stage.Parts.Count(x=>x.Name=="Bed")==2,"Потеря модели");
            void Head()=>Click(g.Project(8.5f,.56f,11.5f));
            Head();
            Press("Закрепить · Лев");
            g.Server.Step();
            Head();
            Press("Поспать");
            g.Server.Step();
            Check(s.AtBed(s.ExtraBeds.Single().Key)?.Id==1,"Нажатие по второй кровати");
            Until(g.Server,()=>s.Find(1).Doing?.Phase==Phase.Using && s.Find(2).Doing?.Phase==Phase.Using);
            for(int i=0;i<50;i++) { g.Server.Step(); g.Frame(input,ui,.05f); }
            var head=g.Stage.Parts.First(x=>x.Name=="Head0").Matrix;
            Check(Math.Abs(head.M41-8.5f)<.4f && Math.Abs(head.M43-11.5f)<.45f,"Голова должна оказаться на подушке");
            Check(ui.Items.Any(x=>x.Text=="Спит"),"Не виден отдых");
        }
    }
}
