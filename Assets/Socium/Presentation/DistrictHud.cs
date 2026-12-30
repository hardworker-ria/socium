using System;
using System.Numerics;

namespace Socium
{
    public sealed partial class Game
    {
        const uint Sea=0x9cbeb3ff, Clay=0xa44930ff;
        int townTab;
        bool profile;
        static readonly string[] Tabs={"Зал","Запасы","Люди","Заказ","Дом"};
        static readonly Repair[][] Pages={
            new[]{Repair.Sign,Repair.Glazing,Repair.Stove,Repair.Fuel,Repair.Light,Repair.Generator},
            new[]{Repair.Salvage,Repair.SplitLogs,Repair.Posters,Repair.Escort,Repair.Tea,Repair.Kitchen}
        };
        static Orbit Street() => new Orbit { Center=new Vector3(20.7f,.89f,6.83f), Angle=.265f, Tilt=.810f, Height=14.15f };
        void Focus(Cell site)
        {
            Follow=false;
            Camera=Street();
            Camera.Center=new Vector3(site.X+.5f,.85f,site.Z+.5f);
            Camera.Height=10.4f;
        }
        void DistrictPanel()
        {
            var w=State;
            var d=w.District;
            var scene=RouteStories.Scenes[d.Chapter];
            long expires=d.Chapter+1==RouteStories.Scenes.Length?District.Departure:RouteStories.Scenes[d.Chapter+1].Time;
            double temp=d.Outdoor(w.Tick);
            foreach(var air in w.Air) if(ViewMap.SameRoom(air.Anchor,District.Hall)) { temp=air.Celsius; break; }
            Panel(13,64,318,119,Green);
            ui.Rect(24,75,47,37,Clay);
            ui.Label("27",47,77,24,White,true,true);
            ui.Label("Последний рейс",82,74,18,Ink,true);
            ui.Label(d.Settled?d.Service==Service.Running?"Рейс остался":"Рейс пропущен":"Проверка в 19:30",83,97,13,Muted);
            if(Button("К залу",253,76,67,35,false,12)) Focus(District.Hall);
            void Goal(int x,string title,bool met)
            {
                ui.Rect(x,126,8,8,met?Sea:Clay);
                ui.Label(title,x+14,121,13,met?Sea:Ink,true);
            }
            int ready=d.Settled?d.Seats:d.CountReady();
            Goal(26,"Знак",d.Board);
            Goal(99,"Свет",d.Lit);
            Goal(176,$"Пассажиры   {ready} / 4",ready>=4);
            ui.Rect(25,145,294,1,0x444949ff);
            ui.Label($"Зал  {temp:0.0} °C",26,153,14,temp<12?Orange:Sea,true);
            ui.Label(d.Fire(w.Tick)?"Дрова до "+Rules.Time(d.FireUntil):d.Heater?"Печь погасла":"Нужна печь",147,153,14,Muted);
            if(!d.Settled) ui.Rect(13,181,318*d.Elapsed(w.Tick)/District.Departure,2,Gold);

            bool ask=!d.Settled && d.Answer==-1;
            var roof=w.Roof;
            bool invite=roof.State==Reply.Open;
            bool useRoof=invite && (!ask || w.Tick>=d.Start+975);
            int next=ask || useRoof?383:321;
            float y=192;
            Panel(13,y,318,next-y-9);
            if(useRoof)
            {
                Portrait(w.Find(3),46,y+33,.87f);
                ui.Label("Сарай Михаила",80,y+10,17,Ink,true);
                ui.Label("Ответ до "+Rules.Time(roof.Last),80,y+34,13,Gold);
                ui.Wrap(w.Find(roof.To).FirstName+", крыша потечёт. Поможешь? К "+Rules.Time(roof.Due)+" надо быть у ворот.",26,y+63,291,14,Ink,2);
                if(Button("Помогу",24,y+105,145,30,true)) Send(Order.Accept);
                if(Button("Не смогу",174,y+105,145,30)) Send(Order.Decline);
                if(Button("За 80 руб.",24,y+140,145,30)) Send(Order.PaidHelp);
                if(Button("В "+Rules.Time(roof.Due+1800),174,y+140,145,30)) Send(Order.Postpone);
            }
            else if(ask)
            {
                var speaker=w.Find(scene.Speaker);
                Portrait(speaker,46,y+31,.86f);
                ui.Label(scene.Title,79,y+8,17,Ink,true);
                ui.Label(speaker.FirstName+"   /   до "+Rules.Time(d.Start+expires),80,y+31,13,Gold,true);
                ui.Wrap(scene.Speech,25,y+56,294,13,Ink,3);
                void Option(string caption,int choice)
                {
                    var error=World.ChoiceError(w,choice);
                    if(Button(caption,24,y+110+choice*34,296,30,choice==0 && error==null,13))
                    {
                        if(error!=null) Tell(error);
                        else Send(Order.Answer,index:choice);
                    }
                }
                Option(scene.Left,0);
                Option(scene.Right,1);
            }
            else
            {
                ui.Label(d.Settled?d.Dividend?"Утренние новости":"Проверка завершена":"На связи в "+Rules.Time(d.Start+expires),26,y+10,15,Gold,true);
                ui.Wrap(d.Settled && !d.Dividend && d.Elapsed(w.Tick)<18000?d.Result:d.News,26,y+35,292,13,Ink,3);
                string tip=d.Settled?d.Dividend?"Следующая смена в 16:00":d.Elapsed(w.Tick)>=18000?"Утренний рейс в 08:00":"В 21:00 мороз. Проверьте раздел «Дом».":
                    !d.Board?"Верните знак. Детали ищите в запасах.":!d.Heater?"Сложите печь. Пассажиры идут с 17:38.":
                    !d.Fire(w.Tick)?"Дров хватит на 50 игровых минут.":!d.Lit?"Проверьте фонарь и электросеть.":
                    d.Kiosk?$"Киоску нужно два стола. Сдано {w.Shop.Sold-d.StartSold}.":"Ниже 12 °C пассажиры мёрзнут.";
                if(d.Service==Service.Running && !d.Dividend)
                {
                    if(Button(d.Food.Booked?"Снять резерв   /   4 пирожка":"В больницу  ·  4 пирожка к 08:00 за 115 р.",23,y+83,298,29,d.Food.Booked,12))
                    {
                        townTab=1;
                        if(!d.Food.Booked && w.Pies<4) Tell("Испеките пирожки, затем подтвердите заказ до 08:00.");
                        else Send(Order.Pack,index:d.Food.Booked?0:1);
                    }
                }
                else ui.Label(tip,26,y+93,12,Sea,true);
            }
            y=next;
            for(int i=0;i<Tabs.Length;i++) if(Button(Tabs[i],13+64*i,y,62,32,i==townTab,12)) townTab=i;
            y+=37;
            if(townTab==4) House(y);
            else if(townTab==3)
            {
                ShopPanel(y);
                if(w.Shop.InHall)
                {
                    if(Button("Продать из зала",13,y+240,148,27,false,12)) Send(Order.Resell);
                    if(Button("Разобрать   +2 дос.",165,y+240,166,27,false,12)) Send(Order.TownWork,index:(int)Repair.Reclaim);
                }
                else if(Button("Стол в зал  /  90 руб.   +18 тепла с дороги",13,y+240,318,27,false,12)) Send(Order.Furnish);
            }
            else if(townTab==2) PassengerPanel(y);
            else JobList(y);
            if(profile)
            {
                PersonPanel(Selected);
                if(Button("×",width-51,70,30,30,true)) { profile=wardrobe=false; }
            }
            else Brigade();
        }

