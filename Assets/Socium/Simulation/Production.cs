using System;

namespace Socium
{
    public sealed partial class World
    {
        const int Assembly = 42000;
        string Manage(Person person, Command cmd)
        {
            var shop=State.Shop;
            if(shop==null) return "Во дворе нет мастерской";
            switch(cmd.Kind)
            {
                case Order.Priority:
                    if((uint)cmd.Index>2) return "Нет такого приоритета";
                    person.Priority=cmd.Index;
                    if(person.Priority==0 && person.Doing?.Kind==Order.Production) Release(person);
                    Record(person,person.Priority==0?"Больше не беру работу.":person.Priority==1?"Помогаю в свободное время.":"Беру работу первым.");
                    return null;
                case Order.Quiet:
                    shop.Quiet=cmd.Index!=0;
                    Record(null,shop.Quiet?"Не пилим, пока кто-то спит.":"Работаем даже во время сна.",at:Workshop.Bench);
                    return null;
                case Order.Timber:
                    if(State.Funds<Workshop.Refill) return "На закупку нужно 96 руб.";
                    Pay(cmd,Workshop.Refill,"Шесть досок у соседа");
                    State.Planks+=Workshop.Bundle;
                    Record(null,"На склад привезли 6 досок. Потратили 96 руб.",at:Rules.Depot);
                    return null;
            }
            if(cmd.Version!=shop.Revision) return "Заказ уже изменился";
            if(cmd.Kind==Order.ScrapTable) return ChooseDismantle(person);
            if(cmd.Kind==Order.Assign)
            {
                if(!shop.Active) return "Сначала возьмите заказ";
                if(shop.Worker==person.Id) return "Уже работает";
                if(!Ready(person)) return "Нужны свободные руки, еда и отдых";
                if(!Grid.Path(person.Next,shop.Destination,scratch)) return "Нет пути к работе";
                if(shop.Worker!=0)
                {
                    if(shop.Step==JobStep.Deliver || shop.Step==JobStep.Supply) return "Груз уже в пути";
                    Release(State.Find(shop.Worker));
                }
                if(shop.Step==JobStep.Saw) shop.Lead=person.Id;
                Employ(person);
                return null;
            }
            if(shop.Active) return "Верстак уже занят";
            bool local=cmd.Kind==Order.Furnish;
            bool resale=cmd.Kind==Order.Resell;
            if((local || resale) && State.District==null) return "Здесь нет станции";
            if(local && shop.InHall) return "В зале уже есть стол";
            if(local && State.Funds<Workshop.AssemblyFee+Workshop.DeliveryFee) return "Нужно 90 руб. на зарплаты";
            if(resale && (!shop.InHall || State.Assigned(Repair.Reclaim)!=null)) return "Стол уже занят";
            if(!resale && State.AvailableWood<Workshop.Wood) return "На стол нужны 3 свободные доски";
            if(person.Priority==0) return "Сначала разрешите жителю работать";
            if(!resale && !Grid.Path(Rules.Depot,Workshop.Station,scratch) ||
                !Grid.Path(resale?Workshop.Serving:Workshop.Station,local?Workshop.Serving:Rules.Gate,scratch) ||
                !Grid.Usable(Order.Production)) return "Нет прохода со склада к верстаку и воротам";
            foreach(var member in State.People) EndBreak(member);
            shop.Furnish=local;
            shop.Resale=resale;
            if(resale) shop.Builder=shop.Joiner;
            shop.Step=resale?JobStep.Load:JobStep.PickUp;
            shop.Lead=person.Id;
            shop.Due=State.Tick+1250;
            shop.Operation=cmd.Id;
            shop.Revision++;
            shop.Cause=Record(person,local?"Оставим стол себе. Зарезервированы 3 доски и 90 руб. на оплату труда.":
                resale?"Везём стол из зала покупателю. Заплатим только за доставку.":$"Отвечаю за стол к {Rules.Time(shop.Due)}. Отложили 3 доски. После срока заплатят на 40% меньше.");
            return null;
        }

