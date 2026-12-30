using System.Collections.Generic;

namespace Socium
{
    // One scratch buffer per simulation, deterministic tie break by insertion order.
    public sealed partial class Map
    {
        readonly WorldState w;
        readonly HashSet<Edge> walls = new HashSet<Edge>();
        readonly HashSet<Cell> busy = new HashSet<Cell>();
        readonly List<Cell> open = new List<Cell>(128);
        readonly int[] cost;
        readonly Cell[] parent;
        readonly bool[] fixedCells;
        readonly int[] seen;
        int generation;
        public long Searches { get; private set; }
        public Map(WorldState w)
        {
            this.w=w;
            int cells=w.Span*w.Span;
            cost=new int[cells]; seen=new int[cells]; parent=new Cell[cells];
            fixedCells=new bool[cells];
            if(w.District!=null)
            {
                foreach(var at in District.Trees) fixedCells[Index(at)]=true;
                foreach(var b in District.Blocks)
                    for(int i=-2;i<=2;++i) for(int j=0;j<4;++j) fixedCells[Index(b.Offset(i,j))]=true;
                foreach(var c in new[]{District.Stove,new Cell(26,5),new Cell(20,11)}) fixedCells[Index(c)]=true;
            }
            Rebuild();
        }
        public void Rebuild()
        {
            rooms=null;
            walls.Clear();
            foreach (var e in w.Walls) walls.Add(e);
            if (w.DoorBlocked) walls.Add(Rules.Door);
            busy.Clear();
            foreach (var p in w.People) if(!p.Away) Occupy(p);
        }
        public void Occupy(Person p) { busy.Add(p.At); busy.Add(p.Next); }
        public void Release(Cell c) => busy.Remove(c);
        public bool Busy(Cell c) => busy.Contains(c);
        public bool Closed(Edge e) => walls.Contains(e);
        public static readonly Cell[] Obstacles = {
            new Cell(8,15), new Cell(9,13), new Cell(14,15), new Cell(5,12), new Cell(17,12),
            new Cell(7,7), new Cell(16,8), new Cell(17,8), new Cell(6,16), new Cell(19,16), new Cell(12,7)
        };
        public static bool Fixed(Cell c)
        {
            if (c == Rules.Table) return true;
            foreach (var o in Obstacles) if (o == c) return true;
            return false;
        }
        Cell? previewBed, previewHead;
        Map preview;
        Map Preview()
        {
            if(preview==null) preview=new Map(w);
            else preview.Rebuild();
            preview.previewBed=preview.previewHead=null;
            return preview;
        }
        bool ConnectedDistrict(List<Cell> path)
        {
            if(w.District==null) return true;
            foreach(var task in Tasks.All) if(!Path(Rules.Depot,task.Site,path)) return false;
            foreach(var r in w.District.Neighbours) if(!Path(Rules.Depot,r.Home,path)) return false;
            return true;
        }
        public bool Free(Cell c) => w.Inside(c) && !fixedCells[Index(c)] && c != (previewBed??w.Bed) && c != (previewHead??w.Head) && !Fixed(c) && (w.Shop==null || c!=Workshop.Bench);
        public Cell Use(Order kind, Cell at) => kind switch
        {
            Order.Eat => Rules.Table.Offset(0,-1),
            Order.Sleep => w.BedSide,
            Order.Help => Rules.Gate, _ => at
        };
        public bool Usable(Order kind) =>
            kind == Order.PickFruit ? !Closed(Edge.Between(Rules.Orchard,Rules.Orchard.Offset(1,0))) :
            kind == Order.Production ? !Closed(Edge.Between(Workshop.Station,Workshop.Bench)) :
            kind != Order.Eat && kind != Order.Sleep ||
            !Closed(Edge.Between(Use(kind, default), kind == Order.Eat ? Rules.Table : w.Bed));

        int Index(Cell c) => c.X + c.Z * w.Span;
        public bool Path(Cell start, Cell goal, List<Cell> reverse, bool avoidPeople = false)
        {
            Searches++;
            reverse.Clear();
            if (!Free(goal) || !Free(start)) return false;
            if (start == goal) return true;
            generation++;
            open.Clear();
            open.Add(start);
            seen[Index(start)] = generation;
            cost[Index(start)] = 0;
            while (open.Count != 0)
            {
                int best = 0, score = int.MaxValue;
                for (int i = 0; i < open.Count; ++i)
                {
                    int f = cost[Index(open[i])] + open[i].Distance(goal);
                    if (f < score) { best = i; score = f; }
                }
                Cell c = open[best];
                open.RemoveAt(best);
                if (c == goal)
                {
                    for (; c != start; c = parent[Index(c)]) reverse.Add(c);
                    return true;
                }
                int g = cost[Index(c)] + 1;
                foreach (var dir in Rules.Directions)
                {
                    Cell n = c.Offset(dir.X, dir.Z);
                    if (!Free(n) || Closed(Edge.Between(c,n)) || (avoidPeople && Busy(n))) continue;
                    int j = Index(n);
                    if (seen[j] != generation) { seen[j] = generation; open.Add(n); }
                    else if (g >= cost[j]) continue;
                    cost[j] = g;
                    parent[j] = c;
                }
            }
            return false;
        }

