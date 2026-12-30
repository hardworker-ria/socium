namespace Socium
{
    public sealed partial class World
    {
        static Cell Platform(Passenger r) => new Cell(21+r.Seat,4);
        void Disembark(Person p)
        {
            var d=State.District;
            var rider=d.Rider(p.Id);
            if(d.Elapsed(State.Tick)<57630+15*rider.Seat) return;
            var at=Platform(rider);
            for(int i=0;i<11;i++)
            {
                var cell=at.Offset(i%2==0?i/2:-(1+i/2),0);
                if(Grid.Busy(cell) || !Grid.Free(cell)) continue;
                p.At=p.Next=cell;
                p.Away=false;
                p.Facing=0;
                p.Satiety=72;
                p.Energy=52;
                Grid.Occupy(p);
                p.DecideAt=State.Tick+15;
                Record(p,"Вернулся утренним рейсом. Иду домой.");
                break;
            }
        }

        void Neighbour(Person p)
        {
            if(p.DecideAt>State.Tick) return;
            var d=State.District;
            var r=d.Rider(p.Id);
            var t=d.Elapsed(State.Tick);
            p.DecideAt=State.Tick+40;
            if(r==null) return;
            void Go(Cell target,int stage,string thought)
            {
                if(!Grid.Free(target)) return;
                routes[p.Id].Clear();
                p.ChangedAt=State.Tick;
                p.Doing=new Activity { Kind=Order.Commute,Stage=stage,Phase=Phase.Walking,Target=target,
                    Duration=1,Why=thought,Lease=State.Tick+1600,Automatic=true };
                p.Thought=thought;
            }
            if(d.Settled || r.Left)
            {
                bool boarding=r.Boarded && t<District.Departure+670;
                Cell dest=boarding?Platform(r):r.Home;
                if(boarding && p.At==dest && t>=District.Departure+40)
                {
                    p.Away=true;
                    Grid.Release(p.At);
                    Record(p,"Сажусь в автобус. Вернусь в восемь утра.");
                    return;
                }
                if(p.At!=dest) Go(dest,2,boarding?"Выхожу на посадку.":"Иду домой.");
                return;
            }
            if(t>=r.Leaves && (p.Id!=9 || d.Escorted || d.Cab))
            {
                Cell seat=District.Seat(r.Seat);
                if(p.At!=seat || !r.Arrived) Go(seat,1,"Иду на остановку. Хочу успеть до темноты.");
                return;
            }
            if(State.Tick<p.NextBreak) return;
            p.NextBreak=State.Tick+580+p.Id*41;
            // Small errands around the workplace before setting out for the bus.
            var spot=p.At==r.Home?r.Home.Offset(p.Id%2==0?2:-2,-1):r.Home;
            if(!Grid.Busy(spot) && Grid.Free(spot)) Go(spot,0,p.At==r.Home?"Зайду к соседям перед сменой.":"Заберу вещи.");
        }

        void Arrive(Person p)
        {
            var a=p.Doing;
            var d=State.District;
            var r=d.Rider(p.Id);
            if(a.Stage==1 && !d.Settled && !r.Left)
            {
                bool first=!r.Arrived;
                r.Arrived=true;
                if(first && State.Shop.InHall) r.Warmth=System.Math.Min(100,r.Warmth+18);
                if(first) Bulletin(p.FirstName+" ждёт в зале. "+(d.Ready(r)?"Поеду.":"Пока сомневаюсь."),p);
                p.Facing=p.At.Z==8?0:2;
            }
            else if(a.Stage==2) { r.Arrived=false; d.LastChange=State.Tick; p.Facing=2; p.Thought=d.Dividend?"Я дома.":r.Boarded?"Рейс остался. Успею к смене.":"Завтра попробую ещё раз."; }
            else p.Thought=p.At==r.Home?"Пора собираться.":"Как там дела у остановки?";
            Release(p);
        }
    }
}