        double Temperature(Cell at)
        {
            foreach(var air in State.Air) if(ViewMap.SameRoom(air.Anchor,at)) return air.Celsius;
            return State.District.Outdoor(State.Tick);
        }
        void House(float y)
        {
            var w=State;
            var d=w.District;
            var circuit=d.Circuit;
            Panel(13,y,318,263);
            var t=Temperature(w.Bed);
            ui.Label($"Спальня   {t:0.0} °C",25,y+9,15,t<16?Orange:Sea,true);
            ui.Label($"Снаружи   {d.Outdoor(w.Tick)} °C",195,y+10,13,Muted);
            ui.Label((circuit.Reserve?"Резерв":"Сеть")+$"   {circuit.Used} / {circuit.Supply} Вт",25,y+35,13,Ink,true);
            ui.Label(circuit.Radiator?"Батарея греет":"Нет обогрева",202,y+35,13,circuit.Radiator?Sea:Orange,true);
            if(Button("Сначала фонарь",23,y+60,146,29,!d.HomeFirst,12)) Send(Order.PowerPriority,index:0);
            if(Button("Сначала дом",174,y+60,146,29,d.HomeFirst,12)) Send(Order.PowerPriority,index:1);
            ui.Label("Свет 320  /  Тепло 2600  /  Холод 160 Вт",26,y+96,12,circuit.Fridge?Muted:Orange);
            void RepairHome(Repair job,float top,string price,bool ready)
            {
                var spec=Tasks.Get(job);
                var worker=w.Assigned(job);
                var issue=World.JobError(w,spec);
                if(Button("",23,y+top,297,29))
                {
                    if(worker!=null) Focus(worker.Next);
                    else if(ready) Focus(job==Repair.Radiator?w.Bed:spec.Site);
                    else if(issue!=null) Tell(issue);
                    else Send(Order.TownWork,index:(int)job);
                }
                ui.Label(spec.Name,30,y+top+5,13,ready?Sea:Ink,true);
                ui.Label(worker?.FirstName??(ready?"Готово":price),220,y+top+6,12,Gold);
            }
            RepairHome(Repair.GridRepair,120,"1 деталь",d.LineFixed);
            RepairHome(Repair.Insulate,153,"3 доски",d.Insulated);
            RepairHome(Repair.Radiator,186,"К кровати",d.HeaterAt==w.Bed);
            if(Button("К спальне",23,y+222,113,30,false,13)) { Focus(w.Bed); Roof=false; }
            if(Button("Показать сеть",141,y+222,179,30,showGrid,13)) showGrid=!showGrid;
        }
        bool showGrid;
        void GridOverlay()
        {
            if(!showGrid || State.District==null || townTab!=4) return;
            var d=State.District;
            var power=d.Circuit;
            void Edge(Cell a,Cell b,bool enabled)
            {
                var start=Project(a.X+.5f,.77f,a.Z+.5f)/ui.Scale;
                var end=Project(b.X+.5f,.77f,b.Z+.5f)/ui.Scale;
                var color=enabled?Sea:Orange;
                ui.Line(start.X,start.Y,end.X,end.Y,5,Green);
                ui.Line(start.X,start.Y,end.X,end.Y,2,color);
                ui.Dot(start.X,start.Y,6,color);
                ui.Dot(end.X,end.Y,6,color);
            }
            var feeder=new Cell(26,12);
            Edge(District.Substation,feeder,power.Supply>0);
            Edge(feeder,District.Lamp,power.Street && !d.Battery);
            Edge(feeder,d.HeaterAt,power.Radiator);
            Edge(feeder,Pantry.Site,power.Fridge);
        }
        void JobList(float y)
        {
            var w=State;
            var d=w.District;
            Panel(13,y,318,263);
            ui.Label(Selected.FirstName+"   /   поручить дело",25,y+8,13,Ink,true);
            ui.Label("Детали   "+w.Spares,242,y+8,12,Gold,true);
            int row=0;
            foreach(var job in Pages[townTab])
            {
                var spec=Tasks.Get(job);
                var worker=w.Assigned(job);
                var error=World.JobError(w,spec);
                bool done=job switch { Repair.Sign=>d.Board,Repair.Glazing=>d.Sealed,Repair.Stove=>d.Heater,Repair.Light=>d.Light,
                    Repair.Generator=>d.LineFixed||d.Backup,Repair.Salvage=>d.Lots>=3,Repair.Posters=>d.Printed>=2,
                    Repair.SplitLogs=>d.WoodLoads>=4,Repair.Escort=>d.Escorted||d.Cab,_=>false };
                string detail=job switch { Repair.Salvage=>"+4 дос.  +1 дет.",Repair.SplitLogs=>"+5 дос.",Repair.Escort=>"с 18:06",
                    Repair.Tea=>w.Shop.InHall?"22 р.  +60":"22 р.  +36",Repair.Kitchen=>"20 р.  +5",Repair.Posters=>"17 р.  +1",
                    Repair.Stove=>"2 дос.  45 р.",Repair.Fuel=>"2 дос.  50 мин",_=>spec.Boards>0?"2 дос.":"1 дет." };
                float top=y+32+row++*32;
                bool click=Button("",22,top,300,29);
                ui.Label(spec.Name,30,top+5,13,worker!=null?Gold:done?Sea:error!=null?Muted:Ink,true);
                ui.Label(worker?.FirstName??(done?"Готово":detail),221,top+6,12,worker!=null?Gold:done?Sea:error!=null?Muted:Ink,worker!=null);
                if(worker?.Doing.Phase==Phase.Using) ui.Rect(22,top+27,300f*worker.Doing.Elapsed/worker.Doing.Duration,2,Gold);
                if(click)
                {
                    if(worker!=null) { PersonId=worker.Id; Focus(worker.Next); }
                    else if(done) Focus(spec.Site);
                    else if(error!=null) Tell(error);
                    else Send(Order.TownWork,index:(int)job);
                }
            }
            if(townTab==0)
            {
                if(Button("Заказать деталь   /   75 руб.",22,y+228,300,27,false,13)) Send(Order.Restock);
            }
            else
            {
                var f=d.Food;
                ui.Label($"Пирожки  {w.Pies-f.Reserve}    Отложено  {f.Reserve}    "+(w.Pies>0?$"Свежесть  {f.Freshness}%":""),25,y+225,12,Ink,true);
                ui.Label($"Холодильник   {f.Temperature:0.0} °C    "+(d.Circuit.Fridge?"Включён":"Без питания"),25,y+242,12,d.Circuit.Fridge?Sea:Orange);
            }
        }

