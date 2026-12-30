namespace Socium
{
    public sealed partial class World
    {
        void Calendar()
        {
            var r = State.Roof;
            var p = State.Find(r.To);
            if (r.State == Reply.Upcoming && State.Tick >= r.Opens)
            {
                r.State = Reply.Open;
                r.Cause = Record(p, "Михаил просит помочь с крышей в субботу в " + Rules.Time(r.Due) + ".");
            }
            // The final tick is inclusive. Player commands for it have already run.
            if (r.State == Reply.Open && State.Tick >= r.Last)
                ReplyToRoof(p, p.Energy >= 35 && p.Satiety >= 30 && r.Trust + p.Empathy / 2 >= 65, true);
            if (r.State != Reply.Promised || State.Tick < r.Due) return;
            if (State.Tick >= r.Until)
            {
                if (p.Doing?.Kind == Order.Help) Release(p);
                ResolveRoof(p,false);
                return;
            }
            if (r.Scheduled || (State.Tick - r.Due) % 40 != 0) return;
            EndBreak(p);
            if (p.Doing != null || p.Queue.Count > 0 || !p.Autonomous)
                r.Outcome = "Другие планы мешают выйти к соседу.";
            else
            {
                string reason = Start(p,new Command { Kind = Order.Help },true);
                if (reason == null) { r.Scheduled = true; r.Outcome = "Работа у Михаила началась."; }
                else r.Outcome = reason;
            }
        }

        void ReplyToRoof(Person p, bool yes, bool auto)
        {
            var r = State.Roof;
            r.State = yes ? Reply.Promised : Reply.Refused;
            r.Version++;
            r.Automatic = auto;
            if (!yes) r.Trust -= 3;
            r.Outcome = (auto ?  "Решение без вмешательства. " : "") + (yes ? "Помогу в " + Rules.Time(r.Due) + "." :
                "Не смогу. Доверие Михаила −3.");
            if(r.Fee>0) r.Outcome+=" Михаил заплатит 80 руб. после ремонта.";
            r.Cause = Record(p,r.Outcome,r.Cause,yes ? 0 : -3);
        }

        void ResolveRoof(Person p, bool success)
        {
            var r = State.Roof;
            int trust=success?(r.Fee>0?4:12):-10;
            r.Trust+=trust;
            if(success && r.Fee>0)
            {
                p.Wallet+=r.Fee;
                State.Ledger.Add(new Transfer { Operation=r.Operation, From=r.From, To=1000+p.Id, Cents=r.Fee,
                    Description="Работа на крыше", Tick=State.Tick });
            }
            r.State = success ? Reply.Kept : Reply.Broken;
            r.Outcome = success ? (r.Fee>0?"Ремонт оплачен. Личные +80 руб. Доверие +4.":"Крыша готова. Доверие Михаила +12.") :
                "Обещание сорвано. " + (r.Scheduled ? "Не успел закончить работу." : r.Outcome) + " Доверие −10.";
            r.Cause = Record(p,r.Outcome,r.Cause,trust);
        }
    }

    public sealed class Clock
    {
        public readonly int Hertz;
        public int Speed = 1;
        public double Debt { get; private set; }
        public void DebtReset() => Debt = 0;
        public Clock(int hertz = 20) { Hertz = hertz; }
        public void Advance(double seconds, System.Action tick)
        {
            if (Speed == 0) return;
            Debt += seconds * Hertz * Speed;
            for (int i = 0; i < 16 && Debt >= 1; i++) { tick(); Debt--; }
        }
    }
}
