using System;
using System.Collections.Generic;
using System.Threading;
using Socium;

internal static class CoopWorkshop
{
    static void Check(bool ok,string detail)
    {
        if(!ok) throw new Exception(detail);
    }

    public static void CancelDelivery()
    {
        var world=new World(Terminus.Create());
        var s=world.State;
        int balance=s.Balance,wood=s.Planks;
        world.Submit(new Command { Actor=1,Kind=Order.Furnish,Version=s.Shop.Revision });
        for(int i=0;i<3000 && s.Shop.Step!=JobStep.Deliver;i++) world.Step();
        Check(s.Shop.Step==JobStep.Deliver && s.Funds==balance-9000,"Нет доставки в зал");
        using var host=new Host(world,0);
        using var client=new Client(host.Port);
        using var old=new Client(host.Port,8);
        using var future=new Client(host.Port,Rules.Protocol+1);
        var receipts=new List<Result>();
        client.Replied+=receipts.Add;
        void Sync(Func<bool> ready)
        {
            for(int i=0;i<2000 && !ready();i++)
            {
                host.Pump(0);
                client.Pump();
                old.Pump();
                future.Pump();
                Thread.Sleep(2);
            }
            Check(ready(),"Истекло ожидание сетевого кадра");
        }
        Sync(()=>client.Ready && old.Error!=null && future.Error!=null);
        const string mismatch="Версии игры не совпадают";
        Check(old.Error==mismatch && future.Error==mismatch && !old.Ready && !future.Ready && host.Count==1,
            "Неверная версия попала в сеанс");
        var v=client.View;
        Check(v.Shop.Furnish && v.Funds==s.Funds && v.Tick==s.Tick,"Неполный снимок при позднем входе");
        var cancel=new Command { Actor=2,Kind=Order.ScrapTable,Version=v.Shop.Revision };
        client.Submit(cancel);
        client.Submit(cancel);
        Sync(()=>world.Pending==2);
        world.Submit(new Command { Actor=1,Kind=Order.ScrapTable,Version=cancel.Version });
        world.Step();
        world.Step();
        Sync(()=>receipts.Count==2 && v.Tick==s.Tick);
        Check(receipts[0].Accepted && receipts[1].Duplicate && !s.Processed[2].Accepted &&
            v.Shop.Scrapping && v.Shop.Dropped && v.Shop.Cargo==s.Shop.Cargo && v.Funds==balance-6000,
            "Расхождение при отказе от установки стола");
        int builder=v.Shop.Builder;
        for(int i=0;i<3000 && s.Shop.Active;i++) world.Step();
        Saves.Validate(s);
        Sync(()=>v.Tick==s.Tick);
        Check(v.Shop.Scrapped==1 && !v.Shop.InHall && v.Shop.Sold==0 && v.Balance==balance-6000 &&
            v.Funds==v.Balance && v.Planks==wood-1 && v.Find(builder).Wallet==6000 && s.Ledger.Count==1 &&
            v.Journal.Exists(f=>f.Id==v.Shop.Cause && f.Change==-6000),"Итог разборки у гостя");
    }
}
