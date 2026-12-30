using System;

namespace Socium
{
    public sealed partial class World
    {
        string Talk(Person p,int other)
        {
            var q=State.Find(other);
            if(q==null || p==q || q.Owner!=1) return "Нужен собеседник";
            if(p.Doing!=null || q.Doing!=null || q.Stride>0 || p.Queue.Count+q.Queue.Count>0)
                return "Поговорите, когда оба освободятся";
            if(q.Energy<=25 || q.Satiety<=20) return q.FirstName+" просит сначала дать отдохнуть и поесть";
            if(q.RestUntil>State.Tick || p.RestUntil>State.Tick) return "Недавно уже говорили. Нужно время";
            if(q.Trust(p.Id)+p.Empathy/2<47) return "Пока нет доверия";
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
                    Lease=State.Tick+900, Phase=Phase.Walking, Why="Поддержка",
                    Cause=Record(a,"Разговор о работе. Собеседник — "+b.FirstName+".") };
            }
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
            void Cheered(Person who,Person by)
            {
                var bond=who.Bonds.Find(x=>x.Id==by.Id);
                if(bond==null) who.Bonds.Add(bond=new Bond { Id=by.Id });
                bond.Value=Math.Min(100,bond.Value+by.Empathy/10);
                who.Social=Math.Min(100,who.Social+22);
                who.InspiredUntil=State.Tick+900;
                who.RestUntil=State.Tick+1200;
                Record(who,$"{by.FirstName} поддерживает меня. Доверие {bond.Value}. Темп работы +25 до {Rules.Time(who.InspiredUntil)}.",who.Doing.Cause);
                who.Doing=null;
                Release(who);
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
