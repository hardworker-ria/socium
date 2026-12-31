using System;
using System.IO;
using System.Collections.Generic;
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
        public bool Backspace, Hide;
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
        public bool Hidden { get; private set; }
        public Order Tool;
        public int BedRotation;
        public Cell Hover;
        public Edge HoverEdge;
        public string PreviewError;
        public float AnimationTime;
        public float Sun
        {
            get
            {
                float v=Rules.Daylight(State.Tick);
                var d=State.District;
                if(d==null) return v;
                long t=d.Elapsed(State.Tick);
                if(t<16000) return v*(1-.59f*Math.Clamp((t-2500)/9100f,0,1));
                return v;
            }
        }
        public float HomePower => State.District==null || State.District.Circuit.Radiator?1:0;
        public Vector4 Weather => State.District==null?Vector4.Zero:new Vector4(1,State.District.Rain(State.Tick)?1:0,
            State.District.Lit?1:0,State.District.Fire(State.Tick)?1:0);
        public string Message = "";
        public Order Menu { get; private set; }
        public bool Connected => client?.Ready == true;
        public bool Hosting => host != null;
        public long NetworkBytes => host?.Sent ?? 0;
        readonly string directory;
        Client client;
        Host host;
        float messageTime;
        bool pausedNotice;
        long savedAt;
        int slot, autoSlot;
        Orbit previous;
        bool people = true, journal, network, files, wardrobe, instant = true, backup;
        int history;
        long historyCause;
        Cell menuCell;
        int menuVersion, partner;
        Repair pickedRepair;
        Edge? anchor;
        bool acoustics;
        public readonly List<Cell> RoofPreview=new List<Cell>();
        public readonly List<Edge> Preview = new List<Edge>();
        public bool MarkRooms => !Hidden && acoustics && State.Shop!=null && !Roof;
        public bool Shaping => Tool==Order.Line || Tool==Order.Room || Tool==Order.Portal || Tool==Order.Partition;
        Map guestMap;
        WorldState guestState;
        int guestVersion;
        long guestTick;
        public Map ViewMap
        {
            get
            {
                if(client?.Ready!=true) return Server.Grid;
                if(guestState!=State || guestVersion!=State.MapVersion || (Tool!=Order.None && guestTick!=State.Tick))
                {
                    if(guestState!=State || guestVersion!=State.MapVersion) guestMap=new Map(State);
                    else guestMap.Rebuild();
                    guestState=State;
                    guestVersion=State.MapVersion;
                    guestTick=State.Tick;
                }
                return guestMap;
            }
        }
        void SetTool(Order tool)
        {
            Tool=tool;
            if(BedTool)
            {
                Roof=false;
                BedRotation=tool==Order.BuildBed?0:State.BedDirection;
            }
            anchor=null;
            Menu=Order.None;
            Preview.Clear();
        }
        Command Shape()
        {
            var edge=anchor??HoverEdge;
            return new Command { Actor=PersonId, Kind=Tool, At=Tool==Order.Room ? (anchor?.At??Hover) : Tool==Order.Partition ? default : edge.At,
                Vertical=edge.Vertical, End=Tool==Order.Partition ? default : Hover };
        }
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
            Hidden=profile=showGrid=false;
            townTab=0;
            Camera=initial.District==null?new Orbit():Street();
            instant=initial.Training;
            Server.Replied += OnResult;
            savedAt = initial.Tick;
            PersonId = initial.People[0].Id;
            Timer.Speed = 1;
            Timer.DebtReset();
            SetTool(Order.None);
            acoustics=false;
            until=0;
            history = 0;
            historyCause=0;
            Follow = false;
        }
        void OnResult(Result r)
        {
            if (client == null && r.Player != 1) return;
            if (!r.Accepted || r.Duplicate) Tell(r.Reason);
        }
        public void Tell(string s)
        {
            pausedNotice=false;
            messageTime = 4;
            Message = s;
        }
        public void SpeedTo(int speed)
        {
            if (client != null) { Tell("Скорость задаёт хозяин двора"); return; }
            if (speed == 0 && Timer.Speed != 0) resume = Timer.Speed;
            if (speed == 0 || speed == 1 || speed == 2 || speed == 4) Timer.Speed = speed;
        }
        Order Meal => State.Stock>0?Order.Eat:State.District!=null && State.Pies>State.District.Food.Reserve?Order.ServePie:Order.Buy;
        public void Send(Order kind, bool append = false, int index = 0)
        {
            bool answer=kind==Order.Accept || kind==Order.Decline || kind==Order.PaidHelp || kind==Order.Postpone;
            var c = new Command { Kind = kind, Actor = answer ? State.Roof.To : PersonId,
                At = kind == Order.Walk ? menuCell : kind == Order.MoveBed || kind==Order.BuildBed || kind==Order.Cover ? Hover :
                    kind == Order.Build || kind == Order.Plan || kind == Order.Remove ? HoverEdge.At : default,
                Vertical = HoverEdge.Vertical, Index = index, Append = append,
                Version = Menu!=Order.None && Menu==kind ? menuVersion :
                    answer ? State.Roof.Version :
                    kind == Order.Sleep || kind == Order.MoveBed ? State.BedVersion : State.AppleVersion };
            if(kind==Order.Assign || kind==Order.Contract || kind==Order.Furnish || kind==Order.Resell || kind==Order.ScrapTable)
                c.Version=Menu==kind?menuVersion:State.Shop.Revision;
            if((kind==Order.Pack || kind==Order.ServePie) && State.District!=null) c.Version=State.District.Food.Revision;
            if(kind==Order.PowerPriority && State.District!=null) c.Version=State.District.ElectricalVersion;
            if(kind==Order.Answer && State.District!=null) c.Version=(int)State.District.Revision;
            if(kind==Order.BuildBed || kind==Order.ClaimBed || kind==Order.DismantleBed)
                c.Version=Menu==Order.Sleep?menuVersion:State.BedVersion;
            if(kind==Order.MoveBed || kind==Order.BuildBed) c.Index=BedRotation;
            if(kind==Order.Sleep) c.Index=Menu==Order.Sleep?menuBed:-1;
            if(kind==Order.Contribute) c.Version=(int)Selected.Wallet;
            if(kind==Order.Talk || kind==Order.Apologize) c.Index=partner;
            if(kind==Order.Partition || kind==Order.Portal || kind==Order.Line || kind==Order.Room) c=Shape();
            if (client != null) client.Submit(c);
            else Server.Submit(c);
            if(Speed==0)
            {
                Tell(client!=null?"Приказ отправлен. Хост поставил время на паузу.":"Приказ в плане. Пробел продолжит игру.");
                pausedNotice=true;
            }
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
                history=0;
                historyCause=0;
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
            history=0;
            historyCause=0;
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
                AdvanceTime(input,seconds);
                if (!Waiting && State.Tick-savedAt >= 1200 && Server.Pending == 0)
                {
                    Save(3+autoSlot);
                    autoSlot = (autoSlot+1)%3;
                    savedAt = State.Tick;
                }
            }
            if(pausedNotice && Speed!=0) { messageTime=0; pausedNotice=false; }
            Listen();
            float dt = Math.Min(.15f,seconds);
            AnimationTime += dt * Math.Min(2,Speed);
            viewport = input.Size;
            if (Selected!=null) PersonId=Selected.Owner==1?Selected.Id:State.People[0].Id;
            if (!State.Training) instant=false;
            if (picking)
            {
                uiHover=consumed=false;
                Hud(input,canvas);
                Stage.Build(this,dt);
                return;
            }
            if(input.Hide)
            {
                Hidden=!Hidden;
                if(Hidden) { SetTool(Order.None); audioPanel=files=journal=network=wardrobe=false; }
            }
            if(Hidden && (input.Escape || input.Build || input.Journal)) Hidden=false;
            if (input.Pause) SpeedTo(Speed==0?resume:0);
            if (input.Speed >= 0) SpeedTo(input.Speed);
            if (input.Save) Save();
            if (input.Load) Load();
            if(input.ToggleRoof && BedTool) BedRotation=(BedRotation+1)&3;
            else if(input.ToggleRoof) Roof=!Roof;
            if (input.Journal) { journal=!journal; history=0; historyCause=0; }
            if (input.Build) SetTool(Tool==Order.Build ? Order.None : Order.Build);
            if (input.Follow) Track();
            if (input.Escape)
            {
                if (audioPanel) audioPanel=false;
                else if (Menu != Order.None) Menu=Order.None;
                else if (network || files || journal || wardrobe) network = files = journal = wardrobe = false;
                else if (Tool != Order.None) SetTool(Order.None);
                else if (profile) profile=false;
                else if (Follow) Track();
                else people = !people;
            }
            if (Follow && Selected != null) Camera.Center = new Vector3(Selected.X,.94f,Selected.Z);
            Camera.Angle += input.Turn*dt*1.63f;
            if (!Follow) Camera.Center += (Camera.Right*input.Move.X + Camera.Far*input.Move.Y)*(dt*Camera.Height*.72f);
            Camera.Constrain(State.Span);
            var pos=Camera.Ground(input.Mouse,viewport);
            Hover=new Cell((int)MathF.Floor(pos.X),(int)MathF.Floor(pos.Z));
            bool vertical = Math.Abs(pos.X-MathF.Round(pos.X)) < Math.Abs(pos.Z-MathF.Round(pos.Z));
            HoverEdge=new Edge(vertical ? new Cell((int)MathF.Round(pos.X),Hover.Z) :
                new Cell(Hover.X,(int)MathF.Round(pos.Z)),vertical);
            if (Tool!=Order.None)
            {
                var map=ViewMap;
                Preview.Clear();
                PreviewError = Tool==Order.Cover?map.CoverError(Hover,RoofPreview):Shaping ? map.Blueprint(Shape(),Preview,out _) : BedTool ? map.BedError(Hover,BedRotation,Tool==Order.BuildBed) :
                    Tool==Order.Build && State.Shop!=null ? map.Blueprint(Shape(),Preview,out _) : map.BuildError(HoverEdge,Tool==Order.Remove);
            }
            uiHover=consumed=false;
            if(Hidden) canvas.Items.Clear();
            else Hud(input,canvas);
            if (!uiHover)
            {
                Camera.Height *= MathF.Pow(.87f,input.Wheel);
                Camera.Constrain(State.Span);
                if (!Follow) Camera.Center += pos-Camera.Ground(input.Mouse-input.Pan,viewport);
                if (!Hidden && (input.Left || input.Right)) Click(input);
            }
            Camera.Constrain(State.Span);
            Stage.Build(this,dt);
        }

        public Vector2 Project(float x,float y,float z) => Camera.Screen(new Vector3(x,y,z),viewport);
        void Click(InputFrame input)
        {
            if (Menu!=Order.None) { Menu=Order.None; return; }
            if (Tool!=Order.None)
            {
                if (input.Right) SetTool(Order.None);
                else if((Tool==Order.Room || Tool==Order.Line) && anchor==null && State.Inside(Hover))
                    anchor=Tool==Order.Room ? new Edge(Hover) : HoverEdge;
                else if (PreviewError!=null) Tell(PreviewError);
                else { Send(Tool==Order.Build && !instant ? Order.Plan : Tool); if (Shaping || BedTool || Tool==Order.Cover) SetTool(Order.None); }
                return;
            }
            bool Hit(float x,float y,float z,float r) =>
                Vector2.Distance(Project(x,y,z),input.Mouse)<Math.Max(19,r*viewport.Y/Camera.Height);
            foreach (var p in State.People)
            {
                if (p.Away || p.Doing?.Kind==Order.Sleep && p.Doing.Phase==Phase.Using) continue;
                if (Hit(p.X,1.31f,p.Z,.464f) || Hit(p.X,.668f,p.Z,.48f))
                {
                    if((input.Right || p.Owner!=1) && p.Id!=PersonId)
                    {
                        partner=p.Id;
                        menuAt=input.Mouse;
                        Menu=Order.Talk;
                    }
                    else { PersonId=p.Id; wardrobe=false; }
                    return;
                }
            }
            menuAt=input.Mouse;
            menuCell=Hover;
            bool house=Hover.X>=8 && Hover.X<15 && Hover.Z>=11 && Hover.Z<16;
            if(State.District!=null && input.Right)
            {
                pickedRepair=Hover==new Cell(26,5) || Hit(26.5f,2.1f,5.5f,.66f)?Repair.Light:
                    Hover==District.Stop || Hit(22.5f,1.35f,5.5f,.58f)?Repair.Sign:
                    Hit(24.5f,.74f,11.5f,.73f)?State.District.Heater?Repair.Fuel:Repair.Stove:
                    District.InHall(Hover)?State.District.Sealed?Repair.Tea:Repair.Glazing:Repair.None;
                if(pickedRepair!=Repair.None)
                {
                    Menu=Order.TownWork;
                    return;
                }
            }
            if(State.District!=null && !input.Right && (District.InHall(Hover) || Hover==District.Stop || Hover==District.Lamp))
            {
                Roof=false;
                townTab=0;
                Tell("Выберите человека справа, затем работу в разделе «Зал».");
                return;
            }
            if (Roof && house) { Roof=false; return; }
            if(wantsBench() && !Roof)
            {
                Menu=State.Shop.Active?Order.Assign:Order.Contract;
                menuVersion=State.Shop.Revision;
                return;
            }
            bool wantsBench() => State.Shop!=null && (Hit(9.5f,.95f,15.5f,.67f) || Hover==Workshop.Bench);
            if(State.Shop!=null && (Hover==new Cell(7,7) || Hit(7.5f,1.66f,7.5f,1.14f))) Menu=Order.PickFruit;
            else if(State.Shop!=null && (Hover==new Cell(12,7) || Hit(12.5f,.25f,7.5f,.46f))) Menu=Order.Timber;
            else if (!Roof && (Hit(10.5f,.951f,13.31f,.687f) || Hover==Rules.Table)) Menu=Meal;
            else if ((!Roof || !house) && PickBed(input.Mouse)) Menu=Order.Sleep;
            else if (input.Right && State.Inside(Hover)) Menu=Order.Walk;
            menuVersion=Menu==Order.Sleep?State.BedVersion:State.AppleVersion;
        }
    }
}
