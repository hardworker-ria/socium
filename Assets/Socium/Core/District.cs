using System;
using System.Collections.Generic;

namespace Socium
{
    public enum Repair { None, Salvage, Sign, Light, Glazing, Stove, Fuel, Tea, Posters, Generator, Escort, SplitLogs, Kitchen, GridRepair, Insulate, Radiator, Reclaim }
    public enum Service { Undecided, Running, Bypassed }

    public sealed class Passenger
    {
        public int Id, Support, Warmth=63, Seat;
        public Cell Home;
        public long Leaves;
        public bool Arrived, Served, Boarded, Left;
    }

    public sealed class Air
    {
        public Cell Anchor;
        public int Volume;
        public double Celsius;
    }

    public sealed class District
    {
        public const int Span=128, First=28800, Departure=12600;
        public static readonly Cell Hall=new Cell(22,9), Lamp=new Cell(26,6), Stop=new Cell(22,5), Stove=new Cell(24,11),
            Siding=new Cell(39,16), Forest=new Cell(11,31), Bakery=new Cell(32,9), Substation=new Cell(30,22);
        public static bool InHall(Cell c) => c.X>=20 && c.X<=25 && c.Z>=8 && c.Z<=11;
        public static bool Shared(Cell c) => c.X<=28 && c.Z>=5 && c.Z<=26;
        static readonly Cell[] SeatsInHall={ new Cell(20,10),new Cell(21,11),new Cell(22,11),new Cell(24,8),
            new Cell(25,8),new Cell(21,8),new Cell(20,8) };
        public static Cell Seat(int i) => SeatsInHall[i];
        public static readonly Cell[] Blocks = {
            new Cell(31,11),new Cell(39,18),new Cell(30,24),new Cell(6,23),new Cell(19,23),new Cell(43,9),
            new Cell(47,27),new Cell(35,38),new Cell(18,36),new Cell(58,10),new Cell(62,23),new Cell(73,14),
            new Cell(85,31),new Cell(81,50),new Cell(29,59),new Cell(40,69),new Cell(48,85),new Cell(69,91),
            new Cell(93,92),new Cell(112,82),new Cell(108,20),new Cell(17,89),new Cell(15,107),new Cell(75,117)
        };
        public static readonly Cell[] Trees=Plant();
        static Cell[] Plant()
        {
            var list=new List<Cell>();
            foreach(var c in new[]{new Cell(13,17),new Cell(16,18),new Cell(20,15),new Cell(23,15),new Cell(26,14),
                new Cell(28,16),new Cell(27,11),new Cell(18,13),new Cell(7,10),new Cell(8,6),new Cell(28,7),new Cell(33,6)})
                list.Add(c);
            uint rng=731;
            int Draw(int max) { rng=unchecked(rng*1664525u+1013904223u); return (int)((rng>>8)%(uint)max); }
            for(int z=10;z<126;z+=4) for(int x=2;x<126;x+=4)
            {
                if(x<55 && z<37 || Draw(8)<3) continue;
                Cell at=new Cell(x+Draw(3),z+Draw(3));
                if(!Solid(at)) list.Add(at);
            }
            return list.ToArray();
        }
        public static bool Solid(Cell c)
        {
            if(c==Stove || c==new Cell(26,5) || c==new Cell(20,11)) return true;
            foreach(var b in Blocks) if((uint)(c.X+2-b.X)<5 && (uint)(c.Z-b.Z)<4) return true;
            return false;
        }
        public List<Passenger> Neighbours=new List<Passenger>();
        public bool Ad, Battery, Cab;
        public bool HomeFirst, Insulated, Mounted;
        public Cell HeaterAt=new Cell(8,14);
        public int ElectricalVersion;
        public Pantry Food=new Pantry();
        public Power Circuit => new Power(this);
        public int WoodLoads;
        public long Start=First, FireUntil, Revision, LastChange, LastHeat;
        public int Chapter, Answer=-1, Parts, Lots, Reputation, Tea, Printed, StartSold, Seats, Days, Routes;
        public bool Board, Light, Sealed, Heater, Backup, LineFixed, Outage, Kiosk, Coats, Escorted, Dividend;
        public string News="Вера ждёт у остановки. Сегодня решают судьбу маршрута № 27.", Result="";
        public Service Service;
        public long Elapsed(long tick) => tick-Start;
        public bool Rain(long tick) => tick-Start>=3600 && tick-Start<13500;
        public bool Lit => Circuit.Street;
        public int Outdoor(long tick)
        {
            long t=tick-Start;
            if(t>=18000 && t<50400) return -6;
            if(t>=50400) return 7;
            return Rain(tick)?3:t>=13500?1:10;
        }
        public int Inside
        {
            get { int total=0; foreach(var r in Neighbours) if(r.Arrived && !r.Left) total++; return total; }
        }
        public bool Fire(long tick) => Heater && tick<FireUntil;
        public bool Settled => Service!=Service.Undecided;
        public Passenger Rider(int id) => Neighbours.Find(n=>n.Id==id);
        public int CountReady()
        {
            int n=0;
            foreach(var r in Neighbours) if(Ready(r)) n++;
            return n;
        }
        public bool Ready(Passenger r) => r.Arrived && !r.Left && r.Warmth>=30 && r.Support+Reputation>=1;
    }

