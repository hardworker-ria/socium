using System;
using System.Collections.Generic;

namespace Socium
{
    public struct Cell : IEquatable<Cell>
    {
        public int X, Z, Floor;
        public Cell(int x, int z, int floor = 0) { X = x; Z = z; Floor = floor; }
        public bool Equals(Cell b) => X == b.X && Z == b.Z && Floor == b.Floor;
        public override bool Equals(object b) => b is Cell c && Equals(c);
        public override int GetHashCode() => (Floor * 397 ^ X) * 397 ^ Z;
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public int Distance(Cell b) => Math.Abs(X - b.X) + Math.Abs(Z - b.Z);
        public Cell Offset(int dx, int dz) => new Cell(X + dx, Z + dz, Floor);
        public override string ToString() => $"{X}, {Z}";
    }

    // West edge when vertical, south otherwise. Both directions share a key.
    public struct Edge : IEquatable<Edge>
    {
        public Cell At;
        public bool Vertical;
        public Edge(Cell at, bool vertical = false) { At = at; Vertical = vertical; }
        public Cell Other => Vertical ? At.Offset(-1, 0) : At.Offset(0, -1);
        public static Edge Between(Cell a, Cell b) =>
            new Edge(new Cell(Math.Max(a.X, b.X), Math.Max(a.Z, b.Z), a.Floor), a.X != b.X);
        public bool Equals(Edge e) => At == e.At && Vertical == e.Vertical;
        public override bool Equals(object b) => b is Edge e && Equals(e);
        public override int GetHashCode() => At.GetHashCode() * 2 + (Vertical ? 1 : 0);
    }

    public enum Order { None, Walk, Eat, Sleep, Stop, Resume, Drop, Promote, Build, Remove, MoveBed, Accept, Decline, Outfit, Buy, Help, Plan, Haul, Work,
        Contract, Assign, Priority, Quiet, Timber, Talk, Production, Line, Room, Portal, Partition, Cover, PickFruit, Break, Contribute, Apologize, PaidHelp, Postpone, TownWork, Answer, Commute, Restock, PowerPriority, Furnish, Resell, Pack, ServePie, ScrapTable, BuildBed, ClaimBed, DismantleBed }
    public enum Phase { Waiting, Walking, Using }
    public enum Reply { Upcoming, Open, Promised, Refused, Kept, Broken }

    public class Command
    {
        public string Id = Guid.NewGuid().ToString("N");
        public Order Kind;
        public int Actor, Version, Index;
        public Cell At, End;
        public bool Vertical, Append;
        public Edge Edge => new Edge(At, Vertical);
    }

    public readonly struct CommandContext
    {
        public readonly int Player;
        public readonly long Sequence, Tick;
        public readonly bool CanManage;
        public CommandContext(int player, long sequence, long tick, bool canManage)
        { Player = player; Sequence = sequence; Tick = tick; CanManage = canManage; }
    }

    public class Result
    {
        public string Id, Reason;
        public bool Accepted, Duplicate;
        public long Tick, Sequence;
        public int Player, Actor;
    }

    public class Fact
    {
        public long Id, Tick, Cause;
        public int Actor, Change;
        public Cell At;
        public string Text;
    }

    public class Activity
    {
        public Order Kind;
        public Cell Target;
        public Phase Phase;
        public int Elapsed, Duration;
        public long Cause, Lease;
        public string Why;
        public bool Automatic;
        public Edge Site, Portal;
        public List<Edge> Remaining = new List<Edge>();
        public List<Cell> Tiles = new List<Cell>();
        public bool Covering => Tiles.Count>0;
        public int Units => Covering ? Rules.RoofCost(Tiles.Count) : Project ? 1 + (Remaining?.Count ?? 0) : 0;
        public int Partner, Noise, Draft, Source, Chill, BedKey;
        public bool BedWork => Kind==Order.BuildBed || Kind==Order.DismantleBed;
        public Repair Repair;
        public int Stage;
        public bool Apology;
        public long FirstNoise, NoiseCause;
        public string Operation;
        public bool Contains(Edge e) => !Covering && (Site.Equals(e) || Remaining?.Contains(e)==true);
        public bool Project => Kind==Order.Haul || Kind==Order.Work;
    }

    public class Person
    {
        public int Id, Owner = 1, Style, Outfit, Satiety, Energy, Comfort = 76, Social = 66;
        public int Hair, Skill, Age, Empathy = 65;
        public int Priority = 1, LastLoss, LastGain, LastCold;
        public long Wallet, InspiredUntil, LastNoise, RestUntil, NextBreak;
        public int WorkRate(long tick) => (Energy < 60 ? 65 : 100) + (InspiredUntil > tick ? 25 : 0);
        public List<Bond> Bonds = new List<Bond>();
        public bool Upset(int person,long now) => Bonds.Exists(b=>b.Id==person && b.GrudgeUntil>now);
        public int Trust(int person) => Bonds.Find(b=>b.Id==person)?.Value ?? 40;
        public string FirstName => Name.Split(' ')[0];
        public int FoodPrice => Skill==3 ? Rules.FoodPrice-500 : Rules.FoodPrice;
        public string Name, Job, Thought;
        public Cell At, Next;
        public int Stride, Facing = 2;
        public bool Autonomous = true, Blocked, Away;
        public long DecideAt, ChangedAt;
        public Activity Doing;
        public List<Command> Queue = new List<Command>();
        public float X => At.X + .5f + (Next.X - At.X) * Stride / (float)Rules.Steps;
        public float Z => At.Z + .5f + (Next.Z - At.Z) * Stride / (float)Rules.Steps;
    }