        void PassengerPanel(float y)
        {
            var d=State.District;
            Panel(13,y,318,263);
            ui.Label("Соседи     /     доверие    "+d.Reputation,26,y+8,13,Gold,true);
            int n=0;
            foreach(var r in d.Neighbours)
            {
                var q=State.Find(r.Id);
                float top=y+31+27*n++;
                string status=q.Owner==1?"Нанят":q.Away?"В городе":r.Left?"Ушёл":d.Settled?r.Boarded && d.Elapsed(State.Tick)<District.Departure+670?"Посадка":q.At==r.Home?"Дома":"Домой":
                    r.Arrived?r.Warmth<30?"Мёрзнет":d.Ready(r)?"Едет":"Сомнения":
                    q.Doing?.Kind==Order.Commute && q.Doing.Stage==1?"В пути":r.Id==9 && !d.Escorted && !d.Cab?"Ждёт вас":Rules.Time(d.Start+r.Leaves);
                if(Button("",22,top,218,25)) { if(q.Away) Tell(q.FirstName+" вернётся утром в 08:00."); else Focus(q.At); }
                ui.Label(q.FirstName,28,top+4,13,Ink,true);
                ui.Label(status,97,top+4,12,d.Ready(r)?Sea:Muted);
                ui.Label(r.Arrived && !r.Left?r.Warmth+"%":"",188,top+4,12,r.Warmth<30?Orange:Ink);
                if(!d.Settled && !r.Left && q.Owner==2 && Button(r.Served?"Говорили":"Позвать",244,top,78,25,false,11))
                { partner=q.Id; Send(Order.Talk); }
            }
            ui.Wrap(d.Settled?"Бригада может готовить дом к ночи. Нажмите «Житель», чтобы проверить запас сил.":"Разговор вживую даёт +2 к поддержке. Для поездки нужно хотя бы 30% тепла.",26,y+224,294,12,Muted,2);
        }