        string ChooseDismantle(Person person)
        {
            var s=State.Shop;
            if(!s.CanDismantle) return "Можно разобрать только изготовленный, ещё не сданный стол";
            if(State.Funds+s.WagesHeld<Workshop.AssemblyFee) return "Нужно 60 руб. на оплату сборки";
            if(s.Step==JobStep.Deliver && (s.Worker==0 || State.Find(s.Worker)?.Doing?.Kind!=Order.Production)) return "Груз уже изменился";
            // During delivery InterruptJob drops the table in the carrier's next cell.
            // At the bench or an existing dropped cargo the table stays in place.
            if(s.Worker!=0) Release(State.Find(s.Worker));
            s.Furnish=false;
            s.Step=JobStep.Dismantle;
            s.Revision++;
            s.Cause=Record(person,"Разобрать вместо сдачи. Отложено 60 руб. за сборку. Вернутся две доски.",s.Cause);
            return null;
        }

        static bool Ready(Person p) => p.Owner==1 && p.Doing==null && p.Queue.Count==0 && p.Stride==0
            && p.Priority>0 && p.Energy>25 && p.Satiety>30;

        void Dispatch()
        {
            var s=State.Shop;
            if(s==null || !s.Active || s.Worker!=0) return;
            Person best=null;
            int high=int.MinValue;
            foreach(var p in State.People)
            {
                if(!p.Autonomous || !Ready(p)) continue;
                int score=p.Priority*50-p.At.Distance(s.Destination);
                if(s.Step==JobStep.Saw) score+=(p.Id==s.Lead ? 300:0)+(p.Skill==0 ? 120:0)+p.WorkRate(State.Tick);
                else if(s.Scrapping) score+=(p.Skill==0?120:0)+p.WorkRate(State.Tick);
                else if(p.Skill==3) score+=20;
                if(score<=high || !Grid.Path(p.Next,s.Destination,scratch)) continue;
                high=score;
                best=p;
            }
            if(best!=null) Employ(best);
        }

        void Employ(Person p)
        {
            var s=State.Shop;
            s.Worker=p.Id;
            s.Revision++;
            p.Blocked=false;
            p.Doing=new Activity { Kind=Order.Production, Phase=Phase.Walking, Automatic=true, Why=s.Scrapping?"Разборка стола":"Заказ на стол" };
            BeginStage(p);
        }

        void BeginStage(Person p)
        {
            var s=State.Shop;
            var a=p.Doing;
            routes[p.Id].Clear();
            a.Phase=Phase.Walking;
            a.Target=s.Destination;
            a.Lease=State.Tick+1200;
            a.Duration=s.Step==JobStep.Saw ? Assembly : s.Scrapping?Workshop.DismantleWork:24;
            a.Elapsed=s.Progress;
            if(s.Scrapping) a.Source=0;
            a.Cause=Record(p,s.Task+". "+(s.Step==JobStep.Saw ?
                (p.Skill==0?"Есть навык плотника. ":"")+(p.Energy<60?"От усталости работаю медленнее.":"") :
                s.Dropped?"Подбираю оставленный груз.":"Заказ к "+Rules.Time(s.Due)+"."),s.Cause);
        }

        void InterruptJob(Person p)
        {
            var s=State.Shop;
            if(s.Step==JobStep.Supply || s.Step==JobStep.Deliver)
            {
                s.Cargo=p.Next;
                s.Dropped=true;
                s.Step=s.Step==JobStep.Supply?JobStep.PickUp:JobStep.Load;
                s.Cause=Record(p,"Оставляю груз на земле. Его нужно подобрать.",p.Doing.Cause);
            }
            s.Worker=0;
            s.Revision++;
        }

        bool QuietNow() => State.Shop.Quiet && Reserved(Order.Sleep)!=null;
        bool SawRunning()
        {
            var s=State.Shop;
            return s?.Step==JobStep.Saw && State.Find(s.Worker)?.Doing?.Phase==Phase.Using && !QuietNow();
        }

