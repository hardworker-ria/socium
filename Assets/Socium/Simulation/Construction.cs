using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class World
    {
        string Plan(Person p,Command cmd)
        {
            var sites=new List<Edge>();
            string error=Grid.Blueprint(cmd,sites,out var portal);
            if(error!=null) return error;
            if((p.Doing!=null && p.Doing.Kind!=Order.Break) || p.Queue.Count>0) return "Сначала освободите строителя";
            if(!Grid.Path(p.Next,Rules.Depot,scratch)) return "Нет пути к складу досок";
            if(!Grid.Path(Rules.Depot,sites[0].At,scratch) && !Grid.Path(Rules.Depot,sites[0].Other,scratch))
                return "Строитель не может подойти к стене";
            EndBreak(p);
            routes[p.Id].Clear();
            p.Doing = new Activity { Kind=Order.Haul, Operation=cmd.Id, Site=sites[0], Target=Rules.Depot,
                Phase=Phase.Walking, Lease=State.Tick+1200, Duration=24, Why="Строительство по вашему чертежу",
                Portal=portal, Remaining=sites, Cause=Record(p,$"За досками. Стройка, {sites.Count} м. Резерв {sites.Count*15} руб.") };
            sites.RemoveAt(0);
            return null;
        }
        void Approach(Person p)
        {
            var a=p.Doing;
            a.Kind=Order.Work;
            a.Elapsed=0;
            a.Duration=(p.Skill==0 ? 55:105)*100/p.WorkRate(State.Tick);
            a.Phase=Phase.Walking;
            a.Lease=State.Tick+1200;
            var e=a.Site;
            var target=p.At.Distance(e.At)<p.At.Distance(e.Other)?e.At:e.Other;
            var alternative=target==e.At?e.Other:e.At;
            if(!Grid.Path(p.At,target,scratch) || (Grid.Busy(target) && target!=p.At && Grid.Path(p.At,alternative,scratch))) target=alternative;
            a.Target=target;
            Record(p,a.Portal.Equals(e)?"Ставлю дверь.":$"Ставлю стену. Осталось {a.Units} м.",a.Cause);
        }
        void AdvanceProject(Person p)
        {
            var a=p.Doing;
            if(a.Covering) { CoverRoom(p); return; }
            if(a.Kind==Order.Haul) { Approach(p); return; }
            string error=Grid.BuildError(a.Site,false,p);
            if(error!=null)
            {
                a.Elapsed=a.Duration-1;
                Wait(p,error);
                return;
            }
            bool door=a.Site.Equals(a.Portal);
            if(door) State.Doors.Add(a.Site);
            else if(a.Site.Equals(Rules.Door)) State.DoorBlocked=true;
            else State.Walls.Add(a.Site);
            State.Planks--;
            Pay(new Command { Id=a.Units==1?a.Operation:a.Operation+"/"+a.Units },Rules.WallPrice,door?"Дверь":"Стена");
            ChangedMap();
            if(a.Units>1)
            {
                a.Site=a.Remaining[0];
                a.Remaining.RemoveAt(0);
                Approach(p);
                return;
            }
            p.Doing=null;
            p.DecideAt=State.Tick+60;
            Record(p,door?"Дверь готова. Теперь можно проходить.":"Стройка закончена.",a.Cause);
        }
    }

    public sealed partial class Map
    {
        public string Blueprint(Command c,List<Edge> sites,out Edge portal)
        {
            sites.Clear();
            portal=default;
            Cell start=c.At,end=c.End;
            int x0=Math.Min(start.X,end.X),x1=Math.Max(start.X,end.X);
            int z0=Math.Min(start.Z,end.Z),z1=Math.Max(start.Z,end.Z);
            if(!w.Inside(start) || !w.Inside(end)) return "За границей двора";
            if(c.Kind==Order.Room)
            {
                if(x0==x1 || z0==z1) return "Комната от 2 × 2 м";
                portal=new Edge(new Cell((x0+x1)/2,z0));
                for(int x=x0;x<=x1;x++) sites.Add(new Edge(new Cell(x,z0)));
                for(int z=z0;z<=z1;z++) sites.Add(new Edge(new Cell(x1+1,z),true));
                for(int x=x1;x>=x0;x--) sites.Add(new Edge(new Cell(x,z1+1)));
                for(int z=z1;z>=z0;z--) sites.Add(new Edge(new Cell(x0,z),true));
            }
            else if(c.Kind==Order.Partition)
            {
                portal=new Edge(new Cell(12,12),true);
                for(int z=11;z<=15;z++) sites.Add(new Edge(new Cell(12,z),true));
            }
            else if(c.Kind==Order.Line)
            {
                if(c.Vertical) for(int z=z0;z<=z1;z++) sites.Add(new Edge(new Cell(start.X,z),true));
                else for(int x=x0;x<=x1;x++) sites.Add(new Edge(new Cell(x,start.Z)));
            }
            else
            {
                if(c.Kind==Order.Portal) portal=c.Edge;
                sites.Add(c.Edge);
            }
            if(w.AvailableWood<sites.Count || w.Funds<sites.Count*Rules.WallPrice) return "Не хватает досок или денег";
            foreach(var edge in sites)
            {
                string error=BuildError(edge,false);
                if(error!=null) return error;
                if(edge.Equals(portal) && (!Free(edge.At) || !Free(edge.Other) || edge.Equals(Rules.Door))) return "Нужно место по обе стороны двери";
            }
            if(w.Shop==null) return null;
            // Evaluate the final layout, including other accepted blueprints, without mutating the live map.
            var test=Preview();
            foreach(var person in w.People)
            {
                var a=person.Doing;
                if(a?.Project!=true || a.Covering) continue;
                if(!a.Site.Equals(a.Portal)) test.walls.Add(a.Site);
                if(a.Remaining!=null) foreach(var e in a.Remaining) if(!e.Equals(a.Portal)) test.walls.Add(e);
            }
            foreach(var e in sites) if(!e.Equals(portal)) test.walls.Add(e);
            var path=new List<Cell>();
            bool Reach(Cell to) => test.Path(Rules.Depot,to,path);
            if(!Reach(Rules.Gate) || !Reach(Workshop.Station) || !Reach(Use(Order.Sleep,default)) || !Reach(Use(Order.Eat,default))
                || (w.Shop.Dropped && !Reach(w.Shop.Cargo))) return "Закроется выход или доступ к предмету";
            if(!test.ConnectedDistrict(path)) return "Исчезнет проход к остановке или мастерской";
            foreach(var person in w.People) if(!Reach(person.Next)) return "Житель останется без выхода";
            foreach(var e in sites) if(!Reach(e.At) && !Reach(e.Other)) return "Не подойти к месту работы";
            return null;
        }

        int[] rooms;
        readonly List<int> areas = new List<int>();
        public int RoomArea(Cell at)
        {
            if(!w.Inside(at)) return 0;
            if(rooms==null) Flood();
            return areas[rooms[Index(at)]];
        }
        public bool SameRoom(Cell a,Cell b)
        {
            if(rooms==null) Flood();
            return rooms[Index(a)]==rooms[Index(b)];
        }
        public bool OpenPortal(Cell a,Cell b)
        {
            foreach(var p in w.People)
            {
                if(p.Stride==0 || !w.Doors.Contains(Edge.Between(p.At,p.Next))) continue;
                if(SameRoom(a,p.At) && SameRoom(b,p.Next) || SameRoom(a,p.Next) && SameRoom(b,p.At)) return true;
            }
            return false;
        }


        // Treat doors as portals. Furniture doesn't change the envelope of a room.
        void Flood()
        {
            int n=w.Span;
            rooms=new int[n*n];
            Array.Fill(rooms,-1);
            areas.Clear();
            covered.Clear();
            var frontier=new Queue<Cell>();
            void Visit(Cell c,int id)
            {
                if(!w.Inside(c) || rooms[Index(c)]>=0) return;
                rooms[Index(c)]=id;
                frontier.Enqueue(c);
            }
            void Fill(int id)
            {
                int area=0;
                bool dry=id!=0;
                while(frontier.Count>0)
                {
                    var c=frontier.Dequeue();
                    area++;
                    if(dry && !MainHouse(c) && !w.Cover.Contains(c)) dry=false;
                    foreach(var dir in Rules.Directions)
                    {
                        Cell b=c.Offset(dir.X,dir.Z);
                        var edge=Edge.Between(c,b);
                        if(!Closed(edge) && !edge.Equals(Rules.Door) && !w.Doors.Contains(edge)) Visit(b,id);
                    }
                }
                areas.Add(id==0?0:area);
                covered.Add(dry);
            }
            for(int i=0;i<n;i++)
            {
                Visit(new Cell(i,0),0);
                Visit(new Cell(i,n-1),0);
                Visit(new Cell(0,i),0);
                Visit(new Cell(n-1,i),0);
            }
            Fill(0);
            for(int j=0;j<n*n;j++)
            {
                if(rooms[j]!=-1) continue;
                int id=areas.Count;
                Visit(new Cell(j%n,j/n),id);
                Fill(id);
            }
        }
    }
}
