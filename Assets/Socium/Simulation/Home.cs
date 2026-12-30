using System;

namespace Socium
{
    public sealed partial class World
    {
        void EndBreak(Person p)
        {
            if(p.Doing?.Kind==Order.Break) Release(p);
        }

        string Harvest(Person p,bool automatic)
        {
            if(State.Shop==null) return "В учебном дворе яблоко на столе";
            if(State.Tick<State.FruitAt) return "Следующий сбор после "+Rules.Time(State.FruitAt);
            if(Reserved(Order.PickFruit)!=null) return "Яблоки уже собирают";
            if(!Grid.Path(p.Next,Rules.Orchard,scratch) || !Grid.Usable(Order.PickFruit)) return "Нет пути к яблоне";
            Release(p);
            if(!automatic) p.Queue.Clear();
            p.Doing=new Activity { Kind=Order.PickFruit, Target=Rules.Orchard, Duration=120, Automatic=automatic,
                Phase=Phase.Walking, Lease=State.Tick+1200, Why="Яблоня во дворе",
                Cause=Record(p,automatic?"На столе пусто. Поищу яблоко во дворе.":"Соберу яблоко к обеду.") };
            return null;
        }

        string Contribute(Person p,Command cmd)
        {
            if(p.Wallet<=0) return "Личных денег пока нет";
            if(p.Wallet!=cmd.Version) return "Сумма изменилась";
            int amount=(int)p.Wallet;
            p.Wallet-=amount;
            State.Balance+=amount;
            State.Ledger.Add(new Transfer { Operation=cmd.Id, From=1000+p.Id, To=1, Cents=amount,
                Tick=State.Tick, Description="Взнос на хозяйство" });
            Record(p,$"В общую кассу внесено {amount/100} руб.",delta:amount);
            return null;
        }

        // Leisure is interruptible. It never acquires the bench or an ingredient needed for a job.
        void FreeTime(Person p)
        {
            if(State.Shop==null || State.Shop.Active || State.Projects>0 || p.NextBreak>State.Tick || State.Tick<420) return;
            p.NextBreak=State.Tick+1250+(p.Id*53)%401;
            if(p.Social<48 && p.RestUntil<=State.Tick)
            {
                foreach(var q in State.People)
                {
                    if(q==p || !q.Autonomous || q.Doing!=null || q.Queue.Count>0) continue;
                    if(Talk(p,q.Id)==null) return;
                }
            }
            var spot=p.Skill switch {
                1=>new Cell(13,15), 3=>new Cell(16,12), _=>Rules.Seat
            };
            foreach(var q in State.People) if(q.Doing?.Target==spot) return;
            if(spot==p.At) spot=p.Skill==1?new Cell(10,9):new Cell(12,10);
            if(Grid.Busy(spot) || !Grid.Path(p.At,spot,scratch,true)) return;
            if(spot==Rules.Seat && Grid.Closed(Edge.Between(spot,spot.Offset(0,1)))) return;
            string why=spot==Rules.Seat?"Передохну на скамейке.":p.Skill==1?"Нужно немного тишины у окна.":"Проверю деревья во дворе.";
            p.Doing=new Activity { Kind=Order.Break, Automatic=true, Target=spot, Duration=265,
                Lease=State.Tick+1200, Phase=Phase.Walking, Cause=Record(p,why), Why=why };
        }

        void FinishBreak(Person p)
        {
            int gain=Math.Min(100-p.Comfort,7);
            p.Comfort+=gain;
            Record(p,"Удалось отвлечься. Комфорт +"+gain+".",p.Doing.Cause,gain);
            Release(p);
        }
    }
}
