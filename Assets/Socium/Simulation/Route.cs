using System;

namespace Socium
{
    public sealed partial class World
    {
        public static bool ValidDistrict(WorldState w,Map map)
        {
            var d=w.District;
            if(d==null) return w.Air.Count==0;
            if(w.Shop==null || !w.Inside(d.HeaterAt) || w.Pies<0 || w.Spares<0 || (uint)d.Chapter>=RouteStories.Scenes.Length ||
                d.Answer < -1 || d.Answer>1 || !Enum.IsDefined(typeof(Service),d.Service) ||
                d.Start<0 || d.Start>w.Tick || d.Elapsed(w.Tick)>=86400 || d.Neighbours.Count!=7) return false;
            var food=d.Food;
            if(food==null || double.IsNaN(food.Temperature) || Math.Abs(food.Temperature)>100 ||
                food.Lots.Count>Pantry.Capacity || w.Pies>Pantry.Capacity || food.Lots.Count!=0 && food.Quantity!=w.Pies ||
                food.Booked && (w.Pies<Pantry.Delivery || d.Service!=Service.Running || d.Dividend) ||
                food.OnPlate && w.Stock==0) return false;
            foreach(var lot in food.Lots)
                if(lot.Count<1 || lot.Count>Pantry.Capacity || double.IsNaN(lot.Exposure) || lot.Exposure<0 || lot.Exposure>=Pantry.Limit) return false;
            var ids=new System.Collections.Generic.HashSet<int>();
            var seats=new System.Collections.Generic.HashSet<int>();
            foreach(var r in d.Neighbours)
                if(!ids.Add(r.Id) || !seats.Add(r.Seat) || (uint)r.Seat>=7 || (uint)r.Warmth>100 ||
                    !map.Free(r.Home) || w.Find(r.Id)==null) return false;
            for(int id=3;id<=10;id++) if(id!=4 && !ids.Contains(id)) return false;
            var anchors=new System.Collections.Generic.HashSet<Cell>();
            foreach(var room in w.Air)
                if(!anchors.Add(room.Anchor) || !map.Sheltered(room.Anchor) || map.RoomArea(room.Anchor)!=room.Volume ||
                    double.IsNaN(room.Celsius) || Math.Abs(room.Celsius)>100) return false;
            return true;
        }
        void Bulletin(string text,Person p=null,long cause=0)
        {
            var d=State.District;
            d.News=text;
            d.LastChange=State.Tick;
            Record(p,text,cause,at:District.Stop);
        }