        void ProductionTick(Person p)
        {
            var s=State.Shop;
            var a=p.Doing;
            a.Lease=State.Tick+1200;
            p.Facing=s.Step==JobStep.PickUp || s.Step==JobStep.Deliver ? 2 : 0;
            if(s.Step==JobStep.Saw)
            {
                const string waiting="Жду, пока все проснутся. Включена тишина.";
                if(QuietNow())
                {
                    if(p.Thought!=waiting) Record(p,waiting,a.Cause);
                    return;
                }
                if(p.Thought==waiting) Record(p,"Снова можно пилить.",a.Cause);
                s.Progress+=p.WorkRate(State.Tick)*(p.Skill==0?2:1);
                a.Elapsed=s.Progress;
            }
            else if(s.Scrapping)
            {
                a.Source+=p.WorkRate(State.Tick)+(p.Skill==0?50:0);
                a.Elapsed=a.Source/100;
            }
            else ++a.Elapsed;
            if(a.Elapsed<a.Duration) return;
            s.Progress=0;
            s.Revision++;
            switch(s.Step)
            {
                case JobStep.PickUp:
                    if(!s.Dropped) State.Planks-=Workshop.Wood;
                    s.Dropped=false;
                    s.Step=JobStep.Supply;
                    BeginStage(p);
                    return;
                case JobStep.Load:
                    if(s.Resale) s.InHall=false;
                    s.Dropped=false;
                    s.Step=JobStep.Deliver;
                    BeginStage(p);
                    return;
                case JobStep.Supply:
                    s.Step=JobStep.Saw;
                    s.Cause=Record(p,"Три доски на верстаке. Можно собирать стол.",a.Cause);
                    break;
                case JobStep.Saw:
                    s.Builder=p.Id;
                    s.Step=JobStep.Load;
                    s.Cause=Record(p,"Стол собран. "+(s.Furnish?"Отнести в зал ожидания.":"Нужно отнести к воротам.")+" До сдачи его можно разобрать.",a.Cause);
                    break;
                case JobStep.Dismantle:
                    FinishDismantle(p);
                    s.Step=JobStep.Offer;
                    s.Dropped=s.Resale=s.Furnish=false;
                    break;
                case JobStep.Deliver:
                    FinishTable(p);
                    s.Step=JobStep.Offer;
                    s.Resale=s.Furnish=false;
                    break;
            }
            bool hard=s.Step==JobStep.Load;
            p.Energy-=hard?19:8;
            p.Satiety-=hard?14:7;
            s.Worker=0;
            p.Doing=null;
            Release(p);
        }

        void TableWage(Workshop s,Person worker,int amount,string name)
        {
            State.Balance-=amount;
            worker.Wallet+=amount;
            worker.ChangedAt=State.Tick;
            State.Ledger.Add(new Transfer { Operation=s.Operation+"/"+name, From=1, To=1000+worker.Id, Cents=amount,
                Tick=State.Tick, Description=name+" · "+worker.Name });
        }
        void FinishDismantle(Person worker)
        {
            var s=State.Shop;
            TableWage(s,State.Find(s.Builder),Workshop.AssemblyFee,"Сборка");
            State.Planks+=Workshop.ReclaimedWood;
            s.Porter=0;
            s.Scrapped++;
            s.Cause=Record(worker,"Стол разобран. Две доски на склад, одна потеряна. Сборка оплачена: 60 руб. Продажи нет.",
                worker.Doing.Cause,-Workshop.AssemblyFee);
        }

        void FinishTable(Person courier)
        {
            var s=State.Shop;
            int bonus=State.District?.Ad==true?5000:0;
            int price=s.Revenue(State.Tick)+bonus;
            s.Porter=courier.Id;
            if(!s.Furnish)
            {
                s.LastNet=s.Net(State.Tick)+bonus+(s.Resale?Workshop.AssemblyFee:0);
                s.CustomerSpent+=price;
                State.Balance+=price;
                State.Ledger.Add(new Transfer { Operation=s.Operation, From=5, To=1, Cents=price, Tick=State.Tick, Description="Продан стол" });
            }
            if(!s.Resale) TableWage(s,State.Find(s.Builder),Workshop.AssemblyFee,"Сборка");
            TableWage(s,courier,Workshop.DeliveryFee,"Доставка");
            if(s.Furnish)
            {
                s.Joiner=s.Builder;
                s.InHall=true;
                Bulletin("Стол у окна. Теперь люди могут выпить чаю с дороги. За работу заплатили 90 руб.",courier,courier.Doing.Cause);
                return;
            }
            s.Sold++;
            s.Cause=Record(courier,(State.Tick>s.Due?"Опоздали. ":"В срок. ")+$"Стол за {price/100} руб. Сборка {(s.Resale?0:60)}, доставка 30. В кассу +{s.LastNet/100} руб.",courier.Doing.Cause,s.LastNet);
        }
    }
}
