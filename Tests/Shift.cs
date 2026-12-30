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
