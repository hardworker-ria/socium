using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class World
    {
        public readonly WorldState State;
        public readonly Map Grid;
        public readonly Climate Climate;
        readonly Queue<(Command command, int player, bool allowed)> pending = new Queue<(Command,int,bool)>();
        readonly Dictionary<string, Result> receipts = new Dictionary<string, Result>();
        readonly Dictionary<int,List<Cell>> routes = new Dictionary<int,List<Cell>>();
        readonly List<Cell> scratch = new List<Cell>();
        public event Action<Result> Replied;
        public int Pending => pending.Count;
        public World(WorldState state)
        {
            State = state;
            Grid = new Map(state);
            if(state.District!=null)
            {
                Climate=new Climate(state,Grid);
                // Upgrade saves made before food batches were tracked.
                if(state.Pies>0 && state.District.Food.Lots.Count==0) state.District.Food.Add(state.Pies);
            }
            foreach (var p in state.People) routes.Add(p.Id,new List<Cell>());
            foreach (var result in state.Processed) receipts.Add(result.Id, result);
        }

        // Connection identity is never read from a command payload.
        public void Submit(Command command, int player = 1, bool allowed = true)
        {
            if (command == null || !Guid.TryParseExact(command.Id, "N", out _))
                throw new ArgumentException("Неверный ID команды");
            pending.Enqueue((command, player, allowed));
        }

        public void Step()
        {
            State.Tick++;
            int count = pending.Count;
            for (int i = 0; i < count; i++)
            {
                var item = pending.Dequeue();
                var ctx = new CommandContext(item.player, ++State.Sequence, State.Tick, item.allowed);
                var cmd = item.command;
                if (receipts.TryGetValue(cmd.Id, out var saved))
                {
                    Replied?.Invoke(new Result { Id = cmd.Id, Duplicate = true, Player = ctx.Player, Tick = ctx.Tick,
                        Sequence = ctx.Sequence, Accepted = saved.Accepted, Reason = "Повтор. " + saved.Reason });
                    continue;
                }
                string refusal = Apply(cmd, ctx);
                var receipt = new Result { Id = cmd.Id, Player = ctx.Player, Tick = ctx.Tick, Actor = cmd.Actor,
                    Sequence = ctx.Sequence, Accepted = refusal == null, Reason = refusal ?? "Принято" };
                receipts.Add(cmd.Id, receipt);
                State.Processed.Add(receipt);
                Replied?.Invoke(receipt);
            }
            Calendar();
            if(State.District!=null) RouteTick();
            foreach (var p in State.People)
            {
                if(p.Away) { Disembark(p); continue; }
                if (p.Doing!=null || p.Stride!=0 || p.Queue.Count>0 || (p.Autonomous && p.DecideAt<=State.Tick) ||
                    State.Tick%600==0 || State.Tick%900==0) p.ChangedAt=State.Tick;
                if(State.Shop!=null && State.Tick%900==0)
                {
                    p.Social=Math.Max(0,p.Social-4);
                    p.Comfort=Math.Max(0,p.Comfort-2);
                }
                if (State.Tick % 600 == 0) p.Satiety = Math.Max(0, p.Satiety - 1);
                if (State.Tick % 900 == 0) p.Energy = Math.Max(0, p.Energy - 1);
                if (p.Doing == null && p.Stride == 0)
                {
                    if(p.Owner==1) Decide(p);
                    else if(State.District!=null) Neighbour(p);
                }
            }
            Dispatch();
            foreach (var p in State.People)
            {
                var a=p.Doing;
                if(a?.Kind!=Order.Sleep || a.Phase!=Phase.Using) continue;
                var bed=State.BedByKey(a.BedKey);
                if(!Grid.Sheltered(bed.Foot)) a.Draft++;
                if(Climate!=null)
                {
                    double air=Climate.At(bed.Foot);
                    int clothing=p.Outfit==1?4:0;
                    if(air+clothing<16)
                    {
                        if(a.Chill==0) Record(p,$"Холодно спать. В спальне {air:0.0} °C. Проверить батарею.",a.Cause);
                        a.Chill+=Math.Min(40,(int)Math.Ceiling(2*(16-clothing-air)));
                    }
                }
                if(SawRunning() && Exposed(bed.Foot))
                {
                    if(a.Noise++==0)
                    {
                        a.FirstNoise=State.Tick;
                        a.Source=State.Shop.Worker;
                        long sourceCause=State.Find(a.Source)?.Doing?.Cause ?? 0;
                        a.NoiseCause=Record(p,"Не могу уснуть. Слышу пилу из мастерской.",sourceCause!=0?sourceCause:State.Shop.Cause);
                    }
                }
            }
            foreach (var p in State.People) Update(p);
            while (State.Journal.Count > 0 && State.Journal[0].Tick < State.Tick - 86400)
                State.Journal.RemoveAt(0);
        }

        long Record(Person p, string text, long cause = 0, int delta = 0, Cell at = default)
        {
            var f = new Fact { Id = ++State.LastEvent, Actor = p?.Id ?? 0, Tick = State.Tick,
                At = p?.At ?? at, Cause = cause, Text = text, Change = delta };
            State.Journal.Add(f);
            if (p != null) { p.Thought = text; p.ChangedAt=State.Tick; }
            return f.Id;
        }

        string Apply(Command c, CommandContext context)
        {
            if (!context.CanManage || context.Player < 1) return "Нет прав на этот участок";
            var p = State.Find(c.Actor);
            if (p == null || p.Owner != 1) return "Житель вам не подчиняется";
            p.ChangedAt=State.Tick;
            switch (c.Kind)
            {
                case Order.TownWork: return StartRepair(p,c);
                case Order.Answer: return Respond(p,c);
                case Order.Pack: return Pack(p,c);
                case Order.PowerPriority: return Priority(p,c);
                case Order.Restock: return Restock(p,c);
                case Order.PickFruit: return Harvest(p,false);
                case Order.Contribute: return Contribute(p,c);
                case Order.Furnish:
                case Order.Resell:
                case Order.ScrapTable:
                case Order.Contract:
                case Order.Assign:
                case Order.Priority:
                case Order.Quiet:
                case Order.Timber:
                    return Manage(p,c);
                case Order.Talk:
                case Order.Apologize: return Talk(p,c.Index,c.Kind==Order.Apologize);
                case Order.Cover: return RoofPlan(p,c);
                case Order.Partition:
                case Order.Line:
                case Order.Room:
                case Order.Portal:
                case Order.Plan:
                    return Plan(p,c);
                case Order.Build:
                    if(!State.Training) return "В новом дворе нужны доставка и работа";
                    goto case Order.Remove;
                case Order.Remove:
                    bool remove = c.Kind == Order.Remove;
                    if (remove)
                    {
                        foreach(var worker in State.People)
                            if (worker.Doing?.Project==true && worker.Doing.Contains(c.Edge))
                            {
                                Release(worker);
                                return null;
                            }
                    }
                    string error = Grid.BuildError(c.Edge, remove);
                    if (error != null) return error;
                    if (c.Edge.Equals(Rules.Door)) State.DoorBlocked = !remove;
                    else if (remove) { State.Walls.Remove(c.Edge); State.Doors.Remove(c.Edge); }
                    else State.Walls.Add(c.Edge);
                    if (!remove) Pay(c, Rules.WallPrice, "Стена");
                    State.Planks += remove ? 1 : -1;
                    ChangedMap();
                    Record(null, remove ? "Проход открыт. Доска возвращена." :
                        (State.DoorBlocked ? "Вход заколочен. Проверьте путь." : "Стена готова. Ушла одна доска."), at:c.At);
                    return null;
                case Order.BuildBed:
                case Order.ClaimBed:
                case Order.DismantleBed: return BedroomOrder(p,c);
                case Order.MoveBed:
                    if (c.Version != State.BedVersion) return "Кровать уже перенесли";
                    string problem = Grid.BedError(c.At,c.Index);
                    if (problem != null) return problem;
                    State.Bed = c.At;
                    State.BedDirection=c.Index;
                    State.BedVersion++;
                    ChangedMap();
                    Record(null, "Кровать перенесена.", at:c.At);
                    return null;
                case Order.Buy:
                    if (State.Stock > 0 || State.AppleVersion != c.Version) return "На столе уже есть еда или цена изменилась";
                    if (State.Funds < p.FoodPrice) return "Недостаточно денег";
                    Pay(c, p.FoodPrice, "Яблоко у соседа");
                    State.Stock++;
                    State.AppleVersion++;
                    Record(null, $"Купили яблоко у Михаила за {p.FoodPrice/100} руб.", at:Rules.Table);
                    Wake();
                    return null;
                case Order.PaidHelp:
                case Order.Postpone:
                case Order.Accept:
                case Order.Decline:
                    if (p.Id != State.Roof.To) return "У просьбы другой адресат";
                    if (State.Roof.State != Reply.Open || c.Version != State.Roof.Version || State.Tick > State.Roof.Last)
                        return "Ответ уже дан или окно закрыто. " + State.Roof.Outcome;
                    if(c.Kind==Order.PaidHelp)
                    {
                        if(State.Roof.Trust<35) return "Михаил пока не готов нанять вас";
                        State.Roof.Fee=8000;
                        State.Roof.Operation=c.Id;
                    }
                    if(c.Kind==Order.Postpone)
                    {
                        State.Roof.Due+=1800;
                        State.Roof.Until+=1800;
                    }
                    ReplyToRoof(p, c.Kind != Order.Decline, false);
                    return null;
                case Order.Outfit:
                    p.Outfit = 1 - p.Outfit;
                    Record(p, p.Style == 0 ? "Сменил одежду." : "Сменила одежду.");
                    return null;
                case Order.Stop:
                case Order.Resume:
                    Release(p);
                    p.Queue.Clear();
                    p.Autonomous = c.Kind == Order.Resume;
                    p.DecideAt = State.Tick;
                    Record(p, p.Autonomous ? "Снова решаю сам." : "Жду вашего приказа.");
                    return null;
                case Order.Drop:
                case Order.Promote:
                    if ((uint)c.Index >= p.Queue.Count) return "Очередь уже изменилась";
                    var task = p.Queue[c.Index];
                    p.Queue.RemoveAt(c.Index);
                    if (c.Kind == Order.Promote) p.Queue.Insert(0, task);
                    return null;
                case Order.Walk:
                case Order.Eat:
                case Order.ServePie:
                case Order.Sleep:
                    if (!State.Inside(c.At)) return "За пределами участка";
                    if (c.Append && (p.Doing != null || p.Queue.Count > 0))
                    {
                        if (p.Queue.Count >= 12) return "Очередь заполнена";
                        p.Queue.Add(c);
                        return null;
                    }
                    string failure = Start(p, c, false);
                    if (failure == null && !c.Append) p.Queue.Clear();
                    return failure;
                default: return "Недоступное действие";
            }
        }

        void Pay(Command c, int amount, string why)
        {
            State.Balance -= amount;
            State.Seller += amount;
            State.Ledger.Add(new Transfer { Operation = c.Id, From = 1, To = 3, Tick = State.Tick, Cents = amount, Description = why });
        }

        void ChangedMap()
        {
            State.MapVersion++;
            Grid.Rebuild();
            Climate?.Rebuild(Grid);
            foreach (var path in routes.Values) path.Clear();
            Wake();
        }
        void Wake()
        {
            foreach (var p in State.People)
                if (p.Doing?.Phase == Phase.Waiting || (p.Doing == null && p.Blocked))
                {
                    p.DecideAt = State.Tick;
                    p.ChangedAt = State.Tick;
                }
        }

        public Person Reserved(Order kind)
        {
            foreach (var p in State.People)
                if (p.Doing?.Kind == kind && p.Doing.Lease >= State.Tick) return p;
            return null;
        }

        string Start(Person p, Command c, bool automatic)
        {
            bool pie=c.Kind==Order.ServePie;
            if(pie)
            {
                string issue=PieError(c);
                if(issue!=null) return issue;
            }
            Order kind = pie?Order.Eat:c.Kind;
            Cell goal = Grid.Use(kind,c.At);
            if (!pie && kind == Order.Eat && (State.Stock == 0 || State.AppleVersion != c.Version)) return "Этого яблока уже нет";
            if (kind == Order.Sleep && !automatic && State.BedVersion != c.Version) return "Кровать уже перенесли";
            BedPlace bed=default;
            if(kind==Order.Sleep)
            {
                string error=ChooseBed(p,automatic?-1:c.Index,out bed);
                if(error!=null) return error;
                goal=bed.Side;
            }
            if (kind == Order.Eat)
            {
                var holder = Reserved(kind);
                if (holder != null && holder != p) return "Занято. Сейчас это нужно жителю " + holder.Name;
            }
            if ((kind==Order.Sleep?Grid.Closed(Edge.Between(goal,bed.Foot)):!Grid.Usable(kind)) || !Grid.Path(p.Next, goal, scratch)) return "Нет прохода. Проверьте стены и дверь.";
            if (kind == Order.Walk && Grid.Busy(goal) && goal != p.Next) return "Место занято";
            if(pie) PlatePie(p);
            Release(p);
            var path = routes[p.Id];
            path.AddRange(scratch);
            string why = !automatic ? "Ваш приказ" : kind == Order.Help ? "Обещание Михаилу" :
                kind == Order.Eat ? $"Голод, сытость {p.Satiety}/100" : $"Усталость, силы {p.Energy}/100";
            if(kind==Order.Sleep && State.ExtraBeds.Count>0)
                why+=". "+(bed.Resident==p.Id?"Своя кровать":"Общая кровать")+". "+Describe(bed);
            var a = new Activity { Kind = kind, BedKey=bed.Key, Target = goal, Phase = Phase.Walking, Why = why, Automatic = automatic,
                Duration = kind == Order.Eat ? Yard.Apple.Duration : kind == Order.Sleep ? 400 : kind == Order.Help ? (p.Skill==2 ? 110 : 200) : 1,
                Lease = State.Tick + 1200 };
            p.Blocked = false;
            p.Doing = a;
            string decision=kind==Order.Sleep && State.ExtraBeds.Count>0?why+".":why+" · "+Rules.Label(kind).ToLowerInvariant();
            a.Cause=Record(p,decision,kind==Order.Help?State.Roof.Cause:bed.Cause);
            return null;
        }

        void Release(Person p)
        {
            p.ChangedAt=State.Tick;
            if(p.Doing?.Kind==Order.TownWork) Record(p,"Отвлеклись от работы. Резерв свободен.",p.Doing.Cause);
            if(p.Doing?.BedWork==true) CancelBedWork(p);
            if(p.Doing?.Kind==Order.Production) InterruptJob(p);
            if(p.Doing?.Kind==Order.Talk) CancelConversation(p);
            if (p.Doing?.Project==true)
                Record(p,"Чертёж отменён. Доска и деньги освобождены.",p.Doing.Cause);
            routes[p.Id].Clear();
            p.Doing = null;
            p.DecideAt = State.Tick + 60;
        }

        void Decide(Person p)
        {
            if (p.Queue.Count > 0)
            {
                var next = p.Queue[0];
                p.Queue.RemoveAt(0);
                string problem = Start(p, next, false);
                if (problem != null) Record(p, problem);
                return;
            }
            if (!p.Autonomous || p.DecideAt > State.Tick) return;
            p.DecideAt = State.Tick + 80;
            bool hungry = p.Satiety <= 30, sleepy = p.Energy <= 25;
            if (!hungry && !sleepy) { FreeTime(p); return; }
            var food=State.District?.Food;
            bool pie=State.Stock==0 && food!=null && food.Available>0;
            if(State.Shop!=null && hungry && State.Stock==0 && !pie && (!sleepy || p.Satiety<=p.Energy))
            {
                string err=Harvest(p,true);
                if(err==null) return;
                if(!sleepy)
                {
                    p.Blocked=true;
                    if(p.Thought!=err) Record(p,err);
                    return;
                }
            }
            string Need(Order need)
            {
                bool serve=need==Order.Eat && pie;
                return Start(p,new Command { Kind=serve?Order.ServePie:need,Version=serve?food.Revision:State.AppleVersion },true);
            }
            Order first = hungry && (!sleepy || p.Satiety <= p.Energy) ? Order.Eat : Order.Sleep;
            string failure = Need(first);
            if (failure == null) return;
            if (hungry && sleepy && Need(first == Order.Eat ? Order.Sleep : Order.Eat) == null) return;
            p.Blocked = true;
            if (p.Thought != failure) Record(p,failure);
        }

        void Update(Person p)
        {
            // Complete the current 1 m crossing even if a command was cancelled mid-stride.
            if (p.Stride > 0)
            {
                if (++p.Stride < Rules.Steps) return;
                Grid.Release(p.At);
                p.At = p.Next;
                p.Stride = 0;
            }
            var a = p.Doing;
            if (a == null) return;
            if (State.Tick > a.Lease)
            {
                Record(p,"Слишком долго нет пути. Освобождаю место.",a.Cause);
                Release(p);
                return;
            }
            if (a.Phase == Phase.Waiting && p.DecideAt > State.Tick) return;
            if (a.Kind==Order.Sleep?Grid.Closed(Edge.Between(a.Target,State.BedByKey(a.BedKey).Foot)):!Grid.Usable(a.Kind)) { Wait(p,"Стена мешает воспользоваться предметом."); return; }
            if (p.At != a.Target)
            {
                var path = routes[p.Id];
                if (path.Count == 0 && !Grid.Path(p.At,a.Target,path)) { Wait(p,"Нет прохода. Уберите стену."); return; }
                Cell next = path[path.Count-1];
                if (Grid.Busy(next))
                {
                    if (!Grid.Path(p.At,a.Target,path,true))
                    {
                        if(State.Shop!=null && MakeWay(next,p)) return;
                        Wait(p,"Жду, пока освободится проход.");
                        return;
                    }
                    next = path[path.Count-1];
                }
                if(a.Phase==Phase.Waiting) p.Thought="Проход свободен. "+a.Why+".";
                path.RemoveAt(path.Count-1);
                a.Phase = Phase.Walking;
                a.Lease = State.Tick + 1200;
                p.Next = next;
                p.Facing = next.Z > p.Z ? 0 : next.X > p.X ? 1 : next.Z < p.At.Z ? 2 : 3;
                p.Stride = 1;
                Grid.Occupy(p);
                return;
            }
            if(a.Phase!=Phase.Using && a.Kind==Order.Production)
                Record(p,State.Shop.Step==JobStep.Saw?"Собираю стол. "+(p.Energy<60?"После плохого отдыха руки устают.":"Доски на месте.") :
                    State.Shop.Task+" · "+a.Why,a.Cause);
            a.Phase = Phase.Using;
            if (a.Kind == Order.Eat) p.Facing = 0;
            if (a.Kind == Order.Sleep) p.Facing = (1+State.BedByKey(a.BedKey).Direction)&3;
            if(a.BedWork) { BedTick(p); return; }
            if(a.Kind==Order.PickFruit) p.Facing=1;
            if(a.Kind==Order.Break) p.Facing=a.Target==Rules.Seat?2:p.Skill==1?0:1;
            if(a.Kind==Order.TownWork) { RepairTick(p); return; }
            if(a.Kind==Order.Commute) { Arrive(p); return; }
            if(a.Kind==Order.Production) { ProductionTick(p); return; }
            if(a.Kind==Order.Talk) { ConversationTick(p); return; }
            if(a.Covering && a.Kind==Order.Work) a.Lease=State.Tick+1200;
            if(a.Project) p.Facing=a.Kind==Order.Haul?2:a.Site.Vertical?(a.Site.At==p.At?3:1):(a.Site.At==p.At?2:0);
            if (++a.Elapsed < a.Duration) return;
            if (a.Project) { AdvanceProject(p); return; }
            if(a.Kind==Order.Break) { FinishBreak(p); return; }
            if(a.Kind==Order.PickFruit)
            {
                int gain=Math.Min(100-p.Satiety,Yard.Apple.Gain);
                p.Satiety+=gain;
                State.FruitAt=State.Tick+7200;
                Record(p,$"Яблоко из сада. Сытость +{gain}. Следующий сбор в {Rules.Time(State.FruitAt)}.",a.Cause,gain);
                Release(p);
                return;
            }
            if (a.Kind == Order.Eat)
            {
                int gain = Math.Min(100 - p.Satiety,Yard.Apple.Gain);
                State.Stock--;
                State.AppleVersion++;
                p.Satiety += gain;
                bool pie=State.District?.Food.OnPlate==true;
                if(pie) { State.District.Food.OnPlate=false; State.District.LastChange=State.Tick; }
                Record(p,(pie?"Пирожок":"Яблоко")+$" со стола. Сытость +{gain} · {a.Why}",a.Cause,gain);
            }
            else if (a.Kind == Order.Sleep)
            {
                int draft=(28*a.Draft+a.Duration-1)/a.Duration;
                int noise=(60*a.Noise+a.Duration-1)/a.Duration;
                int cold=(a.Chill+a.Duration-1)/a.Duration;
                int gain=Math.Min(100-p.Energy,Math.Max(6,68-draft-noise-cold));
                p.LastCold=cold;
                bool own=State.BedByKey(a.BedKey).Resident==p.Id;
                p.Comfort=Math.Clamp(p.Comfort+(own?16:8)-(draft>0?23:0)-noise/2-cold/2,0,100);
                p.Energy+=gain;
                p.LastNoise=a.FirstNoise;
                p.LastLoss=noise;
                p.LastGain=gain;
                long cause=a.NoiseCause!=0?a.NoiseCause:a.Cause;
                if(noise>=12 && a.Source!=0)
                {
                    var bond=Relationship(p,a.Source);
                    bond.Value=Math.Max(0,bond.Value-noise/2);
                    bond.GrudgeUntil=State.Tick+7200;
                    bond.Cause=Record(p,$"{State.Find(a.Source).FirstName} мешает спать. Доверие −{noise/2}. Не хочу общаться.",cause,-noise/2);
                }
                string detail=noise>0?$"Пила с {Rules.Time(a.FirstNoise)}, потеря {noise} сил. ":"";
                if(own) detail+="Своя кровать, комфорт +8. ";
                if(cold>0) detail+=$"Холод −{cold}. ";
                Record(p,$"{(draft==0?"Сон в доме":"Сквозняк, комната открыта")}. Силы +{gain}. "+detail,cause,gain);
            }
            else if (a.Kind == Order.Help) ResolveRoof(p,true);
            else Record(p,"На месте. " + a.Why,a.Cause);
            Release(p);
        }

        // A worker stepping into an alcove keeps both the current action and its lease.
        // Prefer a perpendicular bay. Give the other walker time to clear the crossing.
        bool Sidestep(Person who,Person other)
        {
            var a=who.Doing;
            if(who.Stride!=0 || a==null || a.Phase==Phase.Using || who.At==a.Target) return false;
            Cell here=who.At;
            bool horizontal=here.Z==other.At.Z;
            foreach(var dir in Rules.Directions)
            {
                if(horizontal ? dir.X!=0 : dir.Z!=0) continue;
                var cell=here.Offset(dir.X,dir.Z);
                if(!Grid.Free(cell) || Grid.Busy(cell) || Grid.Closed(Edge.Between(here,cell))) continue;
                who.Facing=dir.Z>0?0:dir.X>0?1:dir.Z<0?2:3;
                who.Next=cell;
                who.Stride=1;
                Grid.Occupy(who);
                routes[who.Id].Clear();
                a.Phase=Phase.Waiting;
                who.DecideAt=State.Tick+Rules.Steps*4;
                other.DecideAt=State.Tick+Rules.Steps+1;
                Record(who,"Уступаю дорогу. Здесь проходит "+other.FirstName+".",a.Cause);
                return true;
            }
            return false;
        }

        bool MakeWay(Cell cell,Person walker,bool allowRelay=true)
        {
            foreach(var q in State.People)
            {
                if(q.Away || q.At!=cell || q.Stride>0) continue;
                if(q.Doing!=null && q.Doing.Kind!=Order.Break)
                {
                    if(q.Doing.Phase==Phase.Using || q.At==q.Doing.Target) continue;
                    if(!Grid.Path(q.At,q.Doing.Target,scratch) || scratch.Count==0 || scratch[scratch.Count-1]!=walker.At) continue;
                    if(Sidestep(q,walker))
                    {
                        walker.Doing.Phase=Phase.Waiting;
                        return true;
                    }
                    if(Sidestep(walker,q)) return true;
                    continue;
                }
                if(!q.Autonomous || q.Queue.Count!=0) continue;
                foreach(var dir in Rules.Directions)
                {
                    var dest=cell.Offset(dir.X,dir.Z);
                    if(!Grid.Free(dest) || Grid.Busy(dest) || Grid.Closed(Edge.Between(cell,dest))) continue;
                    EndBreak(q);
                    q.Doing=new Activity { Kind=Order.Walk, Automatic=true, Target=dest, Duration=1,
                        Why="Уступаю дорогу", Phase=Phase.Walking, Lease=State.Tick+160,
                        Cause=Record(q,"Отойду, здесь проходит "+walker.FirstName+".") };
                    return false;
                }
                // A queue of idle workers can block both exits of a work site.
                if(!allowRelay) continue;
                foreach(var person in State.People)
                {
                    if(person==walker || person==q || person.At.Distance(cell)!=1 || person.Doing!=null ||
                        person.Stride>0 || !person.Autonomous || Grid.Closed(Edge.Between(person.At,cell))) continue;
                    MakeWay(person.At,q,false);
                    if(person.Doing!=null) break;
                }
            }
            return false;
        }

        void Wait(Person p, string reason)
        {
            var a = p.Doing;
            if (a.Phase != Phase.Waiting || p.Thought != reason) Record(p,reason,a.Cause);
            a.Phase = Phase.Waiting;
            p.DecideAt = State.Tick + 40;
        }
    }
}
