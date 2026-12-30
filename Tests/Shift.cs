using System;
using System.IO;
using System.Numerics;
using System.Linq;
using Socium;

internal static class Shift
{
    static void Check(bool success,string text)
    {
        if(!success) throw new Exception(text);
    }
    static World New() => new World(Yard.Shift());
    static Command C(Order kind,int id=1,int index=0) => new Command { Kind=kind,Actor=id,Index=index };
    static void Step(World w,int n=1)
    {
        for(int i=0;i<n;++i) { w.Step(); Saves.Validate(w.State); }
    }
    static void Until(World w,Func<bool> done,int max=2000)
    {
        while(!done() && max-->0) Step(w);
        var s=w.State;
        if(!done()) throw new Exception("Таймаут "+s.Tick+" "+s.Shop.Step+" "+string.Join(" | ",s.People.Select(p=>$"{p.At} {p.Doing?.Kind} {p.Thought}")));
    }
    static World Copy(World w)
    {
        string save=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        Saves.Save(save,w.State);
        var copy=new World(Saves.Load(save));
        File.Delete(save);
        return copy;
    }

    public static void Sale()
    {
        var w=New();
        var s=w.State;
        var cmd=C(Order.Contract);
        w.Submit(cmd);
        w.Submit(C(Order.Contract),2);
        Step(w);
        Check(s.AvailableWood==5 && s.Processed[0].Accepted && !s.Processed[1].Accepted,"Конкуренция за заказ");
        Until(w,()=>s.Shop.Progress>=12500);
        var clone=Copy(w);
        Until(w,()=>s.Shop.Step==JobStep.Deliver);
        var late=Copy(w);
        Until(w,()=>s.Shop.Sold==1);
        Check(s.Balance==49000 && s.Shop.CustomerSpent==26000 && s.Planks==5 && s.Ledger.Count==3,"Касса и доски");
        Check(s.Find(1).Wallet==6000 && s.Find(4).Wallet==3000,"Зарплата");
        foreach(var other in new[]{clone,late})
        {
            Step(other,(int)(s.Tick-other.State.Tick));
            Check(Wire<WorldState>.Encode(other.State).SequenceEqual(Wire<WorldState>.Encode(s)),"Загрузка и продолжение");
        }
        w.Submit(cmd);
        Step(w);
        Check(!s.Shop.Active && s.Ledger.Count==3,"Двойная продажа");
        w.Submit(C(Order.Timber));
        Step(w);
        Check(s.AvailableWood==11 && s.Balance==39400 && s.Seller==9600,"Закупка");
        var repeat=C(Order.Contract);
        repeat.Version=s.Shop.Revision;
        w.Submit(repeat);
        Until(w,()=>s.Shop.Sold==2);
        Check(s.Planks==8 && s.Ledger.Count==7,"Повторный заказ");
    }

    public static void Halt()
    {
        var w=New();
        var s=w.State;
        w.Submit(C(Order.Contract));
        Until(w,()=>s.Shop.Step==JobStep.Supply && s.Find(4).Stride>0);
        var drop=s.Find(4).Next;
        w.Submit(C(Order.Stop,4));
        w.Submit(C(Order.Stop,1));
        w.Submit(C(Order.Stop,2));
        Step(w);
        Check(s.Shop.Cargo==drop && s.Shop.Dropped && s.AvailableWood==5 && s.Planks==5,"Груз не исчез");
        Step(w,1270);
        w.Submit(C(Order.Resume,4));
        w.Submit(C(Order.Resume,1));
        Until(w,()=>s.Shop.Sold==1);
        Check(s.Balance==38600 && s.Planks==5 && s.Shop.LastNet==6600,"Просрочка без повторного списания");
    }

