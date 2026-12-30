using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Socium;

internal static class TableDisposition
{
    static void Check(bool success,string what)
    { if(!success) throw new Exception(what); }
    static void Until(World w,Func<bool> done,int limit=4000)
    {
        while(!done() && limit-->0)
        {
            w.Step();
            Saves.Validate(w.State);
        }
        Check(done(),"Не завершился этап "+w.State.Shop.Step+" / "+w.State.Tick);
    }
    static World Copy(World w)
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        try
        {
            Saves.Save(path,w.State);
            return new World(Saves.Load(path));
        }
        finally { File.Delete(path); }
    }
    static World Made()
    {
        var w=new World(Yard.Shift());
        w.Submit(new Command { Actor=1,Kind=Order.Contract,Version=w.State.Shop.Revision });
        w.Step();
        Check(w.State.Processed.Last().Accepted,"Заказ не принят");
        Until(w,()=>w.State.Shop.Step==JobStep.Load);
        Check(w.State.Shop.CanDismantle && w.State.Planks==5 && w.State.Shop.Builder>0,
            "Стол не изготовлен");
        return w;
    }
    static Command Scrap(World w,int actor=1) =>
        new Command { Actor=actor,Kind=Order.ScrapTable,Version=w.State.Shop.Revision };
    static void Result(World w,string operation,int builder,int balance,int wood)
    {
        var s=w.State;
        var shop=s.Shop;
        Check(!shop.Active && !shop.Dropped && shop.Scrapped==1 && shop.Sold==0 &&
            shop.CustomerSpent==0 && shop.WagesHeld==0,"Разборка превратилась в продажу");
        Check(s.Planks==wood+Workshop.ReclaimedWood && s.Balance==balance-Workshop.AssemblyFee &&
            s.Find(builder).Wallet==Workshop.AssemblyFee && s.People.Sum(p=>p.Wallet)==Workshop.AssemblyFee,
            "Учёт дерева или зарплаты после разборки");
        Check(s.Ledger.Count==1 && s.Ledger[0].Operation==operation+"/Сборка" &&
            s.Ledger[0].To==1000+builder && s.Ledger[0].Cents==Workshop.AssemblyFee,
            "Повторная выплата или фиктивная доставка");
        Saves.Validate(s);
    }

    public static void Bench()
    {
        var early=new World(Yard.Shift());
        early.Submit(new Command { Actor=1,Kind=Order.Contract,Version=early.State.Shop.Revision });
        early.Step();
        early.Submit(Scrap(early));
        early.Step();
        Check(!early.State.Processed.Last().Accepted && !early.State.Shop.Scrapping,
            "Разобрать можно до изготовления");

        var w=Made();
        var control=Copy(w);
        var funds=Copy(w);
        funds.State.Balance=12000;
        funds.Submit(Scrap(funds),1);
        funds.Submit(new Command { Actor=4,Kind=Order.Timber },2);
        funds.Step();
        Check(funds.State.Processed[funds.State.Processed.Count-2].Accepted &&
            !funds.State.Processed.Last().Accepted && funds.State.Funds==6000 && funds.State.Planks==5,
            "Покупка обошла резерв зарплаты");
        Saves.Validate(funds.State);
        var s=w.State;
        int balance=s.Balance,wood=s.Planks,builder=s.Shop.Builder;
        string operation=s.Shop.Operation;
        var first=Scrap(w);
        var rival=Scrap(w,4);
        w.Submit(first,1);
        w.Submit(rival,2);
        w.Step();
        Check(s.Processed[s.Processed.Count-2].Accepted && !s.Processed.Last().Accepted &&
            s.Shop.Scrapping && !s.Shop.Dropped && s.Shop.WagesHeld==Workshop.AssemblyFee &&
            s.Funds==balance-Workshop.AssemblyFee && s.Planks==wood && s.Ledger.Count==0,
            "Два клиента выбрали одну разборку или материалы появились мгновенно");
        Until(w,()=>
        {
            var a=s.Find(s.Shop.Worker)?.Doing;
            return a?.Phase==Phase.Using && a.Elapsed>0;
        });
        var mid=Copy(w);
        var guest=new WorldState();
        Wire<Frame>.Decode(Wire<Frame>.Encode(Frame.Capture(s,2,1,-1,-1))).Apply(guest);
        Check(guest.Shop.Scrapping && guest.Shop.WagesHeld==Workshop.AssemblyFee &&
            guest.Find(guest.Shop.Worker).Doing.Duration==Workshop.DismantleWork,
            "Гость не видит текущую разборку");
        Until(w,()=>!w.State.Shop.Active);
        Until(mid,()=>!mid.State.Shop.Active);
        Result(w,operation,builder,balance,wood);
        Result(mid,operation,builder,balance,wood);
        w.Submit(first,1);
        w.Step();
        Result(w,operation,builder,balance,wood);
        Until(control,()=>!control.State.Shop.Active);
        Check(control.State.Shop.Sold==1 && control.State.Shop.Scrapped==0 &&
            control.State.Balance==balance+17000 && control.State.Planks==wood &&
            control.State.People.Sum(p=>p.Wallet)==9000 && control.State.Ledger.Count==3,
            "Без выбора обычная продажа изменилась");
    }

    public static void Carry()
    {
        var w=Made();
        Until(w,()=>w.State.Shop.Step==JobStep.Deliver &&
            (w.State.Find(w.State.Shop.Worker)?.Stride??0)>0);
        var s=w.State;
        var shop=s.Shop;
        var carrier=s.Find(shop.Worker);
        var cargo=carrier.Next;
        int balance=s.Balance,wood=s.Planks,builder=shop.Builder;
        string operation=shop.Operation;
        var poor=Copy(w);
        poor.State.Balance=Workshop.AssemblyFee-1;
        poor.Submit(Scrap(poor));
        poor.Step();
        Check(!poor.State.Processed.Last().Accepted &&
            poor.State.Shop.Step==JobStep.Deliver && poor.State.Shop.WagesHeld==0 && poor.State.Shop.Scrapped==0,
            "Разборка без средств или отказ остановил продажу");
        w.Submit(Scrap(w));
        w.Step();
        Check(s.Processed.Last().Accepted && shop.Scrapping && shop.Dropped && shop.Cargo==cargo &&
            shop.Destination==cargo && s.Ledger.Count==0 && s.Planks==wood,
            "Стол исчез из места переноски или материал вернулся без работы");
        var mid=Copy(w);
        Check(mid.State.Shop.Cargo==cargo && mid.State.Shop.Scrapping && mid.State.Shop.Dropped,
            "После загрузки потеряно место разбора стола");
        Until(mid,()=>!mid.State.Shop.Active);
        Result(mid,operation,builder,balance,wood);
    }

    public static void Controls()
    {
        var w=Made();
        using var g=new Game(Path.GetTempPath(),w.State);
        g.SpeedTo(0);
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h/2 };
        var input=new InputFrame { Size=new Vector2(1920,1080) };
        g.Frame(input,ui,0);
        var button=ui.Items.Single(x=>x.Text=="Разобрать   −60 р. / +2 дос.");
        input.Mouse=new Vector2(button.X,button.Y+5)*ui.Scale;
        input.Left=true;
        g.Frame(input,ui,0);
        input.Left=false;
        Check(g.Server.Pending==1 && g.State.Shop.CanDismantle,"Нажатие не создало команду");
        g.Server.Step();
        Check(g.State.Processed.Last().Accepted && g.State.Shop.Scrapping && g.State.Shop.WagesHeld==Workshop.AssemblyFee,
            "Кнопка не запустила разборку");
        g.Frame(input,ui,0);
        Check(ui.Items.Any(x=>x.Text=="СТОЛ  /  РАЗБОРКА") &&
            g.Stage.Parts.Any(x=>x.Name=="OrderTable"),"Не виден разбираемый стол");
        Until(g.Server,()=>!g.State.Shop.Active);
        g.Frame(input,ui,0);
        Check(!g.Stage.Parts.Any(x=>x.Name=="OrderTable"),"После разборки осталась модель стола");
    }
}
