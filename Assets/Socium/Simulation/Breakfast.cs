namespace Socium
{
    public sealed partial class World
    {
        string PieError(Command cmd)
        {
            var f=State.District?.Food;
            if(f==null || cmd.Version!=f.Revision || State.Stock!=0 || f.Available<1) return "Эта порция уже занята";
            return null;
        }
        void PlatePie(Person p)
        {
            var d=State.District;
            d.Food.TakeMeal();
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
            if(!f.Booked && f.Available<Pantry.Delivery) return "Нужно четыре пирожка. Испеките их в пекарне.";
            f.Booked=!f.Booked;
            f.Revision++;
            Bulletin(f.Booked?"Четыре пирожка отложены для больницы. Сохраните их до 08:00.":"Отменили заказ. Пирожки снова можно есть.",person);
            return null;
        }
        void Cooling()
        {
            var d=State.District;
            var f=d.Food;
            bool booked=f.Booked;
            int lost=f.Chill(Climate.At(Pantry.Site),d.Circuit.Fridge,10);
            if(lost==0) return;
            State.Pies-=lost;
            Bulletin($"Пирожки испортились от тепла. Потеряно {lost}. Проверьте питание холодильника."+
                (booked && !f.Booked?" Заказ в больницу отменён: не осталось четырёх порций.":""));
        }
        void Morning(District d)
        {
            var f=d.Food;
            Income("route/"+d.Start,140,"Утренний рейс");
            State.Planks+=4;
            if(f.Booked)
            {
                f.TakeDelivery();
                State.Pies-=Pantry.Delivery;
                f.Paid=true;
                f.Delivered++;
                Income("breakfast/"+d.Start,Pantry.Price,"Завтрак для больницы");
                Bulletin("Доставлены 4 пирожка. Больница заплатила 115 руб. Автобус привёз 4 доски и 140 руб.");
            }
            else Bulletin("Утренним автобусом привезли 4 доски и оплату 140 руб.");
        }
    }
}
