using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Socium;

internal static class WorkshopContinuity
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new Exception(message);
    }

    static void Until(World w,Func<bool> done,int limit)
    {
        while(!done() && limit-->0) w.Step();
        Check(done(),$"Мастерская застряла на этапе {w.State.Shop.Step}, тик {w.State.Tick}");
        Saves.Validate(w.State);
    }

    // 6b39935 (протокол 8, формат слота 1), Terminus.Create(). ID команд — 1 и 2 в формате x32.
    // 28801: игрок 2, Furnish(1). 29680: игрок 1, Walk(4, 17, 7). После Step — Saves.Save и gzip -9n.
    static World LoadV8()
    {
        for(var dir=new DirectoryInfo(AppContext.BaseDirectory);dir!=null;dir=dir.Parent)
        {
            string file=Path.Combine(dir.FullName,"Tests","Fixtures","WorkshopV8.gz");
            if(!File.Exists(file)) continue;
            string slot=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
            try
            {
                using(var data=new GZipStream(File.OpenRead(file),CompressionMode.Decompress))
                using(var output=File.Create(slot)) data.CopyTo(output);
                return new World(Saves.Load(slot));
            }
            finally { File.Delete(slot); }
        }
        throw new FileNotFoundException("Не найден Tests/Fixtures/WorkshopV8.gz");
    }

    public static void Legacy()
    {
        var w=LoadV8();
        var s=w.State;
        var shop=s.Shop;
        string order=1.ToString("x32");
        Check(s.Tick==29680 && shop.Operation==order && shop.Furnish && shop.Step==JobStep.Load &&
            shop.Dropped && shop.Cargo==new Cell(19,9) && shop.Builder==1 && shop.Worker==2 &&
            s.Find(2).Doing?.Target==shop.Cargo,"В старом слоте потеряна передача стола от Вадима Нине");
        var drop=s.Journal.Single(f=>f.Id==shop.Cause);
        var pickup=s.Journal.Single(f=>f.Id==s.Find(2).Doing.Cause);
        Check(drop.Actor==4 && drop.Tick==s.Tick && pickup.Actor==2 && pickup.Cause==drop.Id,
            "Подбор груза не связан с прерыванием доставки");
        Check(s.Balance==24000 && s.Funds==15000 && shop.WagesHeld==9000 &&
            s.Ledger.Count==0 && s.AvailableWood==4,"Старый заказ потерял резерв зарплат");

        Until(w,()=>shop.Step==JobStep.Deliver,500);
        var delivery=s.Journal.Single(f=>f.Id==s.Find(2).Doing.Cause);
        Check(!shop.Dropped && delivery.Cause==drop.Id && delivery.Actor==2 &&
            shop.WagesHeld==9000 && s.Ledger.Count==0,"Неверная причина доставки или расчёт до установки");
        Until(w,()=>!shop.Active,500);
        Check(shop.InHall && shop.Joiner==1 && shop.Porter==2 && shop.Sold==0 && shop.WagesHeld==0 &&
            s.Balance==15000 && s.Funds==s.Balance && s.AvailableWood==4 &&
            s.Find(1).Wallet==6000 && s.Find(2).Wallet==3000 && s.Find(4).Wallet==0,
            "Стол или оплата не достались фактическим исполнителям");
        Check(s.Ledger.Count==2 && s.Ledger.All(t=>t.Tick==s.Tick && t.From==1) &&
            s.Ledger.Any(t=>t.Operation==order+"/Сборка" && t.To==1001 && t.Cents==6000) &&
            s.Ledger.Any(t=>t.Operation==order+"/Доставка" && t.To==1002 && t.Cents==3000) &&
            s.Journal.Any(f=>f.Tick==s.Tick && f.Actor==2 && f.At==Workshop.Serving && f.Cause==delivery.Id),
            "Установка в зале не связана с доставкой и двумя выплатами");

        Result replay=null;
        w.Replied+=r=>replay=r;
        w.Submit(new Command { Actor=1,Kind=Order.Furnish,Id=order },2);
        w.Step();
        Check(replay?.Duplicate==true && replay.Accepted && s.Processed.Count==2 && s.Ledger.Count==2,
            "Загрузка потеряла квитанцию заказа");
    }

    public static void Contention()
    {
        foreach(bool guestFirst in new[]{false,true})
        {
            var w=new World(Terminus.Create());
            var s=w.State;
            var shop=s.Shop;
            var order=new Command { Actor=1,Kind=Order.Contract };
            w.Submit(order);
            Until(w,()=>shop.Progress>=10000,1000);
            int progress=shop.Progress;
            int player=guestFirst?2:1, rival=guestFirst?1:2;
            Command Assign(int actor) => new Command { Actor=actor,Kind=Order.Assign,Version=shop.Revision };
            var stranger=Assign(10);
            var first=Assign(guestFirst?4:2);
            var second=Assign(guestFirst?2:4);
            w.Submit(stranger,2);
            w.Submit(first,player);
            w.Submit(second,rival);
            w.Step();

            var denied=s.Processed.Single(r=>r.Id==stranger.Id);
            var won=s.Processed.Single(r=>r.Id==first.Id);
            var lost=s.Processed.Single(r=>r.Id==second.Id);
            Check(s.Find(10).Owner==2 && !denied.Accepted && denied.Reason.Contains("не подчиняется"),
                "Чужой столяр получил доступ к заказу");
            Check(won.Accepted && won.Player==player && !lost.Accepted && lost.Player==rival &&
                won.Tick==lost.Tick && won.Sequence<lost.Sequence && lost.Reason.Contains("Заказ уже изменился"),
                "Спор за сборку решён без учёта очереди или версии");
            Check(shop.Lead==first.Actor && shop.Worker==first.Actor && shop.Progress==progress &&
                s.Find(first.Actor).Doing?.Elapsed==progress && s.People.Count(p=>p.Doing?.Kind==Order.Production)==1 &&
                s.Planks==4 && s.Ledger.Count==0,"Смена сборщика потеряла работу или повторно списала доски");

            Saves.Validate(s);
            var resumed=new World(Wire<WorldState>.Decode(Wire<WorldState>.Encode(s)));
            var end=resumed.State;
            resumed.Submit(second,rival);
            resumed.Submit(first,player);
            Until(resumed,()=>end.Shop.Sold==1,2200);
            Check(end.Processed.Count==s.Processed.Count && end.Shop.Builder==first.Actor && end.Planks==4 &&
                end.Ledger.Count==3 && end.Ledger.Any(t=>t.Operation==order.Id+"/Сборка" &&
                    t.To==1000+first.Actor && t.Cents==6000) && end.People.Sum(p=>p.Wallet)==9000,
                "После загрузки потеряно назначение или неверно оплачена сборка");

            // Уставшая Нина идёт со станции. Вадим рядом с верстаком и успевает к сроку.
            bool late=first.Actor==2;
            int price=late?15600:26000;
            var sale=end.Journal.Single(f=>f.Id==end.Shop.Cause);
            Check((end.Tick>end.Shop.Due)==late && end.Shop.CustomerSpent==price &&
                end.Balance==24000+price-9000 && sale.Change==price-9000 && sale.Tick==end.Tick,
                "Срок, выручка и запись о продаже не соответствуют назначению");
        }
    }
}