    public static void Insulation()
    {
        World Make(bool barrier,bool quiet)
        {
            var game=New();
            var state=game.State;
            if(barrier)
            {
                game.Submit(C(Order.Partition));
                Step(game);
                Check(state.AvailableWood==3 && state.Funds==24500,"Пакетный резерв");
                Until(game,()=>state.Projects==0);
                Check(state.Planks==3 && state.Doors.Count==1 && game.Grid.RoomArea(state.Bed)==15,"Спальня с дверью");
                Check(game.Grid.Path(Rules.Depot,game.Grid.Use(Order.Sleep,default),new System.Collections.Generic.List<Cell>()),"Нет прохода к кровати");
                var frame=Wire<Frame>.Decode(Wire<Frame>.Encode(Frame.Capture(state,2,1,-1,-1)));
                var view=new WorldState();
                frame.Apply(view);
                Check(view.Doors.Count==1 && view.Shop.Lead==1 && new Map(view).RoomArea(view.Bed)==15,"Карта гостя");
            }
            var control=Yard.Shift();
            control.Walls=state.Walls;
            control.Doors=state.Doors;
            control.Planks=state.Planks;
            var w=new World(control);
            if(quiet) w.Submit(C(Order.Quiet,1,1));
            w.Submit(C(Order.Contract));
            Until(w,()=>control.Shop.Sold==1 && control.Find(2).LastGain>0);
            return w;
        }
        var a=Make(false,false);
        var b=Make(true,false);
        var c=Make(false,true);
        var tired=a.State.Find(2);
        var rested=b.State.Find(2);
        Console.WriteLine($"Сон +{tired.LastGain} / +{rested.LastGain} / +{c.State.Find(2).LastGain}. Продажа {a.State.Tick} / {b.State.Tick} / {c.State.Tick}");
        Check(tired.LastNoise>0 && tired.LastLoss>0 && tired.WorkRate(a.State.Tick)<rested.WorkRate(b.State.Tick),"Шум и темп");
        Check(rested.LastGain==68 && c.State.Find(2).LastGain==68 && c.State.Tick>a.State.Tick,"Тишина должна стоить времени");
    }

    public static void Plans()
    {
        var w=New();
        var s=w.State;
        w.Submit(new Command { Actor=1,Kind=Order.Room,At=new Cell(2,8),End=new Cell(3,9) });
        Step(w);
        Check(s.Projects==8 && s.AvailableWood==0,"Восемь рёбер");
        w.Submit(C(Order.Contract,4));
        Step(w);
        Check(!s.Processed.Last().Accepted,"Двойной резерв дерева");
        Until(w,()=>s.Planks==6);
        var other=Copy(w);
        other.Submit(new Command { Actor=4,Kind=Order.Remove,At=new Cell(2,9),Vertical=true });
        Step(other);
        Check(other.State.AvailableWood==6 && other.State.Balance==29000,"Отмена возвращает только остаток");
        Until(w,()=>s.Projects==0);
        var room=new Cell(2,8);
        Check(!w.Grid.Sheltered(room) && w.Grid.RoomArea(room)==4 && s.Doors.Count==1,"Замкнутый контур без крыши");
        w.Submit(new Command { Actor=1,Kind=Order.Remove,At=s.Doors[0].At });
        Step(w);
        Check(w.Grid.RoomArea(room)==0 && s.Planks==1,"Демонтаж двери");
        w.Submit(new Command { Actor=1,Kind=Order.Plan,At=Rules.Door.At });
        Step(w);
        Check(!s.Processed.Last().Accepted,"Блокировка выхода");
    }

    public static void Talk()
    {
        var w=New();
        var s=w.State;
        w.Submit(C(Order.Talk,1,2));
        Step(w);
        Check(!s.Processed.Last().Accepted,"Уставший может отказать");
        w.Submit(C(Order.Talk,1,4));
        Step(w,40);
        var other=Copy(w);
        other.Submit(C(Order.Stop,4));
        Step(other);
        Check(other.State.Find(1).Doing==null && other.State.Find(4).Doing==null,"Оба освободились");
        Until(w,()=>s.Find(4).Social>66);
        Check(s.Find(1).Trust(4)>40 && s.Find(4).Trust(1)>40 && s.Find(1).WorkRate(s.Tick)==125,"Взаимная поддержка");
        w.Submit(C(Order.Talk,1,4));
        Step(w);
        Check(!s.Processed.Last().Accepted,"Нельзя спамить");
        Step(w,905);
        Check(s.Find(1).WorkRate(s.Tick)==100,"Временный эффект");
    }
    public static void Roof()
    {
        var w=New();
        var s=w.State;
        var room=new Cell(2,8);
        w.Submit(C(Order.Timber));
        w.Submit(new Command { Actor=1,Kind=Order.Room,At=room,End=new Cell(3,9) });
        Step(w);
        Until(w,()=>s.Projects==0);
        Check(s.AvailableWood==6 && !w.Grid.Sheltered(room),"Участок остался без крыши");
        w.Submit(new Command { Actor=1,Kind=Order.Cover,At=room });
        w.Submit(new Command { Actor=4,Kind=Order.Cover,At=room });
        Step(w);
        Check(s.AvailableWood==5 && !s.Processed.Last().Accepted,"Двойная кровля");
        Until(w,()=>s.Find(1).Doing?.Kind==Order.Work);
        w=Copy(w);
        s=w.State;
        Until(w,()=>s.Projects==0);
        Check(s.Cover.Count==4 && s.AvailableWood==5 && w.Grid.Sheltered(room),"Покрытие");
        w.Submit(new Command { Kind=Order.MoveBed, Actor=4, At=new Cell(3,8) });
        Step(w);
        Check(s.Bed==new Cell(3,8),"Нельзя перенести кровать");
        var guest=new WorldState();
        Wire<Frame>.Decode(Wire<Frame>.Encode(Frame.Capture(s,2,1,-1,-1))).Apply(guest);
        Check(new Map(guest).Sheltered(s.Bed),"Крыша у гостя");
        var p=s.Find(4);
        p.Energy=20;
        w.Submit(new Command { Kind=Order.Sleep,Actor=4,Version=s.BedVersion });
        Until(w,()=>p.LastGain==68);
        w.Submit(new Command { Kind=Order.Remove,Actor=4,At=new Cell(4,9),Vertical=true });
        Step(w);
        Check(!w.Grid.Sheltered(s.Bed),"Снос стены открыл комнату");
    }

