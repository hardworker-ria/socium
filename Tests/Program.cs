using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using Socium;

internal static class Program
{
    static int passed;
    static void Check(bool good, string description = "")
    {
        if (!good) throw new Exception("Проверка не прошла. " + description);
    }
    static void Test(string name, Action action)
    {
        action();
        Console.WriteLine("OK  " + name);
        passed++;
    }
    static Command Cmd(Order o, int id = 1, Cell at = default, int v = 0) =>
        new Command { Kind = o, Actor = id, Version = v, At = at };
    static World New() => new World(Yard.Create());
    static void Run(World w, long until)
    {
        while (w.State.Tick < until) w.Step();
    }
    static void Bedrooms()
    {
        Test("Новая кровать, конфликт планов, отмена, личное место и демонтаж",BedroomChecks.Build);
        Test("Сон вдвоём в разных комнатах, шум, причина и загрузка",BedroomChecks.Rest);
        Test("В мороз житель предпочитает тепло своему месту",BedroomChecks.WinterNight);
        Test("Выбор и личная кровать через интерфейс, поворот и поза сна",BedroomChecks.Controls);
    }
    static void Main(string[] args)
    {
        if (args.Length != 0 && args[0] == "guest") { Guest(int.Parse(args[1]), int.Parse(args[2])); return; }
        if (args.Length != 0 && args[0] == "district-bench") { DistrictBench(); return; }
        if (args.Length != 0 && args[0] == "bedrooms") { Bedrooms(); return; }
        if (args.Length != 0 && args[0] == "bench") { Bench(); return; }
        Test("Выбор → дверь → яблоко → причина", () =>
        {
            var w = New();
            var p = w.State.Find(1);
            w.Submit(Cmd(Order.Eat));
            bool door = false;
            while (w.State.Stock > 0 && w.State.Tick < 200)
            {
                w.Step();
                if (p.Stride > 0 && Edge.Between(p.At,p.Next).Equals(Rules.Door)) door = true;
            }
            Check(door && p.Satiety == 60 && p.At == new Cell(10,12));
            Check(w.State.Journal.Last().Change == 38 && w.State.Journal.Last().Cause > 0);
        });
        Test("Автономия и две потребности", () =>
        {
            var w = New();
            Run(w,850);
            Check(w.State.Stock == 0 && w.State.Find(2).Energy == 84);
        });
        Test("Два голодных, одна порция", () =>
        {
            var w = New();
            w.State.Find(2).Satiety = 8;
            Run(w,550);
            Check(w.State.Journal.Count(f => f.Change == 38) == 1 && w.State.Find(2).Doing.Kind == Order.Sleep);
        });
        Test("Отмена и освобождение на ходу, очередь", () =>
        {
            var w = New();
            w.Submit(Cmd(Order.Eat));
            Run(w,6);
            w.Submit(Cmd(Order.Stop));
            w.Submit(Cmd(Order.Eat,2));
            var later = Cmd(Order.Walk,2,new Cell(12,11));
            later.Append = true;
            w.Submit(later);
            w.Step();
            Check(w.State.Stock == 1 && w.Reserved(Order.Eat).Id == 2);
            Run(w,250);
            Check(w.State.Find(2).At == later.At && w.State.Stock == 0);
        });
        Test("Перекрытие входа и демонтаж", () =>
        {
            var w = New();
            w.Submit(Cmd(Order.Eat));
            w.Step();
            w.Submit(Cmd(Order.Build,1,Rules.Door.At));
            Run(w,45);
            Check(w.State.Find(1).Doing.Phase == Phase.Waiting && w.State.Stock == 1);
            w.Submit(Cmd(Order.Remove,1,Rules.Door.At));
            Run(w,205);
            Check(w.State.Stock == 0 && w.State.Planks == 12);
        });
        Test("Стена не пересекает движущегося человека", () =>
        {
            var w = New();
            w.Submit(Cmd(Order.Walk,1,new Cell(10,10)));
            w.Step();
            w.Submit(Cmd(Order.Build,1,new Cell(10,10)));
            w.Step();
            Check(!w.State.Processed.Last().Accepted && w.State.Planks == 12);
        });
        Test("Права, границы и повтор сделки", () =>
        {
            var w = New();
            w.Submit(Cmd(Order.Build,1,new Cell(8,8)),12,false);
            w.Submit(Cmd(Order.Walk,1,new Cell(int.MinValue,9)));
            w.Submit(Cmd(Order.Help));
            w.Step();
            Check(w.State.Processed.All(x => !x.Accepted) && w.State.Balance == 32000);
            w.State.Stock = 0;
            w.State.Balance = 3;
            w.Submit(Cmd(Order.Buy));
            w.Step();
            Check(w.State.Seller == 0 && w.State.Stock == 0);
            w.State.Balance = 3000;
            var buy = Cmd(Order.Buy);
            w.Submit(buy);
            w.Submit(buy);
            w.Step();
            Check(w.State.Balance == 700 && w.State.Stock == 1 && w.State.Ledger.Count == 1);
        });
        Test("Кровать и старая версия точки сна", () =>
        {
            var w = New();
            w.Submit(Cmd(Order.MoveBed,1,new Cell(12,14)));
            w.Submit(Cmd(Order.Sleep,2));
            w.Step();
            Check(!w.State.Processed.Last().Accepted);
            w.Submit(Cmd(Order.Sleep,2,v:1));
            Run(w,550);
            Check(w.State.Find(2).Energy == 84 && w.State.Find(2).At == new Cell(11,14));
        });
        Test("Пауза и накопленный долг", () =>
        {
            var w = New();
            var clock = new Clock { Speed = 0 };
            w.Submit(Cmd(Order.Eat));
            clock.Advance(3,w.Step);
            Check(w.Pending == 1 && w.State.Tick == 0);
            clock.Speed = 4;
            clock.Advance(1,w.Step);
            Check(w.State.Tick == 16 && clock.Debt == 64 && w.Pending == 0);
            for (int i=0;i<4;i++) clock.Advance(0,w.Step);
            Check(w.State.Tick == 80);
        });
        Test("Снимок на подходе, во время еды и перед дедлайном", () =>
        {
            var w = New();
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".sav");
            w.Submit(Cmd(Order.Eat));
            foreach (int tick in new[] { 17, 100, 899 })
            {
                Run(w,tick);
                Saves.Save(path,w.State);
                var other = new World(Saves.Load(path));
                Run(w,tick+10);
                Run(other,tick+10);
                Check(Wire<WorldState>.Encode(w.State).SequenceEqual(Wire<WorldState>.Encode(other.State)),"Тик " + tick);
            }
            Check(w.State.Roof.Automatic && w.State.Roof.State == Reply.Promised);
            using (var file = File.OpenWrite(path)) { file.Seek(-3,SeekOrigin.End); file.WriteByte(0); }
            bool caught = false;
            try { Saves.Load(path); } catch (InvalidDataException) { caught = true; }
            Check(caught && Saves.Load(path+".bak").Tick == 100);
            File.Delete(path);
            File.Delete(path+".bak");
        });
        Test("Последний ответ, отказ конкуренту, помощь и срыв", () =>
        {
            var w = New();
            Run(w,899);
            w.Submit(Cmd(Order.Accept,v:1));
            w.Submit(Cmd(Order.Decline,v:1),2);
            Run(w,1800);
            Check(w.State.Roof.State == Reply.Kept && w.State.Roof.Trust == 57 && !w.State.Processed.Last().Accepted);
            w = New();
            Run(w,200);
            w.Submit(Cmd(Order.Accept,v:1));
            w.Submit(Cmd(Order.Stop));
            Run(w,1900);
            Check(w.State.Roof.State == Reply.Broken && w.State.Roof.Trust == 35);
        });
        Test("Двое суток без зависших резервов", () =>
        {
            var w = New();
            Run(w,172800);
            Saves.Validate(w.State);
            Check(w.Reserved(Order.Eat) == null && w.State.People.Count == 2 && w.State.Stock == 0);
        });
        Test("Хост и два отдельных процесса, повтор, версия и переподключение",Network);
        Test("Гость отменяет доставку в зал, повтор, отклонение старой и будущей версий",CoopWorkshop.CancelDelivery);
        Test("Слот протокола 8, брошенный стол, передача доставки и расчёт",WorkshopContinuity.Legacy);
        Test("Смена сборщика, спор двух игроков и влияние на срок сдачи",WorkshopContinuity.Contention);
        Test("Геометрия, две фигуры и 48 сочетаний внешности",Controls.Art);
        Test("Полный ввод в 1366×768",()=>Controls.Input(1366,768));
        Test("Полный ввод в 1920×1080",()=>Controls.Input(1920,1080));
        Test("Полный ввод в 2560×1080",()=>Controls.Input(2560,1080));
        Test("Состав, профессии, seed, запрет мгновенной стройки",Building.Draft);
        Test("Чертёж, доставка, отмена, спор и загрузка",Building.Work);
        Test("Замкнутая спальня и последствия сквозняка",Building.Rooms);
        Test("События звука не дублируются после загрузки",Regression.Sound);
        Test("Разные камеры, одинаковый мир",Regression.Cameras);
        Test("Дельта состояния исключает неизменившихся жителей",Regression.RoomDelta);
        Test("Выбор состава мышью и начало строительства",Regression.NewSession);
        Test("Мастерская, выплата, сохранение, повтор",Shift.Sale);
        Test("Разборка готового стола: резерв, оплата, сохранение и конкуренция",TableDisposition.Bench);
        Test("Разборка в пути: фактический груз, отказ при нехватке денег",TableDisposition.Carry);
        Test("Выбор разборки из интерфейса мастерской",TableDisposition.Controls);
        Test("Прерывание, груз и просрочка",Shift.Halt);
        Test("Последствия шума, дверь и тихий режим",Shift.Insulation);
        Test("Контур комнаты, отмена и частичный расход",Shift.Plans);
        Test("Разговор, отказ и поддержка",Shift.Talk);
        Test("Мастерская через UI 1366",()=>Shift.Controls(1366,768));
        Test("Мастерская через UI 1920",()=>Shift.Controls(1920,1080));
        Test("Мастерская через UI 2560",()=>Shift.Controls(2560,1080));
        Test("Новый дом, кровля, кровать и снос",Shift.Roof);
        Test("Сад и вклад в общую кассу",Shift.Household);
        Test("Сутки автономной жизни, вечер и утро",Shift.TimeOfDay);
        Test("120 заказов, 40 стартовых составов",Shift.Orders);
        Test("Разъезд в коридоре с одним карманом",Shift.Corridor);
        Test("Обида за шум, отказ и извинение",Shift.Grudge);
        Test("История шума, сна и обиды после загрузки",GameplayQa.NoiseCause);
        Test("Переход по причине в журнале на трёх размерах окна",GameplayQa.JournalLink);
        Test("Платный ремонт, перенос и срыв обещания",Shift.Neighbor);
        Test("Кровать в четырёх направлениях, подход, сохранение, сеть и ввод",Shift.Rotate);
        Test("Мастерская на слух, перерыв и тишина",Shift.ToolsAudio);
        Test("Поиск пути на 128 × 128, сравнение с обходом в ширину",RouteChecks.Navigation);
        Test("Рейс, загрузка в пути и накануне проверки, утро",RouteChecks.Win);
        Test("Один стол, установка, использование, разборка и продажа",RouteChecks.Table);
        Test("Холодный зал и пропущенный рейс",RouteChecks.Cold);
        Test("Один аванс на два ответа, кооператив, отмена и наём",RouteChecks.Race);
        Test("Уговорить кондуктора, пережить аварию",RouteChecks.Interact);
        Test("Мороз, щиток, тёплая одежда, ремонт сети и сон",Winter.Sleep);
        Test("Энергия при разделении и слиянии, открытая дверь, монтаж радиатора",Winter.Divide);
        Test("Холодильник, резерв на продажу, порча и ремонт до срока",Winter.Food);
        Test("Очередь партий, вместимость, порча и резерв",FoodStorageChecks.FoodLots);
        Test("Пирожок в очереди, сохранение и конкурирующие команды",FoodStorageChecks.QueuedMeals);
        Test("Приоритет сна не расходует запасы еды",FoodStorageChecks.SleepBeforeFood);
        Test("Диск, питание и проверка целостности данных тепла",Winter.Persistence);
        Bedrooms();
        Console.WriteLine($"Прошло {passed} проверок");
    }

    static void Guest(int port, int actor)
    {
        using var c = new Client(port);
        int replies = 0;
        bool sent = false, won = false;
        c.Replied += r => { replies++; if (r.Accepted && !r.Duplicate) won = true; };
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 12000 && !c.Closed)
        {
            c.Pump();
            if (c.Ready && !sent)
            {
                var cmd = Cmd(Order.Eat,actor);
                c.Submit(cmd);
                c.Submit(cmd);
                sent = true;
            }
            if (replies == 2 && c.View.Stock == 0)
            {
                Console.WriteLine($"Клиент {c.Player} · житель {actor} · " + (won ? "получил яблоко" : "получил отказ"));
                return;
            }
            Thread.Sleep(3);
        }
        throw new TimeoutException(c.Error);
    }

    static void Network()
    {
        var w = New();
        using var h = new Host(w,0);
        Process Spawn(int id) => Process.Start(Environment.ProcessPath, $"guest {h.Port} {id}");
        using var one = Spawn(1);
        using var two = Spawn(2);
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 15000 && (!one.HasExited || !two.HasExited))
        {
            h.Pump(1);
            if (w.Pending == 4 || w.State.Tick > 0) w.Step();
            Thread.Sleep(3);
        }
        Check(one.HasExited && two.HasExited && one.ExitCode == 0 && two.ExitCode == 0);
        Check(w.State.Processed.Count(x => x.Accepted) == 1 && w.State.Sequence == 4 && w.State.Stock == 0);
        using var late = new Client(h.Port);
        using var wrong = new Client(h.Port,Rules.Protocol-1);
        for (int i=0;i<500 && (!late.Ready || wrong.Error == null);i++)
        {
            h.Pump(0);
            late.Pump();
            wrong.Pump();
            Thread.Sleep(2);
        }
        Check(late.Ready && late.View.Tick == w.State.Tick && late.View.Stock == w.State.Stock &&
            late.View.Walls.Count == w.State.Walls.Count && late.View.Journal.Count == w.State.Journal.Count && wrong.Error == "Версии игры не совпадают");
    }

    // A continuous populated map. Include the cold snap, expiry, path finding
    // and log pruning, excluding drawing, encoding and save validation from timings.
    static void DistrictBench()
    {
        var world=new World(Terminus.Create());
        var state=world.State;
        var samples=new double[86400];
        for(int day=0;day<8;day++)
        {
            long paths=world.Grid.Searches;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<samples.Length;i++)
            {
                long start=Stopwatch.GetTimestamp();
                world.Step();
                samples[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            long allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Saves.Validate(state);
            Check(state.District.Days==day+1 && state.People.Count==10 && !state.People.Any(p=>p.Away) &&
                state.Journal.All(f=>f.Tick>=state.Tick-86400) && world.Pending==0,"Накопление состояния за неделю");
            if(day==0) continue;
            Array.Sort(samples);
            Console.WriteLine($"Day {day} p50={samples[43200]:F4}ms p95={samples[82080]:F4}ms p99={samples[85536]:F4}ms max={samples[86399]:F3}ms paths={world.Grid.Searches-paths} journal={state.Journal.Count} receipts={state.Processed.Count} bytes={allocated} save={Wire<WorldState>.Encode(state).Length}");
        }
    }

    static void Bench()
    {
        foreach (int n in new[] { 10,50,200,1000,3000 })
        {
            // Independent, active yards. This measures throughput, not a city in one map.
            var worlds = Enumerable.Range(0,n/2).Select(i => New()).ToArray();
            foreach (var w in worlds) { w.Submit(Cmd(Order.Eat)); w.Submit(Cmd(Order.Sleep,2)); Run(w,20); }
            var ms = new double[360];
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i=0;i<ms.Length;i++)
            {
                long t = Stopwatch.GetTimestamp();
                foreach (var w in worlds) w.Step();
                ms[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            long alloc = GC.GetAllocatedBytesForCurrentThread()-before;
            Array.Sort(ms);
            Console.WriteLine($"{n} {ms[180]:F4} {ms[342]:F4} {alloc} {GC.GetTotalMemory(false)} {worlds.Sum(w=>w.Grid.Searches)} {worlds.Sum(w=>w.Pending)}");
        }
    }
}
