using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class World
    {
        string Plan(Person p,Command cmd)
        {
            var error=Grid.BuildError(cmd.Edge,false);
            if(error!=null) return error;
            if(p.Doing!=null || p.Queue.Count>0) return "Сначала освободите строителя";
            if(!Grid.Path(p.Next,Rules.Depot,scratch)) return "Нет пути к складу досок";
            if(!Grid.Path(Rules.Depot,cmd.Edge.At,scratch) && !Grid.Path(Rules.Depot,cmd.Edge.Other,scratch))
                return "Строитель не может подойти к стене";
            routes[p.Id].Clear();
            p.Doing = new Activity { Kind=Order.Haul, Operation=cmd.Id, Site=cmd.Edge, Target=Rules.Depot,
                Phase=Phase.Walking, Lease=State.Tick+1200, Duration=24, Why="Строительство по вашему чертежу",
                Cause=Record(p,"Иду за доской. Для стены отложено 15 руб.") };
            return null;
        }
        void AdvanceProject(Person p)
        {
            var a=p.Doing;
            if(a.Kind==Order.Haul)
            {
                a.Kind=Order.Work;
                a.Elapsed=0;
                a.Duration=p.Skill==0 ? 55:105;
                a.Phase=Phase.Walking;
                a.Lease=State.Tick+1200;
                var e=a.Site;
                var target=p.At.Distance(e.At)<p.At.Distance(e.Other)?e.At:e.Other;
                var alternative=target==e.At?e.Other:e.At;
                if(!Grid.Path(p.At,target,scratch)) target=alternative;
                a.Target=target;
                Record(p,"Несу доску к месту работы.",a.Cause);
                return;
            }
            string error=Grid.BuildError(a.Site,false,p);
            if(error!=null)
            {
                a.Elapsed=a.Duration-1;
                Wait(p,error);
                return;
            }
            if(a.Site.Equals(Rules.Door)) State.DoorBlocked=true;
            else State.Walls.Add(a.Site);
            State.Planks--;
            Pay(new Command { Id=a.Operation },Rules.WallPrice,"Строительство стены");
            p.Doing=null;
            p.DecideAt=State.Tick+60;
            ChangedMap();
            Record(p,"Стена готова. Ушла 1 доска и 15 руб.",a.Cause);
        }
    }

    public sealed partial class Map
    {
        int[] rooms;
        readonly List<int> areas = new List<int>();
        public int RoomArea(Cell at)
        {
            if(!Rules.Inside(at)) return 0;
            if(rooms==null) Flood();
            return areas[rooms[Index(at)]];
        }
        public bool Sheltered(Cell at) => RoomArea(at)>0 && at.X>=8 && at.X<15 && at.Z>=11 && at.Z<16;

        // Treat doors as portals. Furniture doesn't change the envelope of a room.
        void Flood()
        {
            int n=Rules.Size;
            rooms=new int[n*n];
            Array.Fill(rooms,-1);
            areas.Clear();
            var frontier=new Queue<Cell>();
            void Visit(Cell c,int id)
            {
                if(!Rules.Inside(c) || rooms[Index(c)]>=0) return;
                rooms[Index(c)]=id;
                frontier.Enqueue(c);
            }
            void Fill(int id)
            {
                int area=0;
                while(frontier.Count>0)
                {
                    var c=frontier.Dequeue();
                    area++;
                    foreach(var dir in Rules.Directions)
                    {
                        Cell b=c.Offset(dir.X,dir.Z);
                        var edge=Edge.Between(c,b);
                        if(!Closed(edge) && !edge.Equals(Rules.Door)) Visit(b,id);
                    }
                }
                areas.Add(id==0?0:area);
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