    public class Bond
    {
        public int Id, Value = 40;
        public long GrudgeUntil, Cause;
    }

    public class Invitation
    {
        public int Id = 81, Version = 1, From = 3, To = 1, Trust = 45;
        public long Opens = 180, Last = 900, Due = 1200, Until = 1800, Cause;
        public Reply State;
        public bool Scheduled, Automatic;
        public int Fee;
        public string Operation;
        public string Outcome = "";
    }

    public class Transfer
    {
        public string Operation, Description;
        public int From, To, Cents;
        public long Tick;
    }

    public partial class WorldState
    {
        public bool Training = true;
        public District District;
        public int Span => District==null?Rules.Size:Socium.District.Span;
        public bool Inside(Cell c) => c.Floor==0 && (uint)c.X<Span && (uint)c.Z<Span;
        public List<Air> Air=new List<Air>();
        public int Pies;
        public Person Assigned(Repair job)
        {
            foreach(var p in People) if(p.Doing?.Kind==Order.TownWork && p.Doing.Repair==job) return p;
            return null;
        }
        int Held(int type)
        {
            if(District==null) return 0;
            int total=0;
            foreach(var p in People) if(p.Doing?.Kind==Order.TownWork)
            {
                if((uint)((int)p.Doing.Repair-1)>=Tasks.All.Length) continue;
                var task=Tasks.Get(p.Doing.Repair);
                total+=type==0?task.Boards:type==1?task.Fee:task.Parts;
            }
            return total;
        }
        public int Spares => (District?.Parts??0)-Held(2);
        public int Projects
        {
            get
            {
                int count=0;
                foreach(var p in People)
                    if(p.Doing?.Project==true) count+=p.Doing.Units;
                    else if(p.Doing?.Kind==Order.BuildBed) count+=BedPlace.Wood;
                return count;
            }
        }
        public int Funds => Balance - Rules.WallPrice*Projects - Held(1) - (Shop?.WagesHeld??0);
        public int AvailableWood => Planks - Projects - Held(0) - (Shop?.Reserved == true ? Workshop.Wood : 0);
        public Workshop Shop;
        public List<Cell> Cover = new List<Cell>();
        public long FruitAt;
        public List<Edge> Doors = new List<Edge>();
        public int Format = Rules.Format, Content = Rules.Content, Seed, MapVersion;
        public uint MapRandom, PeopleRandom, DecisionRandom, ArtRandom;
        public long Tick, Sequence, LastEvent;
        public int Stock = 1, Planks = 12, Balance = 32000, Seller, AppleVersion, BedVersion;
        public Cell Bed = new Cell(13, 13);
        public int BedDirection;
        public Cell Head => Rules.Step(Bed,BedDirection);
        public Cell BedSide => Rules.Step(Bed,BedDirection+3);
        public bool DoorBlocked;
        public Invitation Roof = new Invitation();
        public List<Edge> Walls = new List<Edge>();
        public List<Person> People = new List<Person>();
        public List<Fact> Journal = new List<Fact>();
        public List<Result> Processed = new List<Result>();
        public List<Transfer> Ledger = new List<Transfer>();
        public Person Find(int id)
        {
            foreach (var p in People) if (p.Id == id) return p;
            return null;
        }
    }

    public static class Rules
    {
        public const int Format = 2, Content = 1, Protocol = 10, Size = 24, Steps = 13;
        public static int RoofCost(int tiles) => (tiles+3)/4;
        public const int WallPrice = 1500, FoodPrice = 2300;
        public static readonly Cell Seat=new Cell(16,7), Orchard=new Cell(6,7);
        public static readonly Cell Depot = new Cell(12,8);
        public static readonly Cell Table = new Cell(10, 13), Gate = new Cell(15, 5);
        public static readonly Edge Door = new Edge(new Cell(11, 11));
        public static readonly Cell[] Directions = { new Cell(0,1), new Cell(1,0), new Cell(0,-1), new Cell(-1,0) };
        public static Cell Step(Cell origin,int direction)
        {
            var d=Directions[direction&3];
            return origin.Offset(d.X,d.Z);
        }
        public static bool Inside(Cell c) => c.Floor == 0 && (uint)c.X < Size && (uint)c.Z < Size;
        public static float Daylight(long tick)
        {
            float h=(tick+28800)%86400/3600f;
            return Math.Clamp(Math.Min((h-5)/3,(21-h)/3),0f,1f);
        }
        public static string Time(long tick)
        {
            long seconds = tick + 8 * 3600;
            return $"{seconds / 3600 % 24:00}:{seconds / 60 % 60:00}";
        }
        public static string Label(Order o) => o switch
        {
            Order.TownWork => "Работа", Order.Commute => "В пути", Order.Apologize => "Извиниться за шум", Order.PickFruit => "Сорвать и съесть", Order.Talk => "Поддержать", Order.Walk => "Идти", Order.Eat => "Съесть яблоко", Order.Sleep => "Поспать",
            Order.BuildBed => "Собрать кровать", Order.DismantleBed => "Разобрать кровать",
            Order.Help => "Помочь с крышей", Order.Haul => "Взять доску", Order.Work => "Поставить стену", _ => "Отдых"
        };
    }
}
