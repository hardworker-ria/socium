using System;

namespace Socium
{
    public sealed partial class World
    {
        string Priority(Person person,Command c)
        {
            var d=State.District;
            if(d==null || (uint)c.Index>1 || c.Version!=d.ElectricalVersion) return "Режим щитка изменился";
            d.HomeFirst=c.Index==1;
            d.ElectricalVersion++;
            Bulletin(d.HomeFirst?"Батарея получит ток первой. На резерве у остановки будет темно.":
                "Приоритет фонаря. Если работает только резерв, дом будет остывать.",person);
            return null;
        }
        public static Cell WorkSite(WorldState w,TaskSpec task) => task.Job==Repair.Radiator?w.BedSide:task.Site;
        public static string JobError(WorldState w,TaskSpec task)
        {
            var d=w.District;
            if(d==null) return "Здесь нет остановки";
            var worker=w.Assigned(task.Job);
            if(worker!=null) return "Занимается "+worker.FirstName;
            switch(task.Job)
            {
                case Repair.Reclaim:
                    if(!w.Shop.InHall || w.Shop.Resale) return "В зале нет свободного стола";
                    break;
                case Repair.GridRepair: if(d.LineFixed) return "Линия исправна"; break;
                case Repair.Insulate: if(d.Insulated) return "Утеплитель установлен"; break;
                case Repair.Radiator: if(d.HeaterAt==w.Bed) return "Батарея уже у кровати"; break;
                case Repair.Salvage: if(d.Lots>=3) return "Ящики закончились"; break;
                case Repair.SplitLogs: if(d.WoodLoads>=4) return "Дров на сегодня больше нет"; break;
                case Repair.Sign: if(d.Board) return "Табличка на месте"; break;
                case Repair.Light: if(d.Light) return "Фонарь исправен"; break;
                case Repair.Glazing: if(d.Sealed) return "Окна утеплены"; break;
                case Repair.Stove: if(d.Heater) return "Печь уже стоит"; break;
                case Repair.Generator: if(d.Backup || d.LineFixed) return "Сеть защищена"; break;
                case Repair.Fuel:
                    if(!d.Heater) return "Сначала сложите печь";
                    if(d.FireUntil-w.Tick>4500) return "Поленница полна";
                    break;
                case Repair.Tea: if(d.Inside==0) return "Дождитесь первых пассажиров"; break;
                case Repair.Escort:
                    if(d.Cab || d.Escorted || d.Settled) return "Галина в безопасности";
                    if(w.Tick-d.Start<7600) return "Галина на работе до 18:06";
                    break;
                case Repair.Posters: if(d.Printed>=2) return "Все доски объявлений заняты"; break;
                case Repair.Kitchen: if(w.Pies>Pantry.Capacity-5) return "Кладовая заполнена"; break;
            }
            if(task.Parts>w.Spares) return "Нужна деталь с грузового двора или со склада";
            if(task.Fee>w.Funds) return "Недостаточно денег в кассе";
            if(task.Boards>w.AvailableWood) return "Нужны свободные доски";
            return null;
        }
        string StartRepair(Person p,Command cmd)
        {
            if(State.District==null || cmd.Index<1 || cmd.Index>Tasks.All.Length) return "Неизвестная задача";
            var task=Tasks.Get((Repair)cmd.Index);
            string issue=JobError(State,task);
            if(issue!=null) return issue;
            if(p.Doing!=null && p.Doing.Kind!=Order.Break || p.Queue.Count>0) return "Выберите свободного жителя или прервите его дело";
            if(p.Energy<16 || p.Satiety<14) return "Нужен отдых или еда";
            bool pickup=task.Boards+task.Parts>0;
            Cell from=pickup?Rules.Depot:p.Next;
            var site=WorkSite(State,task);
            if(task.Job==Repair.Radiator && !Grid.Sheltered(State.Bed)) return "Сначала поставьте кровать под крышу";
            if(!Grid.Path(p.Next,from,scratch) || !Grid.Path(from,site,scratch)) return "Нет пути к работе";
            EndBreak(p);
            routes[p.Id].Clear();
            p.Doing=new Activity { Kind=Order.TownWork,Repair=task.Job,Operation=cmd.Id,Stage=pickup?0:1,Why=task.Name,
                Target=pickup?from:site,Duration=pickup?30:task.Work,Phase=Phase.Walking,Lease=State.Tick+1600,
                Cause=Record(p,task.Name+(pickup?". Заберу материалы на складе.":". Выхожу.")) };
            return null;
        }
        void RepairTick(Person p)
        {
            var a=p.Doing;
            var spec=Tasks.Get(a.Repair);
            var d=State.District;
            p.Facing=a.Stage==0?2:a.Repair==Repair.Light || a.Repair==Repair.Sign?2:0;
            a.Lease=State.Tick+1200;
            if(a.Stage==0)
            {
                if(++a.Elapsed<a.Duration) return;
                a.Stage=1;
                a.Elapsed=0;
                a.Target=WorkSite(State,spec);
                a.Duration=spec.Work;
                a.Phase=Phase.Walking;
                Record(p,"Материалы со мной. "+spec.Name+".",a.Cause);
                return;
            }
            // Fractional labour accumulates in hundredths, independent of render speed.
            a.Source+=p.WorkRate(State.Tick)+(p.Skill==spec.Skill?50:0);
            a.Elapsed=a.Source/100;
            if(a.Elapsed<a.Duration) return;
            string message="";
            bool duplicate=spec.Job==Repair.GridRepair && d.LineFixed || spec.Job==Repair.Generator && (d.LineFixed || d.Backup) ||
                spec.Job==Repair.Radiator && (a.Target!=State.BedSide || !Grid.Sheltered(State.Bed)) || spec.Job==Repair.Glazing && d.Sealed || spec.Job==Repair.Escort && (d.Settled || d.Cab);
            if(!duplicate)
            {
                State.Planks-=spec.Boards;
                d.Parts-=spec.Parts;
                if(spec.Fee>0) Pay(new Command { Id=a.Operation },spec.Fee,spec.Name);
                switch(a.Repair)
                {
                    case Repair.Reclaim:
                        State.Shop.InHall=false;
                        State.Shop.Joiner=0;
                        State.Shop.Revision++;
                        State.Planks+=Workshop.ReclaimedWood;
                        message="Разобрали стол. Вернули две доски на склад.";
                        break;
                    case Repair.GridRepair:
                        d.LineFixed=true;
                        message="Магистраль восстановлена. Хватит и фонарю, и батарее.";
                        break;
                    case Repair.Insulate:
                        d.Insulated=true;
                        Climate.Rebuild(Grid);
                        message="Утеплитель закрыт досками. Стены дома остывают медленнее.";
                        break;
                    case Repair.Radiator:
                        d.HeaterAt=State.Bed;
                        d.Mounted=true;
                        message="Радиатор подведён к кровати. Проверьте питание.";
                        break;
                    case Repair.Sign: d.Board=true; message="Знак 27 снова виден с дороги."; break;
                    case Repair.Light: d.Light=true; message=d.Lit?"Фонарь загорелся.":"Фонарь цел. Теперь нужно электричество."; break;
                    case Repair.Generator: d.Backup=true; message="Резерв подключён. Теперь свет не погаснет."; break;
                    case Repair.Salvage: d.Lots++; d.Parts++; State.Planks+=4; message="Из ящиков вышло 4 доски и 1 деталь."; break;
                    case Repair.SplitLogs: d.WoodLoads++; State.Planks+=5; message="С лесопилки привезли 5 досок."; break;
                    case Repair.Glazing: d.Sealed=true; message="Из окон больше не дует."; break;
                    case Repair.Stove: d.Heater=true; message="Печь готова. Теперь нужны дрова."; break;
                    case Repair.Fuel:
                        d.FireUntil=Math.Max(d.FireUntil,State.Tick)+3000;
                        message="Дров хватит до "+Rules.Time(d.FireUntil)+".";
                        break;
                    case Repair.Tea: WarmRiders(State.Shop.InHall?60:36); d.Tea++; message="Горячий чай согрел всех, кто уже пришёл."; break;
                    case Repair.Posters: d.Printed++; d.Reputation++; message="Расписание вывешено. Доверие жителей +1."; break;
                    case Repair.Escort:
                        d.Escorted=true;
                        d.Rider(9).Support+=2;
                        message="Галина согласилась идти вместе.";
                        break;
                    case Repair.Kitchen: d.Food.Add(5); State.Pies+=5; message="В холодильнике 5 новых пирожков."; break;
                }
                p.Satiety=Math.Max(0,p.Satiety-7);
                p.Energy=Math.Max(0,p.Energy-9);
            }
            else message="Соседи уже решили вопрос. Материалы возвращены.";
            p.Doing=null;
            Release(p);
            Bulletin(message,p,a.Cause);
            if(a.Repair==Repair.Escort && !duplicate)
            {
                Start(p,new Command { Kind=Order.Walk,At=new Cell(25,6) },false);
            }
        }
        string Restock(Person p,Command c)
        {
            if(State.District==null || State.Funds<7500) return "Деталь стоит 75 руб.";
            Pay(c,7500,"Запасная деталь");
            State.District.Parts++;
            Bulletin("На складе новая деталь для электрика.",p);
            return null;
        }
    }
}