        public string BuildError(Edge e, bool remove, Person ownProject = null)
        {
            if (!w.Inside(e.At) || !w.Inside(e.Other)) return "Граница участка";
            if(w.District!=null && (!District.Shared(e.At) || !District.Shared(e.Other))) return "Это земля соседей";
            if(w.District!=null && (District.InHall(e.At) || District.InHall(e.Other)))
                return "Здесь общественный зал. Ремонт через меню станции";
            foreach (var p in w.People)
                if (p != ownProject && p.Doing?.Project==true && p.Doing.Contains(e))
                    return remove ? null : "Здесь уже есть чертёж";
            if (remove) return Closed(e) || w.Doors.Contains(e) ? null : "Здесь нет стены";
            if (Closed(e) || w.Doors.Contains(e)) return "Стена уже стоит";
            if (ownProject == null && (w.AvailableWood < 1 || w.Funds < Rules.WallPrice)) return "Не хватает досок или денег";
            if(w.Shop!=null && (e.Equals(Edge.Between(Workshop.Station,Workshop.Bench)) || e.Equals(Edge.Between(w.Bed,Use(Order.Sleep,default)))
                || e.Equals(Edge.Between(Rules.Table,Use(Order.Eat,default))) || e.Equals(Edge.Between(Rules.Depot,Rules.Depot.Offset(0,-1)))))
                return "Перекрыт доступ к предмету";
            if(w.Shop!=null && e.Equals(Edge.Between(Rules.Seat,Rules.Seat.Offset(0,1)))) return "Мешает скамейка";
            if (e.Equals(Edge.Between(w.Bed, w.Head))) return "Мешает кровать";
            foreach (var p in w.People)
                if (p.Stride > 0 && Edge.Between(p.At,p.Next).Equals(e)) return "Здесь проходит человек";
            return null;
        }
        public string BedError(Cell c,int facing=0)
        {
            if(w.District!=null && (!District.Shared(c) || !District.Shared(Rules.Step(c,facing)))) return "Это земля соседей";
            if(w.Assigned(Repair.Radiator)!=null) return "Дождитесь переноса батареи";
            if((uint)facing>3) return "Неверный поворот";
            var head=Rules.Step(c,facing);
            var side=Rules.Step(c,facing+3);
            if(w.District!=null && (District.InHall(c)||District.InHall(head))) return "Это зал ожидания";
            foreach (var p in w.People) if (p.Doing?.Kind == Order.Sleep) return "Кровать занята";
            if(w.Shop!=null && (c==Workshop.Bench || head==Workshop.Bench || side==Workshop.Bench || c==Workshop.Station || head==Workshop.Station ||
                w.Shop.Dropped && (c==w.Shop.Cargo || head==w.Shop.Cargo))) return "Мешает мастерская или груз";
            if (!w.Inside(c) || !w.Inside(head) || !w.Inside(side) || Fixed(c) || Fixed(head) || Fixed(side) || fixedCells[Index(c)] || fixedCells[Index(head)] || fixedCells[Index(side)]
                || Busy(c) || Busy(head) || Closed(Edge.Between(c,head)) || Closed(Edge.Between(c,side))
                || c == Rules.Depot || head == Rules.Depot || c == Use(Order.Eat,default) || head == Use(Order.Eat,default) || c == Rules.Gate || head == Rules.Gate)
                return "Для кровати и подхода нужно свободное место";
            if(w.Shop==null) return null;
            bool Obstructed(Edge door) => c==door.At || c==door.Other || head==door.At || head==door.Other;
            if(Obstructed(Rules.Door) || w.Doors.Exists(Obstructed)) return "Мешает открытию двери";
            var planned=Preview();
            planned.previewBed=c;
            planned.previewHead=head;
            foreach(var who in w.People)
            {
                var job=who.Doing;
                if(job==null) continue;
                if(job.Target==c || job.Target==head) return "Здесь запланировано действие";
                if(!job.Project || job.Covering) continue;
                if(job.Contains(Edge.Between(c,head)) || job.Contains(Edge.Between(c,side))) return "Пересечение с чертежом";
                planned.walls.Add(job.Site);
                foreach(var e in job.Remaining) if(!e.Equals(job.Portal)) planned.walls.Add(e);
                if(job.Site.Equals(job.Portal)) planned.walls.Remove(job.Site);
            }
            var path=new List<Cell>();
            bool Reach(Cell dest) => planned.Path(Rules.Depot,dest,path);
            if(!Reach(side) || !Reach(Workshop.Station) || !Reach(Rules.Gate) || !Reach(Use(Order.Eat,default))
                || !Reach(Rules.Orchard)) return "Перекрыт подход к мебели или выход";
            if(!planned.ConnectedDistrict(path)) return "Исчезнет проход к остановке или мастерской";
            foreach(var person in w.People) if(!Reach(person.Next)) return "Житель останется без прохода";
            return null;
        }
    }
}
