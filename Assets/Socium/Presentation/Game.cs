using System;
using System.IO;
using System.Numerics;
using System.Net.Sockets;

namespace Socium
{
    public sealed class InputFrame
    {
        public Vector2 Size, Mouse, Pan, Move;
        public float Wheel, Turn;
        public bool Left, Right, Shift, Escape, Pause, Follow, Save, Load, Build, ToggleRoof, Journal;
        public int Speed = -1, Digit = -1;
        public bool Backspace;
    }

    public sealed partial class Game : IDisposable
    {
        public World Server { get; private set; }
        public WorldState State => client?.Ready == true ? client.View : Server.State;
        public readonly Clock Timer = new Clock();
        public readonly Stage Stage = new Stage();
        public Orbit Camera = new Orbit();
        public int PersonId = 1, Emotion = -1, HairOverride = -1;
        public Person Selected => State.Find(PersonId) ?? (State.People.Count>0?State.People[0]:null);
        public int Speed => client != null ? client.Speed : Timer.Speed;
        public bool Roof, Follow;
        public Order Tool;
        public Cell Hover;
        public Edge HoverEdge;
        public string PreviewError;
        public float AnimationTime;
        public string Message = "";
        public Order Menu { get; private set; }
        public bool Connected => client?.Ready == true;
        public bool Hosting => host != null;
        public long NetworkBytes => host?.Sent ?? 0;
        readonly string directory;
        Client client;
        Host host;
        float messageTime;
        long savedAt;
        int slot, autoSlot;
        Orbit previous;
        bool people = true, journal, network, files, wardrobe, instant = true, backup;
        int history;
        Cell menuCell;
        int menuVersion;
        Vector2 menuAt;
        Vector2 viewport;
        int resume = 1;
        bool uiHover, consumed;
        public Game(string directory, WorldState initial = null)
        {
            this.directory = directory;
            Local(initial ?? Yard.Create());
        }
        void Local(WorldState initial)
        {
            Server = new World(initial);
            instant=initial.Training;
            Server.Replied += OnResult;
            savedAt = initial.Tick;
            PersonId = initial.People[0].Id;
            Timer.Speed = 1;
            Timer.DebtReset();
            Menu = Tool = Order.None;
            history = 0;
            Follow = false;
        }
        void OnResult(Result r)
        {
            if (client == null && r.Player != 1) return;
            if (!r.Accepted || r.Duplicate) Tell(r.Reason);
        }
        public void Tell(string s)
        {
            messageTime = 4;
            Message = s;
        }
        public void SpeedTo(int speed)
        {
            if (client != null) { Tell("Скорость задаёт хозяин двора"); return; }
            if (speed == 0 && Timer.Speed != 0) resume = Timer.Speed;
            if (speed == 0 || speed == 1 || speed == 2 || speed == 4) Timer.Speed = speed;
        }
        public void Send(Order kind, bool append = false, int index = 0)
        {
            var c = new Command { Kind = kind, Actor = kind == Order.Accept || kind == Order.Decline ? State.Roof.To : PersonId,
                At = kind == Order.Walk ? menuCell : kind == Order.MoveBed ? Hover :
                    kind == Order.Build || kind == Order.Plan || kind == Order.Remove ? HoverEdge.At : default,
                Vertical = HoverEdge.Vertical, Index = index, Append = append,
                Version = Menu!=Order.None && Menu==kind ? menuVersion :
                    kind == Order.Accept || kind == Order.Decline ? State.Roof.Version :
                    kind == Order.Sleep || kind == Order.MoveBed ? State.BedVersion : State.AppleVersion };
            if (client != null) client.Submit(c);
            else Server.Submit(c);
            if (Speed == 0) Tell("Приказ в плане. Пробел продолжит игру.");
            Menu = Order.None;
        }
        public void StartHost()
        {
            if (host != null || client != null) return;
            try { host = new Host(Server); Tell("Двор открыт на этом компьютере"); }
            catch (SocketException) { Tell("Порт занят. Закройте второй хост."); }
        }
        public void Join()
        {
            if (host != null || client != null) return;
            try
            {
                client = new Client();
                client.Replied += OnResult;
                Tell("Подключаемся к двору…");
            }
            catch (SocketException) { Tell("Хост на этом компьютере не найден"); }
        }
        public void Dispose()
        {
            client?.Dispose();
            host?.Dispose();
            host = null;
            client = null;
        }
        string Slot(int n) => Path.Combine(directory,(n<3?"yard-":"auto-")+(n%3+1)+".sav");
        public bool Save(int n = -1)
        {
            if (client != null) { Tell("Сохраняет хозяин двора"); return false; }
            try
            {
                if (Server.Pending > 0) { Tell("Сначала примените запланированные приказы"); return false; }
                Saves.Save(Slot(n<0?slot:n),State);
                if (n<0) Tell("Двор сохранён · слот " + (slot+1));
                return true;
            }
            catch (Exception e) { Tell("Не удалось сохранить. " + e.Message); return false; }
        }
        public bool Load(bool restore = false)
        {
            if (client != null || host != null) { Tell("Сначала закройте сетевую сессию"); return false; }
            try
            {
                string name = Slot(slot) + (restore ? ".bak" : "");
                if (!File.Exists(name)) { Tell("В этом слоте ещё нет сохранения"); return false; }
                Local(Saves.Load(name));
                backup = files = false;
                Tell(restore ? "Открыта копия. Сохраните в другом слоте." : "Двор загружен");
                return true;
            }
            catch (Exception)
            {
                backup = File.Exists(Slot(slot)+".bak");
                files = true;
                Tell("Слот повреждён или несовместим");
                return false;
            }
        }
        void Track()
        {
            if (!Follow)
            {
                previous = Camera;
                Camera = new Orbit { Height = 4.65f, Angle = .28f, Tilt = .41f };
            }
            else Camera = previous;
            Follow = !Follow;
        }