        void Brigade()
        {
            float x=width-255;
            int members=0;
            foreach(var p in State.People) if(p.Owner==1) members++;
            Panel(x,64,242,86+members*51,Green);
            ui.Label("БРИГАДА",x+13,76,13,Muted,true);
            if(Button("Житель",x+142,70,89,28,false,12)) profile=true;
            float y=105;
            foreach(var p in State.People)
            {
                if(p.Owner!=1) continue;
                bool chosen=p.Id==PersonId;
                if(Button("",x+9,y,224,47,chosen))
                {
                    if(chosen) Focus(p.At);
                    else {PersonId=p.Id; wardrobe=false; Menu=Order.None;}
                }
                Portrait(p,x+35,y+23,.76f);
                ui.Label(p.FirstName,x+60,y+3,15,Ink,true);
                ui.Label(Task(p),x+60,y+25,12,chosen?Ink:Muted);
                ui.Label(p.Energy.ToString(),x+197,y+6,13,p.Energy<25?Orange:Sea,true);
                if(p.Doing?.Phase==Phase.Using) ui.Rect(x+10,y+45,223f*p.Doing.Elapsed/p.Doing.Duration,2,Gold);
                y+=51;
            }
            if(Button(Selected.Autonomous?"Прервать":"Автономия",x+9,y+3,110,32,!Selected.Autonomous,13))
                Send(Selected.Autonomous?Order.Stop:Order.Resume);
            if(Button(Follow?"Вернуться":"Следовать",x+124,y+3,109,32,Follow,13)) Track();
            if(Selected.Doing!=null || Selected.Thought!=null)
            {
                y+=53;
                Panel(x,y,242,88);
                ui.Label(Selected.FirstName+"   /   "+Selected.Job,x+12,y+7,13,Gold,true);
                ui.Wrap(Selected.Thought,x+12,y+29,218,13,Ink,3);
            }
        }
    }
}