    public static void Household()
    {
        var w=New();
        var s=w.State;
        s.Stock=0;
        var lev=s.Find(1);
        lev.Satiety=10;
        Until(w,()=>s.FruitAt>0);
        Check(lev.Satiety==48 && s.Balance==32000,"Голод и сад");
        w.Submit(C(Order.PickFruit,4));
        Step(w);
        Check(!s.Processed.Last().Accepted,"Повторный урожай");
        w.Submit(C(Order.Contract));
        Until(w,()=>s.Shop.Sold==1);
        var salary=s.People.First(p=>p.Wallet>0);
        int amount=(int)salary.Wallet;
        int balance=s.Balance;
        var cmd=C(Order.Contribute,salary.Id);
        cmd.Version=amount;
        w.Submit(cmd);
        w.Submit(cmd);
        Step(w);
        Check(salary.Wallet==0 && s.Balance==balance+amount,"Передача заработка дважды");
    }

    public static void TimeOfDay()
    {
        var slot=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        using var g=new Game(slot,Yard.Shift());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h*.53f };
        var f=new InputFrame { Size=new Vector2(1366,768) };
        void WaitFor(long tick)
        {
            g.WaitUntilChange();
            for(int i=0;i<130 && g.Waiting;i++) g.Frame(f,ui,.05f);
            Check(g.State.Tick==tick,"Часы остановились на "+g.State.Tick);
            Saves.Validate(g.State);
        }
        WaitFor(180);
        Check(g.State.Roof.State==Reply.Open,"Окно ответа пропущено");
        g.Send(Order.Accept);
        g.Frame(f,ui,.05f);
        WaitFor(46800);
        Check(Rules.Daylight(g.State.Tick)==0 && g.State.Roof.State==Reply.Kept,"Ночная смена и обещание");
        WaitFor(86400);
        Check(Rules.Daylight(g.State.Tick)==1 && g.State.Journal.Any(e=>e.Text.Contains("поддерживает")),"Нет самостоятельного общения");
        Check(g.State.People.All(p=>p.Satiety>0),"Голодание во время ожидания");
        Directory.Delete(slot,true);
    }

    public static void Orders()
    {
        for(int i=1;i<=40;i++)
        {
            var state=Roster.Create(4931*i,new[]{101,102,103});
            var w=new World(state);
            for(int j=0;j<3;j++)
            {
                var job=C(Order.Contract,101+j);
                job.Version=state.Shop.Revision;
                w.Submit(job);
                Step(w);
                Check(state.Shop.Active,"Заказ не принят");
                try { Until(w,()=>state.Shop.Sold==j+1,4300); }
                catch(Exception e) { foreach(var note in state.Journal.TakeLast(65)) Console.WriteLine($"{note.Tick}   {note.Actor}   {note.Text}"); throw new Exception($"Заказ {j+1}, seed {state.Seed}. {e.Message}"); }
                Check(state.Planks==20-3*(j+1) && state.Ledger.Count==3*(j+1),"Нарушение баланса");
            }
        }
    }

    public static void Corridor()
    {
        var s=Yard.Shift();
        var a=s.Find(1);
        var b=s.Find(4);
        a.Next=a.At=new Cell(3,3);
        b.Next=b.At=new Cell(7,3);
        Cell pocket=new Cell(5,4);
        var hall=Enumerable.Range(2,7).Select(x=>new Cell(x,3)).Append(pocket).ToList();
        foreach(var c in hall)
            foreach(var dir in Rules.Directions)
            {
                var adjacent=c.Offset(dir.X,dir.Z);
                if(!hall.Contains(adjacent)) s.Walls.Add(Edge.Between(c,adjacent));
            }
        var w=new World(s);
        w.Submit(new Command { Kind=Order.Walk,Actor=a.Id,At=new Cell(8,3) });
        w.Submit(new Command { Kind=Order.Walk,Actor=b.Id,At=new Cell(2,3) });
        Until(w,()=>a.At==new Cell(8,3) && b.At==new Cell(2,3),450);
        Check(s.Journal.Any(e=>e.Text.Contains("Уступаю")),"Манёвр не потребовался");
    }

    public static void Grudge()
    {
        var w=New();
        var s=w.State;
        w.Submit(C(Order.Contract));
        Until(w,()=>s.Shop.Sold>0);
        Person nina=s.Find(2), lev=s.Find(1);
        Check(nina.Upset(1,s.Tick) && !lev.Upset(2,s.Tick) && nina.Trust(1)<40,"Ответственность за шум");
        int personal=nina.Trust(1);
        w.Submit(C(Order.Talk,1,2));
        Step(w);
        Check(!s.Processed.Last().Accepted && s.Processed.Last().Reason.Contains("пилы"),"Обиды не влияют на разговор");
        w.Submit(C(Order.Apologize,1,2));
        Step(w,38);
        w=Copy(w);
        s=w.State;
        nina=s.Find(2);
        Until(w,()=>s.Shop.Quiet);
        Check(!nina.Upset(1,s.Tick) && nina.Trust(1)==personal+12 && nina.LastGain==36,"Эффект извинения");
        w.Submit(C(Order.Apologize,1,2));
        Step(w);
        Check(!s.Processed.Last().Accepted,"Повторное примирение");
    }

    public static void Neighbor()
    {
        var w=New();
        Step(w,180);
        var later=Copy(w);
        var paid=C(Order.PaidHelp);
        paid.Version=1;
        var delay=C(Order.Postpone);
        delay.Version=1;
        w.Submit(paid);
        w.Submit(delay,2);
        Step(w,3);
        Check(w.State.Roof.Fee==8000 && !w.State.Processed.Last().Accepted && w.State.Find(1).Wallet==0,"Спор, преждевременная оплата");
        Until(w,()=>w.State.Find(1).Doing?.Kind==Order.Help);
        var failed=Copy(w);
        failed.Submit(C(Order.Stop));
        Step(failed,650);
        Check(failed.State.Roof.State==Reply.Broken && failed.State.Ledger.Count==0,"Нет платы за срыв");
        w=Copy(w);
        Until(w,()=>w.State.Roof.State==Reply.Kept);
        w.Submit(paid);
        Step(w);
        Check(w.State.Find(1).Wallet==8000 && w.State.Roof.Trust==49 && w.State.Ledger.Count==1,"Единственная оплата");
        later.Submit(delay);
        Step(later,1800);
        Check(later.State.Roof.State==Reply.Promised && later.State.Roof.Due==3000,"Изменение срока");
        Until(later,()=>later.State.Roof.State==Reply.Kept);
        Check(later.State.Roof.Trust==57,"Обещание в другой срок");
    }

    public static void Rotate()
    {
        for(int i=0;i<4;i++)
        {
            var w=New();
            var s=w.State;
            var at=new Cell(13,13);
            w.Submit(new Command { Actor=1,Kind=Order.MoveBed,At=at,Index=i });
            Step(w);
            Check(s.Processed.Last().Accepted && s.BedDirection==i,"Ориентация "+i);
            w.Submit(new Command { Actor=2,Kind=Order.Sleep,Version=s.BedVersion });
            Until(w,()=>s.Find(2).Doing?.Phase==Phase.Using);
            Step(w,80);
            w=Copy(w);
            var view=new WorldState();
            Wire<Frame>.Decode(Wire<Frame>.Encode(Frame.Capture(w.State,2,1,-1,-1))).Apply(view);
            Check(view.BedDirection==i && view.Find(2).At==view.BedSide && !w.Grid.Free(view.Head),"Положение в снимке");
            using var g=new Game(Path.GetTempPath(),w.State);
            g.Stage.Build(g,1);
            var pillow=g.Stage.Parts.Single(p=>p.Name=="Bed").Matrix;
            Check(Math.Abs(pillow.M31-Rules.Directions[i].X)<.01f && Math.Abs(pillow.M33-Rules.Directions[i].Z)<.01f,"Направление модели");
            Until(w,()=>w.State.Find(2).LastGain>0);
        }
        var blocked=New();
        blocked.Submit(new Command { Actor=1,Kind=Order.MoveBed,At=new Cell(11,11) });
        Step(blocked);
        Check(!blocked.State.Processed.Last().Accepted && blocked.State.BedVersion==0,"Занят вход");
        using var play=new Game(Path.GetTempPath(),Yard.Shift());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h*.53f };
        var f=new InputFrame { Size=new Vector2(1366,768),ToggleRoof=true };
        play.Tool=Order.MoveBed;
        play.Frame(f,ui,0);
        f.ToggleRoof=false;
        f.Mouse=play.Project(13.5f,0,13.5f);
        f.Left=true;
        play.Frame(f,ui,0);
        play.Server.Step();
        Check(play.State.BedDirection==1 && !play.Roof,"Поворот из интерфейса");
    }

    public static void ToolsAudio()
    {
        using var g=new Game(Path.GetTempPath(),Yard.Shift());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h*.53f };
        var f=new InputFrame { Size=new Vector2(1366,768) };
        int saw=0,hammer=0;
        g.Sound+=(name,level)=>{
            if(name.StartsWith("Saw"))
            {
                Check(!g.State.Shop.Quiet || g.Server.Reserved(Order.Sleep)==null,"Пила в тихое время");
                saw++;
            }
            if(name=="Hammer") hammer++;
        };
        g.Frame(f,ui,0);
        g.Send(Order.Quiet,index:1);
        g.Send(Order.Contract);
        for(int i=0;i<470;i++) g.Frame(f,ui,.1f);
        Check(saw>0 && hammer==0,"Звук верстака");
        int before=saw;
        g.SpeedTo(0);
        for(int i=0;i<30;i++) g.Frame(f,ui,.1f);
        Check(saw==before,"Звук на паузе");
        g.SpeedTo(2);
        g.Tool=Order.Partition;
        g.Send(Order.Partition);
        g.Tool=Order.None;
        for(int i=0;i<109;i++) g.Frame(f,ui,.1f);
        Check(hammer>0,"Молоток на стройке");
    }

    public static void Controls(int width,int height)
    {
        var all=Geometry.Read(File.ReadAllBytes("Assets/Socium/Art/Resources/Yard.bytes"));
        using var g=new Game(Path.GetTempPath(),Yard.Shift());
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h*.53f };
        var f=new InputFrame { Size=new Vector2(width,height) };
        void Paint(float time=0)
        {
            g.Frame(f,ui,time);
            Check(g.Stage.Parts.All(p=>all.ContainsKey(p.Name) && float.IsFinite(p.Matrix.GetDeterminant())),"Ресурс сцены");
        }
        void Hit(Vector2 pos,bool right=false)
        {
            f.Mouse=pos;
            f.Right=right;
            f.Left=!right;
            Paint();
            f.Left=f.Right=false;
            Paint();
        }
        void Button(string title)
        {
            var op=ui.Items.Last(x=>x.Text==title);
            Hit(new Vector2(op.X,op.Y+5)*ui.Scale);
        }
        Paint();
        Hit(g.Project(11.5f,1.31f,8.5f),true);
        Button("Поддержать");
        Paint(.1f);
        Check(g.Selected.Doing?.Kind==Order.Talk,"ПКМ на собеседнике");
        for(int i=0;i<80;i++) Paint(.1f);
        Hit(g.Project(9.5f,.95f,15.5f));
        Button("Взять заказ");
        Paint(.1f);
        Check(g.State.Shop.Active,"Верстак мышью");
        Button("Беречь сон   /   нет");
        Paint(.1f);
        Check(g.State.Shop.Quiet,"Расписание");
        Button("Шум");
        Check(g.Stage.Parts.Any(p=>p.Name=="LoudTile"),"Слой шума");
        for(int i=0;i<500;i++) Paint(.1f);
        Check(g.State.Shop.Sold==1,"Доставка через UI");
        Button("Перегородка   /   5 досок");
        Check(g.Preview.Count==5,"Контур спальни");
        Hit(g.Project(12,0,13));
        Paint(.1f);
        Check(g.State.Projects==5,"Чертёж из интерфейса");
    }
}