        public static string ChoiceError(WorldState w,int option)
        {
            var d=w.District;
            if(d==null || d.Settled || d.Answer!=-1 || option<0 || option>1) return "Ответ уже дан";
            bool a=option==0;
            int price=d.Chapter switch {
                1=>a?120:0,3=>a?65:90,4=>a?35:0,5=>a?95:0,6=>a?40:0,7=>a?55:0,9=>a?0:135,_=>0 };
            if(w.Funds<price*100) return "В кассе нужно "+price+" руб.";
            if(d.Chapter==2 && a && w.AvailableWood<3 || d.Chapter==6 && !a && !d.Sealed && w.AvailableWood<2)
                return "Не хватает свободных досок";
            if(d.Chapter==7 && d.Escorted) return "Галина уже в пути";
            return null;
        }
        void Income(string operation,int rubles,string text)
        {
            State.Balance+=100*rubles;
            State.Ledger.Add(new Transfer { Operation=operation, From=99, To=1, Cents=100*rubles, Tick=State.Tick, Description=text });
        }
        string Respond(Person p,Command c)
        {
            var d=State.District;
            if(d==null || c.Version!=d.Revision) return "Разговор уже завершён";
            string err=ChoiceError(State,c.Index);
            if(err!=null) return err;
            bool a=c.Index==0;
            var scene=RouteStories.Scenes[d.Chapter];
            void Spend(int rubles) => Pay(c,rubles*100,scene.Title);
            string result;
            switch(d.Chapter)
            {
                case 0:
                    d.Kiosk=!a;
                    if(a) d.Reputation++;
                    else Income(c.Id,180,"Аванс киоска");
                    result=a?"Соседи за нас. Общая поддержка выросла.":"Киоск дал аванс. Продайте два стола до рейса или потеряете 2 доверия.";
                    break;
                case 1:
                    if(a) { Spend(120); State.Planks+=5; d.Parts+=2; }
                    else { d.Parts++; d.Rider(10).Support+=2; }
                    result=a?"Борис привёз доски и детали.":"Школьники благодарны. Борис за нас.";
                    break;
                case 2:
                    if(a) { State.Planks-=3; d.Coats=true; }
                    else Income(c.Id,65,"Продажа ткани");
                    result=a?"С одеялами пассажиры мёрзнут вдвое медленнее.":"Выручили 65 руб. Зал придётся хорошо протопить.";
                    break;
                case 3:
                    Spend(a?65:90);
                    if(a) d.LineFixed=true;
                    else
                    {
                        var tech=State.Find(6);
                        Release(tech);
                        tech.Owner=1;
                        tech.Priority=0;
                        tech.NextBreak=State.Tick+600;
                        Record(tech,"В вашей бригаде. Поручите мне фонарь и резерв.");
                    }
                    result=a?"Антон заменил изолятор. Линия выдержит дождь.":"Антон в бригаде. Он справится с электрикой быстрее, но не поедет.";
                    break;
                case 4:
                    if(a) { Spend(35); d.Reputation++; }
                    else d.Ad=true;
                    result=a?"Павел разнёс расписание по почтовым ящикам.":"Киоск доплатит по 50 руб. за каждый стол.";
                    break;
                case 5:
                    if(a) { Spend(95); d.Backup=true; }
                    else State.Planks+=4;
                    result=a?"Аккумулятор подключён к фонарю.":"Лесопилка привезла четыре доски.";
                    break;
                case 6:
                    if(a) { Spend(40); State.Planks+=4; }
                    else if(!d.Sealed) { d.Sealed=true; State.Planks-=2; }
                    else d.Rider(3).Support++;
                    result=a?"Получили ещё 4 доски.":"Михаил проверил окна. Теперь в зале не дует.";
                    break;
                case 7:
                    if(a) { Spend(55); d.Cab=true; }
                    result=a?"Такси подбросит Галину до начала улицы.":"Нужен доброволец. Выберите дело «Встретить Галину».";
                    break;
                case 8:
                    if(a) WarmRiders(26);
                    else foreach(var worker in State.People) if(worker.Owner==1)
                    {
                        worker.Energy=Math.Min(100,worker.Energy+35);
                        worker.Satiety=Math.Min(100,worker.Satiety+25);
                        worker.ChangedAt=State.Tick;
                    }
                    result=a?"Пассажиры в зале согрелись.":"Ребята поели и отдохнули.";
                    break;
                default:
                    if(a) d.Reputation++;
                    else { Spend(135); d.Battery=true; }
                    result=a?"Соседи передали новость друг другу.":"Вера поставила переносную лампу у дороги.";
                    break;
            }
            d.Answer=c.Index;
            d.Revision++;
            Bulletin(result,p);
            return null;
        }
        void WarmRiders(int gain)
        {
            foreach(var r in State.District.Neighbours) if(r.Arrived && !r.Left)
                r.Warmth=Math.Min(100,r.Warmth+gain);
        }

