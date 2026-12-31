using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace Socium
{
    public class Request
    {
        public int Protocol, Content;
        public Command Action;
        public bool Sync;
    }

    // Only shared household fields are sent. No command history, RNG or private ledgers.
    public class Frame
    {
        public int Protocol, Content, Player, Speed;
        public long From, Tick;
        public string Error;
        public Result Receipt;
        public List<Person> People;
        public Invitation Roof;
        public List<Edge> Walls, Doors;
        public Workshop Shop;
        public District District;
        public List<Air> Air;
        public int Pies;
        public List<Cell> Cover;
        public long FruitAt;
        public List<Fact> Events;
        public bool DoorBlocked, Training;
        public Cell Bed;
        public List<BedPlace> ExtraBeds;
        public int BedDirection;
        public int MapVersion, Balance, Planks, Stock, AppleVersion, BedVersion;

        public static Frame Capture(WorldState w, int player, int speed, long since, int map)
        {
            var f = new Frame { Protocol = Rules.Protocol, Content = Rules.Content, Player = player, Speed = speed,
                From = since, Tick = w.Tick, MapVersion = w.MapVersion, Balance = w.Balance, Planks = w.Planks,
                Pies=w.Pies, Stock = w.Stock, AppleVersion = w.AppleVersion, BedVersion = w.BedVersion, Roof = w.Roof, Shop=w.Shop, FruitAt=w.FruitAt,
                DoorBlocked = w.DoorBlocked, Training = w.Training, Bed = w.Bed, BedDirection=w.BedDirection, People = new List<Person>() };
            if(w.District!=null)
            {
                if(since<0 || w.District.LastChange>since || w.Tick/30!=since/30) f.District=w.District;
                if(since<0 || w.District.LastHeat>since || map!=w.MapVersion) { f.HasAir=true; f.Air=w.Air; }
            }
            foreach (var p in w.People) if (p.ChangedAt>since) f.People.Add(p);
            if (map != w.MapVersion || since < 0) { f.HasMap=true; f.ExtraBeds=w.ExtraBeds; f.Walls=w.Walls; f.Doors=w.Doors; f.Cover=w.Cover; }
            f.Events = new List<Fact>();
            for (int i = w.Journal.Count - 1; i >= 0 && w.Journal[i].Tick > since; --i) f.Events.Add(w.Journal[i]);
            f.Events.Reverse();
            return f;
        }
        public void Apply(WorldState w)
        {
            if (From < 0) w.Journal.Clear();
            w.Tick = Tick;
            if (From<0) w.People = People;
            else foreach(var person in People)
            {
                int index=w.People.FindIndex(p => p.Id==person.Id);
                if(index<0) w.People.Add(person);
                else w.People[index]=person;
            }
            w.Roof = Roof;
            w.Shop = Shop;
            if(District!=null || From<0) w.District=District;
            if(HasAir || From<0) w.Air=Air??new List<Air>();
            w.Pies=Pies;
            w.FruitAt=FruitAt;
            if(HasMap || From<0) w.Cover=Cover??new List<Cell>();
            if(HasMap || From<0) w.Doors=Doors??new List<Edge>();
            w.MapVersion = MapVersion;
            if (Walls != null && (Walls.Count > 0 || From < 0 || HasMap)) w.Walls = Walls;
            w.DoorBlocked = DoorBlocked;
            w.Training = Training;
            w.Bed = Bed;
            if(HasMap || From<0) w.ExtraBeds=ExtraBeds??new List<BedPlace>();
            w.BedDirection=BedDirection;
            w.Balance = Balance;
            w.Planks = Planks;
            w.Stock = Stock;
            w.AppleVersion = AppleVersion;
            w.BedVersion = BedVersion;
            w.Journal.AddRange(Events);
            w.Journal.RemoveAll(e => e.Tick < Tick - 86400);
        }
        public bool HasMap, HasAir;
    }

    public sealed class Host : IDisposable
    {
        public const int DefaultPort = 27427;
        sealed class Guest
        {
            public int Player, Map = -1, Speed = -1;
            public Link<Request> Socket;
            public bool Ready, Denied;
            public long Last = -1;
        }
        readonly TcpListener listener;
        readonly List<Guest> guests = new List<Guest>();
        readonly World world;
        int nextId = 2;
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
        public int Count
        {
            get { int count=0; foreach(var g in guests) if(g.Ready && !g.Denied) count++; return count; }
        }
        public long Sent
        {
            get { long n = 0; foreach (var g in guests) n += g.Socket.Bytes; return n; }
        }
        public Host(World world, int port = DefaultPort)
        {
            this.world = world;
            listener = new TcpListener(IPAddress.Loopback,port);
            listener.Start(8);
            world.Replied += Reply;
        }
        void Reply(Result result)
        {
            foreach (var g in guests) if (g.Player == result.Player) g.Socket.Send(Wire<Frame>.Encode(new Frame { Receipt = result }));
        }
        public void Pump(int speed)
        {
            if (listener.Pending())
            {
                var socket = listener.AcceptTcpClient();
                if (guests.Count >= 8) socket.Close();
                else guests.Add(new Guest { Player = nextId++, Socket = new Link<Request>(socket) });
            }
            for (int i = guests.Count-1; i >= 0; i--)
            {
                var g = guests[i];
                if (g.Socket.Closed) { guests.RemoveAt(i); continue; }
                if (g.Denied) continue;
                for (int j = 0; j < 16 && g.Socket.Pop(out var request); ++j)
                {
                    if (request.Protocol != Rules.Protocol || request.Content != Rules.Content)
                    {
                        g.Socket.Send(Wire<Frame>.Encode(new Frame { Error = "Версии игры не совпадают" }));
                        g.Denied = true;
                        break;
                    }
                    if (request.Sync) { g.Ready = true; g.Last = -1; }
                    else if (g.Ready && request.Action != null && Guid.TryParseExact(request.Action.Id,"N",out _) && world.Pending < 256)
                        world.Submit(request.Action,g.Player);
                    else { g.Socket.Dispose(); break; }
                }
                var w = world.State;
                if (g.Denied || !g.Ready || (g.Last >= 0 && w.Tick < g.Last + 2 && speed == g.Speed)) continue;
                var frame = Frame.Capture(w,g.Player,speed,g.Last,g.Map);
                frame.HasMap = frame.Walls != null;
                g.Socket.Send(Wire<Frame>.Encode(frame));
                g.Last = w.Tick;
                g.Map = w.MapVersion;
                g.Speed = speed;
            }
        }
        public void Dispose()
        {
            world.Replied -= Reply;
            listener.Stop();
            foreach (var g in guests) g.Socket.Dispose();
        }
    }

    public sealed class Client : IDisposable
    {
        readonly Link<Frame> link;
        public readonly WorldState View = new WorldState();
        public bool Ready { get; private set; }
        public bool Closed => link.Closed;
        public string Error;
        public int Player, Speed;
        public event Action<Result> Replied;
        public Client(int port = Host.DefaultPort, int protocol = Rules.Protocol)
        {
            var tcp = new TcpClient();
            try { tcp.Connect(IPAddress.Loopback,port); }
            catch { tcp.Dispose(); throw; }
            link = new Link<Frame>(tcp);
            link.Send(Wire<Request>.Encode(new Request { Sync = true, Protocol = protocol, Content = Rules.Content }));
        }
        public void Submit(Command c)
        {
            if (Ready) link.Send(Wire<Request>.Encode(new Request { Action = c, Protocol = Rules.Protocol, Content = Rules.Content }));
        }
        public void Pump()
        {
            while (link.Pop(out var f))
            {
                if (f.Error != null) { Error = f.Error; Dispose(); return; }
                if (f.Receipt != null) { Replied?.Invoke(f.Receipt); continue; }
                if (f.Protocol != Rules.Protocol || f.Content != Rules.Content) { Error = "Версия не поддерживается"; Dispose(); return; }
                if (f.From >= 0 && (!Ready || View.Tick != f.From))
                {
                    if (Ready) link.Send(Wire<Request>.Encode(new Request { Sync = true, Protocol = Rules.Protocol, Content = Rules.Content }));
                    Ready = false;
                    continue;
                }
                f.Apply(View);
                Player = f.Player;
                Speed = f.Speed;
                Ready = true;
            }
        }
        public void Dispose() => link.Dispose();
    }
}
