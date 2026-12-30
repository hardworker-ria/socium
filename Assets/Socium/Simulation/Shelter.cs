using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class Map
    {
        readonly List<bool> covered=new List<bool>();
        public static bool MainHouse(Cell at) => at.X>=8 && at.X<15 && at.Z>=11 && at.Z<16;
        public bool Sheltered(Cell at) => RoomArea(at)>0 && covered[rooms[Index(at)]];
        public string CoverError(Cell at,List<Cell> missing)
        {
            missing.Clear();
            if(RoomArea(at)==0) return "Замкните стены комнаты и оставьте дверь";
            if(Sheltered(at)) return "Здесь уже есть крыша";
            foreach(var p in w.People)
                if(p.Doing?.Covering==true && SameRoom(p.Doing.Tiles[0],at)) return "Здесь уже строят крышу";
            for(int i=0;i<rooms.Length;++i)
            {
                if(rooms[i]!=rooms[Index(at)]) continue;
                var cell=new Cell(i%Rules.Size,i/Rules.Size);
                if(!MainHouse(cell) && !w.Cover.Contains(cell)) missing.Add(cell);
            }
            int cost=Rules.RoofCost(missing.Count);
            return w.AvailableWood<cost || w.Funds<cost*Rules.WallPrice?"Не хватает досок или денег":null;
        }
    }

    public sealed partial class World
    {
        string RoofPlan(Person p,Command cmd)
        {
            if((p.Doing!=null && p.Doing.Kind!=Order.Break) || p.Queue.Count>0) return "Сначала освободите строителя";
            var tiles=new List<Cell>();
            string err=Grid.CoverError(cmd.At,tiles);
            if(err!=null) return err;
            if(!Grid.Path(p.Next,Rules.Depot,scratch)) return "Нет пути к складу";
            if(!Grid.Path(Rules.Depot,cmd.At,scratch)) return "Выберите свободную клетку внутри комнаты";
            EndBreak(p);
            p.Doing=new Activity { Kind=Order.Haul, Tiles=tiles, Site=new Edge(cmd.At), Target=Rules.Depot, Operation=cmd.Id,
                Phase=Phase.Walking, Lease=State.Tick+1200, Duration=24, Why="Пол и крыша",
                Cause=Record(p,$"За досками для крыши. Площадь {tiles.Count} кв. м.") };
            return null;
        }
        void CoverRoom(Person p)
        {
            var a=p.Doing;
            if(a.Kind==Order.Haul)
            {
                a.Kind=Order.Work;
                a.Target=a.Site.At;
                a.Phase=Phase.Walking;
                a.Duration=(p.Skill==2?65:110)*a.Units*100/p.WorkRate(State.Tick);
                a.Lease=State.Tick+1200;
                a.Elapsed=0;
                Record(p,"Несу настил и кровлю.",a.Cause);
                return;
            }
            foreach(var cell in a.Tiles)
                if(Grid.RoomArea(cell)==0 || State.Cover.Contains(cell))
                {
                    Release(p);
                    Record(p,"Контур изменился. Установку крыши отменили.",a.Cause);
                    return;
                }
            State.Cover.AddRange(a.Tiles);
            State.Planks-=a.Units;
            Pay(new Command { Id=a.Operation },Rules.WallPrice*a.Units,"Пол и крыша");
            p.Doing=null;
            Release(p);
            ChangedMap();
            Record(p,"Крыша и пол готовы. Кровать можно перенести внутрь.",a.Cause);
        }
    }
}
