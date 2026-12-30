using System;

namespace Socium
{
    public sealed partial class World
    {
        static Bond Relationship(Person who,int other)
        {
            var bond=who.Bonds.Find(x=>x.Id==other);
            if(bond==null) who.Bonds.Add(bond=new Bond { Id=other });
            return bond;
        }

        string Talk(Person p,int other,bool apology=false)
        {
            var q=State.Find(other);
            if(q==null || p==q || q.Owner!=1 && State.District?.Rider(other)==null) return "Нужен собеседник";
            if(q.Away || q.Owner==2 && State.District.Rider(other).Boarded && State.District.Elapsed(State.Tick)<57600)
                return "Пассажир вернётся в восемь утра";
            if((p.Doing!=null && p.Doing.Kind!=Order.Break) || (q.Doing!=null && q.Doing.Kind!=Order.Break)
                || q.Stride>0 || p.Queue.Count+q.Queue.Count>0)
                return "Поговорите, когда оба освободятся";
            if(q.Energy<=25 || q.Satiety<=20) return q.FirstName+" просит сначала дать отдохнуть и поесть";
            if(apology && !q.Upset(p.Id,State.Tick)) return "Обиды за шум уже нет";
            if(!apology && q.Upset(p.Id,State.Tick)) return q.FirstName+" всё ещё сердится из-за пилы. Сначала извинитесь.";
            if(!apology && (q.RestUntil>State.Tick || p.RestUntil>State.Tick)) return "Недавно уже говорили. Нужно время";
            if(!apology && q.Trust(p.Id)+p.Empathy/2<47) return "Пока нет доверия";
            Cell spot=default;
            int min=int.MaxValue;
            foreach(var dir in Rules.Directions)
            {
                var cell=q.At.Offset(dir.X,dir.Z);
                if(Grid.Closed(Edge.Between(q.At,cell)) || (cell!=p.Next && Grid.Busy(cell))
                    || !Grid.Path(p.Next,cell,scratch,true) || scratch.Count>=min) continue;
                min=scratch.Count;
                spot=cell;
            }
            if(min==int.MaxValue) return "Негде поговорить рядом";
            void Invite(Person a,Person b,Cell target)
            {
                a.Doing=new Activity { Kind=Order.Talk, Partner=b.Id, Target=target, Duration=120,
                    Lease=State.Tick+900, Phase=Phase.Walking, Apology=apology, Source=p.Id, Why=apology?"Извинение":"Поддержка",
                    Cause=Record(a,apology?"Нужно поговорить о шуме в спальне.":"Разговор о работе. Собеседник — "+b.FirstName+".") };
            }
            EndBreak(p);
            EndBreak(q);
            Invite(p,q,spot);
            Invite(q,p,q.At);
            return null;
        }

        void ConversationTick(Person p)
        {
            var a=p.Doing;
            var q=State.Find(a.Partner);
            var b=q.Doing;
            if(b.Phase!=Phase.Using || q.Id<p.Id) return;
            if(Grid.Closed(Edge.Between(p.At,q.At))) { Release(p); return; }
            p.Facing=q.At.X>p.At.X?1:q.At.X<p.At.X?3:q.At.Z>p.At.Z?0:2;
            q.Facing=(p.Facing+2)%4;
            b.Elapsed=++a.Elapsed;
            if(a.Elapsed<a.Duration) return;
            if(a.Apology)
            {
                var hurt=p.Id==a.Source?q:p;
                var source=hurt==p?q:p;
                var bond=Relationship(hurt,source.Id);
                bond.Value=Math.Min(100,bond.Value+12);
                bond.GrudgeUntil=0;
                long cause=Record(hurt,$"Мы помирились. Доверие к собеседнику {bond.Value}.",bond.Cause,12);
                Record(source,"За шум удалось извиниться. Включаю тихий режим.",cause);
                if(State.Shop!=null) State.Shop.Quiet=true;
                p.Doing=q.Doing=null;
                Release(p);
                Release(q);
                return;
            }
            void Cheered(Person who,Person by)
            {
                var bond=Relationship(who,by.Id);
                bond.Value=Math.Min(100,bond.Value+by.Empathy/10);
                who.Social=Math.Min(100,who.Social+22);
                who.InspiredUntil=State.Tick+900;
                who.RestUntil=State.Tick+1200;
                Record(who,$"{by.FirstName} поддерживает меня. Доверие {bond.Value}. Темп работы +25 до {Rules.Time(who.InspiredUntil)}.",who.Doing.Cause);
                who.Doing=null;
                Release(who);
            }
            var rider=State.District?.Rider(q.Id);
            if(rider!=null && q.Owner==2 && !rider.Served && !rider.Left && !State.District.Settled)
            {
                rider.Served=true;
                rider.Support+=2;
                State.District.LastChange=State.Tick;
                Bulletin(q.FirstName+" обещает поддержать маршрут. Доверие +2.",q,a.Cause);
            }
            Cheered(p,q);
            Cheered(q,p);
        }

        void CancelConversation(Person p)
        {
            var q=State.Find(p.Doing.Partner);
            if(q?.Doing?.Kind!=Order.Talk || q.Doing.Partner!=p.Id) return;
            Record(q,"Не успели договорить.",q.Doing.Cause);
            q.Doing=null;
            Release(q);
        }
    }
}
