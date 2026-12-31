using System.Collections.Generic;

namespace Socium
{
    // One scratch buffer per simulation, deterministic tie break by insertion order.
    public sealed partial class Map
    {
        readonly WorldState w;
        readonly HashSet<Edge> walls = new HashSet<Edge>();
        readonly HashSet<Cell> furniture = new HashSet<Cell>();
        readonly HashSet<Cell> busy = new HashSet<Cell>();
        // Indexed min-heap. A shorter route updates the same entry, keeping its
        // original sequence number for deterministic equal-score searches.
        struct Visit
        {
            public Cell At;
            public int Score, Sequence;
            public bool Before(Visit other) => Score<other.Score || Score==other.Score && Sequence<other.Sequence;
        }
        readonly List<Visit> frontier=new List<Visit>(128);
        readonly int[] location;
        int insertion;
        void Set(int i,Visit item)
        {
            frontier[i]=item;
            location[Index(item.At)]=i;
        }
        void Offer(Cell at,int score,bool fresh)
        {
            int i=fresh?frontier.Count:location[Index(at)];
            var item=new Visit { At=at, Score=score, Sequence=fresh?insertion++:frontier[i].Sequence };
            if(fresh) frontier.Add(default);
            while(i>0)
            {
                int above=(i-1)/2;
                if(!item.Before(frontier[above])) break;
                Set(i,frontier[above]);
                i=above;
            }
            Set(i,item);
        }
        Cell Pop()
        {
            Cell first=frontier[0].At;
            int n=frontier.Count-1;
            var last=frontier[n];
            frontier.RemoveAt(n);
            if(n!=0)
            {
                int i=0;
                while(i*2+1<n)
                {
                    int child=i*2+1;
                    if(child+1<n && frontier[child+1].Before(frontier[child])) child++;
                    if(!frontier[child].Before(last)) break;
                    Set(i,frontier[child]);
                    i=child;
                }
                Set(i,last);
            }
            return first;
        }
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
            location=new int[cells];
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
            furniture.Clear();
            foreach(var bed in w.ExtraBeds) { furniture.Add(bed.Foot); furniture.Add(bed.Head); }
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
            foreach(var bed in w.ExtraBeds)
                if(!Path(Rules.Depot,bed.Side,path)) return false;
            if(w.District==null) return true;
            foreach(var task in Tasks.All) if(!Path(Rules.Depot,task.Site,path)) return false;
            foreach(var r in w.District.Neighbours) if(!Path(Rules.Depot,r.Home,path)) return false;
            return true;
        }
        public bool Free(Cell c) => w.Inside(c) && !fixedCells[Index(c)] && (furniture.Count==0 || !furniture.Contains(c)) && c != (previewBed??w.Bed) && c != (previewHead??w.Head) && !Fixed(c) && (w.Shop==null || c!=Workshop.Bench);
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
            // Under this policy an occupied destination cannot be entered. In a
            // queue, avoid exhausting the whole map just to ask someone to step aside.
            if (avoidPeople && Busy(goal)) return false;
            generation++;
            frontier.Clear();
            insertion=0;
            Offer(start,start.Distance(goal),true);
            seen[Index(start)] = generation;
            cost[Index(start)] = 0;
            while(frontier.Count!=0)
            {
                Cell c=Pop();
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
                    bool fresh=seen[j]!=generation;
                    if(!fresh && g>=cost[j]) continue;
                    // Consistent Manhattan estimate and unit edges mean a popped
                    // node never receives a better cost.
                    Offer(n,g+n.Distance(goal),fresh);
                    seen[j]=generation;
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
            foreach(var bed in w.ExtraBeds)
                if(bed.Crosses(e)) return "Мешает кровать или подход к ней";
            if (e.Equals(Edge.Between(w.Bed, w.Head))) return "Мешает кровать";
            foreach (var p in w.People)
                if (p.Stride > 0 && Edge.Between(p.At,p.Next).Equals(e)) return "Здесь проходит человек";
            return null;
        }
        public bool FurnitureSite(Cell c) => w.Inside(c) && !Fixed(c) && !fixedCells[Index(c)] &&
            (w.District==null || District.Shared(c) && !District.InHall(c)) && c!=Rules.Door.At && c!=Rules.Door.Other &&
            c!=Workshop.Bench && c!=Workshop.Station && c!=Rules.Depot && c!=Rules.Gate &&
            c!=Use(Order.Eat,default) && c!=Rules.Orchard;
        public string BedError(Cell c,int facing=0,bool add=false)
        {
            if(add)
            {
                if(w.Shop==null) return "В учебном дворе одна кровать";
                if(w.AvailableWood<BedPlace.Wood || w.Funds<BedPlace.Cost) return "Нужно 3 доски и 45 руб.";
            }
            if(w.District!=null && (!District.Shared(c) || !District.Shared(Rules.Step(c,facing)))) return "Это земля соседей";
            if(!add && w.Assigned(Repair.Radiator)!=null) return "Дождитесь переноса батареи";
            if((uint)facing>3) return "Неверный поворот";
            var head=Rules.Step(c,facing);
            var side=Rules.Step(c,facing+3);
            if(w.District!=null && (District.InHall(c)||District.InHall(head))) return "Это зал ожидания";
            if(!add && w.AtBed(0)!=null) return "Кровать занята";
            if(add && (!FurnitureSite(c) || !FurnitureSite(head))) return "Для кровати нужно свободное место";
            if(add && Overlaps(w.MainBed)) return "Мешает основная кровать";
            foreach(var bed in w.ExtraBeds) if(Overlaps(bed)) return "Мешает другая кровать или её подход";
            bool Overlaps(BedPlace bed) => bed.Contains(c) || bed.Contains(head) || bed.Contains(side) ||
                bed.Side==c || bed.Side==head || bed.Side==side;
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
            if(add)
            {
                planned.furniture.Add(w.Bed);
                planned.furniture.Add(w.Head);
            }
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
            if(!Reach(side) || add && !Reach(w.BedSide) || !Reach(Workshop.Station) || !Reach(Rules.Gate) || !Reach(Use(Order.Eat,default))
                || !Reach(Rules.Orchard)) return "Перекрыт подход к мебели или выход";
            if(!planned.ConnectedDistrict(path)) return "Исчезнет проход к остановке или мастерской";
            foreach(var person in w.People) if(!Reach(person.Next)) return "Житель останется без прохода";
            return null;
        }
    }
}
