using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class Map
    {
        internal void Zones(int[] buffer)
        {
            if(rooms==null) Flood();
            for(int i=0;i<rooms.Length;i++) buffer[i]=covered[rooms[i]]?rooms[i]:0;
        }
    }

    // Temperatures are in degrees Celsius. Every link transfers the same number of
    // joules out of one zone and into the other, using the start-of-step temperatures.
    public sealed class Climate
    {
        const double Capacity=13000; // effective heat capacity, J/(m² K)
        const double Surface=.17;
        readonly WorldState w;
        readonly int[] zone;
        readonly List<(int a,int b,double conductance)> links=new List<(int,int,double)>();
        double[] watts;
        int Index(Cell c) => c.X+c.Z*w.Span;
        Cell Point(int i) => new Cell(i%w.Span,i/w.Span);
        public Climate(WorldState world,Map map)
        {
            w=world;
            zone=new int[w.Span*w.Span];
            Rebuild(map,true);
        }
        public void Rebuild(Map map,bool loading=false)
        {
            int[] next=new int[zone.Length];
            map.Zones(next);
            var ids=new Dictionary<int,int>();
            var air=new List<Air>();
            double outside=w.District.Outdoor(w.Tick);
            for(int k=0;k<zone.Length;k++)
            {
                if(next[k]==0) continue;
                if(!ids.TryGetValue(next[k],out int id))
                {
                    ids[next[k]]=id=air.Count+1;
                    air.Add(new Air { Anchor=Point(k) });
                }
                next[k]=id;
                var a=air[id-1];
                a.Volume++;
                if(!loading) a.Celsius+=zone[k]>0?w.Air[zone[k]-1].Celsius:outside;
            }
            for(int i=0;i<air.Count;i++)
            {
                var a=air[i];
                if(loading)
                {
                    var existing=w.Air.Find(old=>old.Anchor==a.Anchor);
                    a.Celsius=existing?.Celsius??(Map.MainHouse(a.Anchor)?19:outside);
                }
                else a.Celsius/=a.Volume;
            }
            Array.Copy(next,zone,next.Length);
            w.Air=air;
            watts=new double[air.Count];
            links.Clear();
            for(int k=0;k<zone.Length;k++)
            {
                int a=zone[k];
                if(a==0) continue;
                var c=Point(k);
                foreach(var dir in Rules.Directions)
                {
                    var adjacent=c.Offset(dir.X,dir.Z);
                    int b=zone[Index(adjacent)];
                    if(b==a || b>a) continue;
                    var e=Edge.Between(c,adjacent);
                    bool portal=w.Doors.Contains(e) || e.Equals(Rules.Door) && !w.DoorBlocked;
                    bool glass=District.InHall(c) && (e.Vertical?e.At.Z==9:e.At.X==21 || e.At.X==25);
                    double r=Surface+(portal?Layer.Door.Resistance:Layer.Boards.Resistance);
                    if(w.District.Insulated && b==0 && !portal && Map.MainHouse(c)) r+=Layer.Wool.Resistance;
                    double g=glass?1.4/r+1.1/(Surface+Layer.Glass.Resistance):2.5/r;
                    links.Add((a-1,b-1,g));
                }
            }
        }
        public double At(Cell c)
        {
            int z=w.Inside(c)?zone[Index(c)]:0;
            return z==0?w.District.Outdoor(w.Tick):w.Air[z-1].Celsius;
        }
        public static double Flow(double a,double b,double conductance) => (a-b)*conductance;

        public void Step(int seconds)
        {
            while(seconds>0)
            {
                Integrate(Math.Min(seconds,10));
                seconds-=10;
            }
        }
        void Integrate(int seconds)
        {
            var d=w.District;
            double outside=d.Outdoor(w.Tick);
            var rooms=w.Air;
            for(int i=0;i<rooms.Count;i++) watts[i]=Flow(outside,rooms[i].Celsius,rooms[i].Volume*1.35);
            foreach(var e in links)
            {
                double heat=Flow(rooms[e.a].Celsius,e.b<0?outside:rooms[e.b].Celsius,e.conductance);
                watts[e.a]-=heat;
                if(e.b>=0) watts[e.b]+=heat;
            }
            void Source(Cell cell,double power,double thermostat)
            {
                int k=zone[Index(cell)]-1;
                if(k>=0) watts[k]+=Math.Min(power,Math.Max(0,(thermostat-rooms[k].Celsius)*3500));
            }
            if(d.Circuit.Radiator) Source(d.HeaterAt,Power.HeatWatts,19);
            if(d.Fire(w.Tick)) Source(District.Stove,5400,23);
            int hall=zone[Index(District.Hall)]-1;
            if(hall>=0 && !d.Sealed) watts[hall]+=Flow(outside,rooms[hall].Celsius,285);
            foreach(var p in w.People)
            {
                if(p.Away) continue;
                int k=zone[Index(p.At)]-1;
                if(k>=0) watts[k]+=75;
                if(p.Stride==0) continue;
                var e=Edge.Between(p.At,p.Next);
                if(!e.Equals(Rules.Door) && !w.Doors.Contains(e)) continue;
                int j=zone[Index(p.Next)]-1;
                if(j==k) continue;
                double leak=Flow(k<0?outside:rooms[k].Celsius,j<0?outside:rooms[j].Celsius,115);
                if(k>=0) watts[k]-=leak;
                if(j>=0) watts[j]+=leak;
            }
            for(int i=0;i<rooms.Count;i++) rooms[i].Celsius+=watts[i]*seconds/(rooms[i].Volume*Capacity);
            d.LastHeat=w.Tick;
        }
    }
}