    public readonly struct TaskSpec
    {
        public readonly Repair Job;
        public readonly string Name;
        public readonly Cell Site;
        public readonly int Work, Boards, Fee, Parts, Skill;
        public TaskSpec(Repair job,string name,Cell site,int work,int boards=0,int rubles=0,int parts=0,int skill=-1)
        { Job=job; Name=name; Site=site; Work=work; Boards=boards; Fee=rubles*100; Parts=parts; Skill=skill; }
    }

    public static class Tasks
    {
        public static readonly TaskSpec[] All={
            new TaskSpec(Repair.Salvage,"Разобрать ящики",District.Siding,670,skill:0),
            new TaskSpec(Repair.Sign,"Вернуть табличку",District.Stop,480,2,skill:0),
            new TaskSpec(Repair.Light,"Починить фонарь",District.Lamp,630,parts:1,skill:4),
            new TaskSpec(Repair.Glazing,"Заделать щели",new Cell(25,10),610,2,skill:2),
            new TaskSpec(Repair.Stove,"Сложить печь",new Cell(24,10),840,2,45,skill:2),
            new TaskSpec(Repair.Fuel,"Подбросить дров",new Cell(23,11),230,2),
            new TaskSpec(Repair.Tea,"Напоить людей",new Cell(21,9),370,rubles:22,skill:1),
            new TaskSpec(Repair.Posters,"Расклеить афиши",new Cell(33,8),450,rubles:17,skill:3),
            new TaskSpec(Repair.Generator,"Подключить резерв",District.Substation,740,parts:1,skill:4),
            new TaskSpec(Repair.Escort,"Встретить Галину",new Cell(47,24),340,skill:3),
            new TaskSpec(Repair.SplitLogs,"Наколоть дров",District.Forest,600,skill:0),
            new TaskSpec(Repair.Kitchen,"Испечь пироги",District.Bakery,510,rubles:20,skill:1),
            new TaskSpec(Repair.GridRepair,"Чинить линию",new Cell(31,22),810,parts:1,skill:4),
            new TaskSpec(Repair.Insulate,"Утеплить дом",new Cell(13,11),620,3,skill:2),
            new TaskSpec(Repair.Radiator,"Перенести радиатор",new Cell(10,12),310,skill:4),
            new TaskSpec(Repair.Reclaim,"Разобрать стол",Workshop.Serving,Workshop.DismantleWork,skill:0)
        };
        public static TaskSpec Get(Repair job) => All[(int)job-1];
    }
}
