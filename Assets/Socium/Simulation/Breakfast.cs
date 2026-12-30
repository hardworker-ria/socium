namespace Socium
{
    public sealed partial class World
    {
        string ServePie(Person p,Command cmd)
        {
            var f=State.District?.Food;
            if(f==null || cmd.Version!=f.Revision || State.Stock!=0 || State.Pies<=f.Reserve) return "Эта порция уже занята";
            if(!Grid.Usable(Order.Eat) || !Grid.Path(p.Next,Grid.Use(Order.Eat,default),scratch)) return "Нет пути к столу";
            PlatePie(p);
            return Start(p,new Command { Kind=Order.Eat,Version=State.AppleVersion },false);
        }
        void PlatePie(Person p)
        {
            var d=State.District;
            d.Food.Take(1);
            d.Food.OnPlate=true;
            d.LastChange=State.Tick;
            State.Pies--;
            State.Stock=1;
            State.AppleVersion++;
            Record(p,"Беру пирожок из холодильника.");
        }
        string Pack(Person person,Command cmd)
        {
            var d=State.District;
            if(d==null || d.Service!=Service.Running || d.Dividend || d.Elapsed(State.Tick)>=57600)
                return "Заказ доступен после удачного рейса до 08:00";
            var f=d.Food;
            if(cmd.Version!=f.Revision || cmd.Index!=(f.Booked?0:1)) return "Запасы уже изменились";
            if(!f.Booked && State.Pies<Pantry.Delivery) return "Нужно четыре пирожка. Испеките их в пекарне.";
            f.Booked=!f.Booked;
            f.Revision++;
            Bulletin(f.Booked?"Четыре пирожка отложены для больницы. Сохраните их до 08:00.":"Отменили заказ. Пирожки снова можно есть.",person);
            return null;
        }
        void Cooling()
        {
            var d=State.District;
            var f=d.Food;
            int lost=f.Chill(Climate.At(Pantry.Site),d.Circuit.Fridge,10);
            if(lost==0) return;
            State.Pies-=lost;
            Bulletin($"Пирожки испортились от тепла. Потеряно {lost}. Проверьте питание холодильника.");
        }
        void Morning(District d)
        {
            var f=d.Food;
            Income("route/"+d.Start,140,"Утренний рейс");
            State.Planks+=4;
            if(f.Booked)
            {
                f.Take(Pantry.Delivery);
                State.Pies-=Pantry.Delivery;
                f.Booked=false;
                f.Paid=true;
                f.Delivered++;
                Income("breakfast/"+d.Start,Pantry.Price,"Завтрак для больницы");
                Bulletin("Доставлены 4 пирожка. Больница заплатила 115 руб. Автобус привёз 4 доски и 140 руб.");
            }
            else Bulletin("Утренним автобусом привезли 4 доски и оплату 140 руб.");
        }
    }
}