        public void Frame(InputFrame input, Canvas canvas, float seconds)
        {
            messageTime -= seconds;
            if (client != null)
            {
                client.Pump();
                if (client.Closed)
                {
                    Tell(client.Error ?? "Связь потеряна. Возврат в свой двор.");
                    Dispose();
                }
            }
            else
            {
                host?.Pump(Timer.Speed);
                Timer.Advance(seconds,Server.Step);
                if (State.Tick-savedAt >= 1200 && Server.Pending == 0)
                {
                    Save(3+autoSlot);
                    autoSlot = (autoSlot+1)%3;
                    savedAt = State.Tick;
                }
            }
            Listen();
            float dt = Math.Min(.15f,seconds);
            AnimationTime += dt * Math.Min(2,Speed);
            viewport = input.Size;
            if (Selected!=null) PersonId=Selected.Id;
            if (!State.Training) instant=false;
            if (picking)
            {
                uiHover=consumed=false;
                Hud(input,canvas);
                Stage.Build(this,dt);
                return;
            }
            if (input.Pause) SpeedTo(Speed==0?resume:0);
            if (input.Speed >= 0) SpeedTo(input.Speed);
            if (input.Save) Save();
            if (input.Load) Load();
            if (input.ToggleRoof) Roof = !Roof;
            if (input.Journal) { journal=!journal; history=0; }
            if (input.Build) Tool = Tool==Order.Build ? Order.None : Order.Build;
            if (input.Follow) Track();
            if (input.Escape)
            {
                if (audioPanel) audioPanel=false;
                else if (Menu != Order.None) Menu=Order.None;
                else if (network || files || journal || wardrobe) network = files = journal = wardrobe = false;
                else if (Tool != Order.None) Tool=Order.None;
                else if (Follow) Track();
                else people = !people;
            }
            if (Follow && Selected != null) Camera.Center = new Vector3(Selected.X,.94f,Selected.Z);
            Camera.Angle += input.Turn*dt*1.63f;
            if (!Follow) Camera.Center += (Camera.Right*input.Move.X + Camera.Far*input.Move.Y)*(dt*Camera.Height*.72f);
            Camera.Constrain();
            var pos=Camera.Ground(input.Mouse,viewport);
            Hover=new Cell((int)MathF.Floor(pos.X),(int)MathF.Floor(pos.Z));
            bool vertical = Math.Abs(pos.X-MathF.Round(pos.X)) < Math.Abs(pos.Z-MathF.Round(pos.Z));
            HoverEdge=new Edge(vertical ? new Cell((int)MathF.Round(pos.X),Hover.Z) :
                new Cell(Hover.X,(int)MathF.Round(pos.Z)),vertical);
            if (Tool!=Order.None)
            {
                var map=client!=null?new Map(State):Server.Grid;
                PreviewError = Tool==Order.MoveBed ? map.BedError(Hover) :
                    map.BuildError(HoverEdge,Tool==Order.Remove);
            }
            uiHover=consumed=false;
            Hud(input,canvas);
            if (!uiHover)
            {
                Camera.Height *= MathF.Pow(.87f,input.Wheel);
                Camera.Constrain();
                if (!Follow) Camera.Center += pos-Camera.Ground(input.Mouse-input.Pan,viewport);
                if (input.Left || input.Right) Click(input);
            }
            Camera.Constrain();
            Stage.Build(this,dt);
        }

        public Vector2 Project(float x,float y,float z) => Camera.Screen(new Vector3(x,y,z),viewport);
        void Click(InputFrame input)
        {
            if (Menu!=Order.None) { Menu=Order.None; return; }
            if (Tool!=Order.None)
            {
                if (input.Right) Tool=Order.None;
                else if (PreviewError!=null) Tell(PreviewError);
                else { Send(Tool==Order.Build && !instant ? Order.Plan : Tool); if (Tool==Order.MoveBed) Tool=Order.None; }
                return;
            }
            bool Hit(float x,float y,float z,float r) =>
                Vector2.Distance(Project(x,y,z),input.Mouse)<Math.Max(19,r*viewport.Y/Camera.Height);
            foreach (var p in State.People)
            {
                if (p.Doing?.Kind==Order.Sleep && p.Doing.Phase==Phase.Using) continue;
                if (Hit(p.X,1.31f,p.Z,.464f) || Hit(p.X,.668f,p.Z,.48f))
                { PersonId=p.Id; wardrobe=false; return; }
            }
            menuAt=input.Mouse;
            menuCell=Hover;
            var b=State.Bed;
            bool house=Hover.X>=8 && Hover.X<15 && Hover.Z>=11 && Hover.Z<16;
            if (Roof && house) { Roof=false; return; }
            if (!Roof && (Hit(10.5f,.951f,13.31f,.687f) || Hover==Rules.Table)) Menu=State.Stock>0?Order.Eat:Order.Buy;
            else if ((!Roof || !house) && (Hit(b.X+.5f,.52f,b.Z+.5f,.68f) || Hit(b.X+.5f,.56f,b.Z+1.5f,.7f))) Menu=Order.Sleep;
            else if (input.Right && Rules.Inside(Hover)) Menu=Order.Walk;
            menuVersion=Menu==Order.Sleep?State.BedVersion:State.AppleVersion;
        }
    }
}