        void RouteTick()
        {
            var d=State.District;
            var t=State.Tick-d.Start;
            if(State.Tick%10==0) { Climate.Step(10); Cooling(); }
            if(t>=86400) { NextDay(d); return; }
            if(d.Settled)
            {
                if(t==18000) Bulletin("Мороз −6 °C. У кровати "+Climate.At(State.Bed).ToString("0.0")+" °C. Проверьте питание и утепление.");
                if(t>=57600 && !d.Dividend)
                {
                    d.Dividend=true;
                    d.Outage=false;
                    if(d.Service==Service.Running) Morning(d);
                    else Bulletin("Утром автобус не свернул к посёлку. Следующий осмотр вечером.");
                }
                return;
            }
            if(d.Chapter+1<RouteStories.Scenes.Length && t>=RouteStories.Scenes[d.Chapter+1].Time)
            {
                if(d.Answer==-1)
                {
                    if(d.Chapter==7 && !d.Escorted) d.Rider(9).Support--;
                    Record(null,"Разговор пропущен. "+RouteStories.Scenes[d.Chapter].Title+".");
                }
                d.Chapter++;
                d.Answer=d.Chapter==7 && d.Escorted?1:-1;
                d.Revision++;
                var incoming=RouteStories.Scenes[d.Chapter];
                Bulletin(d.Answer==1?"Галина в безопасности. Соседи хотят поехать вместе.":incoming.Speech,State.Find(incoming.Speaker));
            }
            if(t==3600) Bulletin("Пошёл дождь. На улице +3 °C. Без печи зал быстро остынет.");
            if(t==7900)
            {
                d.Outage=true;
                Bulletin(d.Lit?"В посёлке отключили свет. У остановки фонарь работает.":"На линии авария. Проверьте фонарь и подключите резерв.");
            }
            if(t==District.Departure-440) Bulletin("Автобус вышел с моста. Осталось семь минут до проверки.");
            if(State.Tick%30==0)
            {
                foreach(var r in d.Neighbours)
                {
                    if(!r.Arrived || r.Left) continue;
                    Person visitor=State.Find(r.Id);
                    if(!District.InHall(visitor.At)) { r.Arrived=false; continue; }
                    double temp=Climate.At(visitor.At);
                    int delta=temp<12?(d.Coats?-1:-2):temp<16?0:2;
                    r.Warmth=Math.Clamp(r.Warmth+delta,0,100);
                    if(r.Warmth==0)
                    {
                        r.Left=true;
                        Bulletin(visitor.FirstName+" уходит греться домой. Ждать больше не может.",visitor);
                    }
                }
            }
            if(t>=District.Departure)
            {
                foreach(var r in d.Neighbours) if(!District.InHall(State.Find(r.Id).At)) r.Arrived=false;
                bool bad=d.Kiosk && State.Shop.Sold-d.StartSold<2;
                if(bad) d.Reputation-=2;
                if(d.Days==0 && State.Roof.State==Reply.Kept) d.Rider(3).Support+=2;
                else if(d.Days==0 && State.Roof.State==Reply.Broken) d.Rider(3).Support-=2;
                d.Seats=d.CountReady();
                bool won=d.Board && d.Lit && d.Seats>=4;
                d.Service=won?Service.Running:Service.Bypassed;
                if(won) d.Routes++;
                foreach(var r in d.Neighbours) r.Boarded=won && d.Ready(r);
                d.Result=won?$"Сели {d.Seats}. Рейс оставили. В 08:00 ждите 140 руб. и 4 доски.":
                    "Автобус проехал мимо. "+(!d.Board?"Не было знака. ":"")+(!d.Lit?"Не было света. ":"")+
                    (d.Seats<4?$"Ждали {d.Seats} из 4. ":"")+(bad?"Подвели киоск. ":"")+"Завтра ещё одна попытка.";
                d.Revision++;
                Bulletin(d.Result);
            }
        }

        void NextDay(District d)
        {
            d.Start+=86400;
            d.Days++;
            var tech=State.Find(6);
            if(tech.Owner==1)
            {
                Release(tech);
                tech.Queue.Clear();
                RelinquishBedroom(tech);
                tech.Owner=2;
                tech.Autonomous=true;
            }
            d.Answer=-1;
            d.Chapter=0;
            d.Revision++;
            d.Seats=d.Lots=d.WoodLoads=d.Printed=d.Tea=0;
            d.StartSold=State.Shop.Sold;
            d.Reputation=(d.Service==Service.Running?1:0)+(d.Food.Paid?1:0);
            d.Food.Paid=false;
            d.LineFixed=false;
            d.Battery=d.Kiosk=d.Outage=d.Ad=d.Cab=d.Escorted=d.Dividend=false;
            d.Service=Service.Undecided;
            d.Result="";
            foreach(var rider in d.Neighbours)
            {
                rider.Warmth=63;
                rider.Served=rider.Arrived=rider.Left=rider.Boarded=false;
                var p=State.Find(rider.Id);
                if(p.Owner==2)
                {
                    p.DecideAt=p.ChangedAt=State.Tick;
                    p.Energy=74;
                    p.Satiety=73;
                }
            }
            Bulletin("Начинается новая смена. Постройки и вчерашние знакомства остались.");
        }
    }
}
