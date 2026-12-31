using System;
using System.Collections.Generic;
using System.Numerics;

namespace Socium
{
    // One retained command buffer shared by both renderers. Coordinates are logical pixels.
    public sealed class Canvas
    {
        public struct Op
        {
            public float X,Y,W,H,R;
            public uint Color;
            public int Face;
            public string Text;
            public bool Bold,Center,Line;
        }
        public List<Op> Items = new List<Op>(420);
        public float Scale;
        public Func<string,float,bool,float> Measure;
        public void Rect(float x,float y,float w,float h,uint color,float radius=0)
        {
            if (w>0 && h>0) Items.Add(new Op{X=x,Y=y,W=w,H=h,Color=color,R=radius});
        }
        public void Dot(float x,float y,float r,uint c) => Rect(x-r,y-r,2*r,2*r,c,r);
        public void Line(float x,float y,float x2,float y2,float width,uint color) =>
            Items.Add(new Op {X=x,Y=y,W=x2,H=y2,R=width,Color=color,Line=true});
        public void Label(string s,float x,float y,float size,uint color,bool bold=false,bool center=false)
        {
            if (!string.IsNullOrEmpty(s)) Items.Add(new Op { Text=s,X=x,Y=y,R=size,Color=color,Bold=bold,Center=center });
        }
        public void Wrap(string s,float x,float y,float max,float size,uint color,int rows=2)
        {
            if (string.IsNullOrEmpty(s)) return;
            string line="";
            foreach (var word in s.Split(' '))
            {
                string next = line.Length==0?word:line+" "+word;
                if (Measure(next,size,false)>max && line.Length>0)
                {
                    if (--rows==0) { Label(line+"…",x,y,size,color); return; }
                    Label(line,x,y,size,color);
                    y+=size+4;
                    line=word;
                }
                else line=next;
            }
            Label(line,x,y,size,color);
        }
    }

    public sealed partial class Game
    {
        const uint Green=0x14191cfa, Ink=0xf0ebdfff, Muted=0xb7bdbaff, Cream=0x202629f7, White=0xffffffff,
            Mint=0x39464aff, Pale=0x333a3dff, Orange=0xf7a06fff, Gold=0xe4be77ff, Rust=0xffaa83ff;
        Canvas ui;
        Vector2 cursor;
        InputFrame keys;
        float width,height;
        bool Over(float x,float y,float w,float h)
        {
            bool yes=cursor.X>=x && cursor.Y>=y && cursor.X<x+w && cursor.Y<y+h;
            uiHover |= yes;
            return yes;
        }
        void Panel(float x,float y,float w,float h,uint color=Cream)
        {
            Over(x,y,w,h);
            ui.Rect(x+2,y+3,w,h,0x0e111456,2);
            ui.Rect(x,y,w,h,color,2);
            ui.Rect(x,y,w,1,0x626969c4);
        }
        bool Button(string title,float x,float y,float w,float h,bool active=false,float size=14)
        {
            bool over = Over(x,y,w,h);
            ui.Rect(x,y,w,h,over?0x535b5eff:(active?0x485254ff:Pale),2);
            if(active) ui.Rect(x,y,3,h,Gold);
            ui.Label(title,x+w*.5f,y+h*.5f-size*.65f,size,active?Gold:Ink,true,true);
            if (!over || consumed || !keys.Left) return false;
            consumed = true;
            Sound?.Invoke("Click",UiVolume);
            return true;
        }

        void Portrait(Person p,float x,float y,float scale)
        {
            int mood=p.Doing?.Phase==Phase.Waiting?2:p.Energy<25?3:p.Doing?.Kind==Order.Talk?1:0;
            float size=50*scale;
            ui.Rect(x-size*.5f,y-size*.5f,size,size,p.Outfit==0?0x46525affu:0x594941ffu);
            ui.Items.Add(new Canvas.Op { X=x-size*.5f,Y=y-size*.5f,W=size,H=size,Color=White,
                Face=1+p.Hair*16+p.Outfit*8+p.Style*4+mood });
        }

        void Hud(InputFrame input, Canvas canvas)
        {
            ui=canvas;
            keys=input;
            ui.Items.Clear();
            ui.Scale=Math.Clamp(Math.Min(viewport.X/1330f,viewport.Y/755f),.48f,1.6f);
            cursor=input.Mouse/ui.Scale;
            width=viewport.X/ui.Scale;
            height=viewport.Y/ui.Scale;
            if (picking) { Draft(); return; }
            var w=State;
            var p=Selected;
            if (p==null) return;
            GridOverlay();
            Nameplates();
            Panel(0,0,width,51,Green);
            ui.Rect(0,50,width,1,0x69716aff);
            ui.Label("SOCIUM",19,12,19,Ink,true);
            ui.Rect(117,13,1,25,0x54605fff);
            ui.Label(w.District!=null?"ПОСЁЛОК":w.Shop!=null?"МАСТЕРСКАЯ":"ДВОР",133,17,13,Muted,true);
            var day=new[]{"Сб","Вс","Пн","Вт","Ср","Чт","Пт"}[(int)((w.Tick+28800)/86400%7)];
            float top=width*.5f-210;
            bool evening=Rules.Daylight(w.Tick)<.41f;
            ui.Label(w.District?.Rain(w.Tick)==true?"Ливень":evening?"Ночь":"Ясно",top,16,14,Muted);
            if(w.Shop!=null && host==null && client==null &&
                Button(Waiting?"Стоп":w.District!=null?!w.District.Settled?"До события":w.District.Dividend?"До 16:00":w.District.Elapsed(w.Tick)<18000?"До 21:00":"До 08:00":ToNight?"До 21:00":"До 08:00",267,8,113,34,Waiting,14))
                WaitUntilChange();
            ui.Label(day,top+69,16,14,Muted,true);
            ui.Label(Rules.Time(w.Tick),top+102,9,23,Ink,true);
            int iSpeed=0;
            foreach(int rate in new[]{0,1,2,4})
                if(Button(rate==0?"II":rate+"×",top+195+iSpeed++*49,8,45,34,Speed==rate,15)) SpeedTo(rate);
            ui.Label("КАССА",width-373,18,11,Muted,true);
            ui.Label($"{w.Funds/100} руб.",width-319,13,17,Gold,true);
            ui.Label("ДОСКИ",width-209,18,11,Muted,true);
            ui.Label(w.AvailableWood.ToString(),width-152,13,17,Ink,true);
            ui.Label(Hosting?"Хост":Connected?"В сети":"Локально",width-99,16,14,Muted);
            float bottom=height-58;
            if(w.District!=null) DistrictPanel();
            else ClassicPanel(p,w);
            Panel(0,bottom,width,58,Green);
            float bar=width*.5f-387,by=bottom+9;
            if(Button("Строить",bar,by,102,40,Tool!=Order.None)) SetTool(Tool==Order.None ? Order.Build : Order.None);
            if(Button(Roof?"Снять крышу":"Крыша",bar+107,by,116,40,Roof)) Roof=!Roof;
            if(Button("Журнал",bar+228,by,96,40,journal)) { journal=!journal; history=0; historyCause=0; }
            if(Button("Сохранения",bar+329,by,122,40,files)) { files=!files; network=false; }
            if(Button("Кооператив",bar+456,by,122,40,network)) { network=!network; files=false; }
            if(Button("Домой",bar+583,by,90,40)) { Follow=false; Camera=w.District==null?new Orbit():Street(); }
            if(w.Shop!=null && Button("Шум",bar+678,by,96,40,acoustics)) { Roof=false; acoustics=!acoustics; }
            if(Button("Новая игра",13,by,138,40)) BeginDraft();
            if(Button("Звук",width-125,by,112,40,audioPanel)) audioPanel=!audioPanel;
            if(audioPanel) SoundPanel();
            if(Tool!=Order.None) ConstructionPanel(bar,bottom);
            else if(!files && !network && !journal && Menu==Order.None)
            {
                string help=Follow?"F   Вернуться к участку":Speed==0?"Пауза   ·   Пробел продолжит игру":MarkRooms?
                    "Охра   Зона пилы     /     Синий   За стеной":"ЛКМ   Выбрать     /     ПКМ   Приказ или разговор     /     Shift   В очередь";
                ui.Rect(width*.5f-267,bottom-34,534,28,0x101414d9);
                ui.Label(help,width*.5f,bottom-29,13,Ink,true,true);
            }
            if(journal) LogPanel();
            if(files || network) SessionPanel();
            if(Menu==Order.TownWork)
            {
                var job=Tasks.Get(pickedRepair);
                string issue=World.JobError(w,job);
                var m=menuAt/ui.Scale;
                float x=Math.Clamp(m.X,18,width-264),y=Math.Clamp(m.Y,85,height-195);
                Panel(x,y,246,112);
                ui.Label(job.Name,x+12,y+9,15,Gold,true);
                ui.Wrap(issue??$"Доски {job.Boards}    Детали {job.Parts}    {job.Fee/100} руб.",x+12,y+35,222,12,Ink);
                if(Button(issue==null?"Поручить · "+p.FirstName:"Закрыть",x+10,y+69,226,33,true,13))
                {
                    if(issue==null) Send(Order.TownWork,index:(int)pickedRepair);
                    Menu=Order.None;
                }
            }
            else if(Menu==Order.Talk && w.Find(partner)!=null)
            {
                var other=w.Find(partner);
                var m=menuAt/ui.Scale;
                bool hurt=other.Upset(p.Id,w.Tick);
                float x=Math.Clamp(m.X,18,width-283),y=Math.Clamp(m.Y,85,height-233);
                Panel(x,y,262,hurt?153:125);
                ui.Label(other.Name,x+14,y+11,16,Ink,true);
                ui.Label($"Доверие к вам   {other.Trust(p.Id)}  /  100",x+14,y+40,13,Muted);
                if(hurt) ui.Label("Мешала пила. Беречь сон?",x+14,y+65,13,Orange);
                if(Button(hurt?"Извиниться и не шуметь":"Поддержать",x+11,y+(hurt?97:72),240,40,true))
                    Send(hurt?Order.Apologize:Order.Talk);
            }
            else if(Menu==Order.Sleep && menuBed>0) BedMenu(p);
            else if(Menu!=Order.None)
            {
                var m=menuAt/ui.Scale;
                float x=Math.Clamp(m.X,18,width-258), y=Math.Clamp(m.Y,85,height-193);
                Panel(x,y,236,96);
                ui.Label(Menu==Order.ServePie?"Холодильник":Menu==Order.Eat?(w.District?.Food.OnPlate==true?"Пирожок на столе":"Яблоко на столе"):Menu==Order.Buy?"Тарелка пуста":Menu==Order.Sleep?"Кровать":Menu==Order.PickFruit?"Яблоня":Menu==Order.Timber?"Склад":Menu==Order.Assign || Menu==Order.Contract?"Верстак":p.Name,x+16,y+11,16,Ink,true);
                string action=Menu==Order.ServePie || Menu==Order.Eat && w.District?.Food.OnPlate==true?"Съесть пирожок":Menu==Order.Buy?"Яблоко · "+(p.FoodPrice/100)+" руб.":Menu==Order.Contract?"Взять заказ":Menu==Order.Assign?"Назначить на этап":Menu==Order.Timber?"6 досок · 96 руб.":Rules.Label(Menu);
                if(Button(action,x+11,y+44,214,40,true)) Send(Menu,keys.Shift);
            }
            if(messageTime>0 || Timer.Debt>=2)
            {
                string s=messageTime>0?Message:"Замедление · долг "+(int)Timer.Debt+" тиков";
                ui.Rect(width*.5f-263,91,526,51,Green,2);
                ui.Wrap(s,width*.5f-244,99,493,14,Ink);
            }
        }

        void ClassicPanel(Person p,WorldState w)
        {
            float listH=people?45+w.People.Count*48:42;
            Panel(13,64,253,listH);
            ui.Label("ЖИЛЬЦЫ    "+w.People.Count,27,76,13,Muted,true);
            if(Button(people?"−":"+",226,71,30,27)) people=!people;
            if(people)
            {
                int row=0;
                foreach(var who in w.People)
                {
                    float y=102+row++*48;
                    bool on=PersonId==who.Id;
                    if(Button("",20,y,239,45,on)) { PersonId=who.Id; wardrobe=false; Menu=Order.None; }
                    Portrait(who,44,y+22,.73f);
                    ui.Label(who.FirstName,70,y+4,15,Ink,true);
                    ui.Label(Task(who),70,y+24,12,on?Ink:Muted);
                    ui.Label(who.Energy.ToString(),224,y+10,14,who.Energy<=25?Orange:Muted,true);
                    ui.Rect(217,y+32,31,3,Green);
                    ui.Rect(217,y+32,.31f*who.Energy,3,who.Energy<=25?Orange:Gold);
                }
            }
            float next=74+listH;
            if(w.Shop!=null) next=ShopPanel(next);
            var r=w.Roof;
            if(r.State==Reply.Open)
            {
                Panel(13,next,253,179);
                ui.Label("Михаил   /   "+Rules.Time(r.Due),27,next+10,15,Gold,true);
                ui.Wrap(w.Find(r.To).FirstName+", поможешь мне с крышей?",27,next+35,222,14,Ink);
                ui.Label("Ответ до "+Rules.Time(r.Last),27,next+78,13,Muted);
                if(Button("Помогу",23,next+101,110,33,true)) Send(Order.Accept);
                if(Button("Не смогу",139,next+101,116,33)) Send(Order.Decline);
                if(Button("За 80 руб.",23,next+139,110,30,false,13)) Send(Order.PaidHelp);
                if(Button("В "+Rules.Time(r.Due+1800),139,next+139,116,30,false,13)) Send(Order.Postpone);
            }
            else if(r.State!=Reply.Upcoming)
            {
                Panel(13,next,253,113);
                ui.Label("Михаил  ·  доверие "+r.Trust,27,next+11,15,Ink,true);
                ui.Wrap(r.Outcome,27,next+39,224,13,Muted,4);
            }
            PersonPanel(p);
        }
        string Task(Person p)
        {
            var a=p.Doing;
            if (a==null) return !p.Autonomous?"Ждёт приказа":p.Satiety<=30?"Хочет есть":p.Energy<=25?"Хочет спать":"Отдыхает";
            if (a.Phase==Phase.Waiting) return "Ждёт прохода";
            if(a.Kind==Order.TownWork) return a.Stage==0?"За материалами":a.Why;
            if(a.Kind==Order.Commute) return a.Stage==1?"Идёт на остановку":"В пути";
            if(a.Kind==Order.PickFruit) return "В сад за яблоком";
            if(a.Kind==Order.Break) return a.Phase==Phase.Using?"На перерыве":"Идёт отдыхать";
            if (a.Kind==Order.Talk) return a.Phase==Phase.Using?"Разговаривает":"Идёт поговорить";
            if(a.Kind==Order.Production)
            {
                if(a.Phase==Phase.Walking) return State.Shop.Step switch {
                    JobStep.Supply=>"Несёт доски", JobStep.PickUp=>"Идёт за досками",
                    JobStep.Load=>"Идёт за столом", JobStep.Deliver=>"Несёт стол", JobStep.Dismantle=>"Идёт разобрать стол", _=>"Идёт к верстаку" };
                return State.Shop.Step==JobStep.Saw ?
                    State.Shop.Quiet && State.People.Exists(q=>q.Doing?.Kind==Order.Sleep)?"Ждёт тишины":"Собирает стол" : State.Shop.Task;
            }
            if(a.BedWork) return a.Stage==0?"За досками":a.Kind==Order.DismantleBed?"Разбирает кровать":
                a.Phase==Phase.Using?"Собирает кровать":"Несёт доски";
            if (a.Kind==Order.Haul) return "За доской";
            if(a.Covering) return a.Phase==Phase.Using?"Кроет крышу":"Несёт настил";
            if (a.Kind==Order.Work) return a.Phase==Phase.Using?"Строит стену":"Несёт доску";
            if (a.Phase==Phase.Walking) return a.Kind==Order.Eat?State.District?.Food.OnPlate==true?"За пирожком":"Идёт за яблоком":a.Kind==Order.Sleep?"Идёт спать":a.Kind==Order.Help?"Идёт к соседу":"В пути";
            return a.Kind==Order.Sleep?"Спит":a.Kind==Order.Help?"Чинит крышу":a.Kind==Order.Eat?State.District?.Food.OnPlate==true?"Ест пирожок":"Ест яблоко":"На месте";
        }
        void LogPanel()
        {
            float x=width*.5f-241, y=height*.5f-235;
            Panel(x,y,482,470);
            ui.Label("Журнал двора",x+22,y+17,22,Ink,true);
            if(Button("×",x+422,y+14,43,35)) journal=false;
            var events=State.Journal;
            if(historyCause!=0)
            {
                int focus=events.FindIndex(e=>e.Id==historyCause);
                if(focus>=0) history=events.Count-1-focus;
                else { historyCause=0; history=0; }
            }
            history=Math.Clamp(history,0,Math.Max(0,events.Count-1));
            if(events.Count==0) ui.Label("Здесь появятся первые решения жителей.",x+23,y+83,15,Muted);
            for (int j=0;j<5;j++)
            {
                int i=events.Count-1-j-history;
                if(i<0) break;
                var e=events[i];
                float row=y+63+j*68;
                if(e.Id==historyCause)
                {
                    ui.Rect(x+19,row+1,444,67,0x39464aff);
                    ui.Rect(x+19,row+1,3,67,Gold);
                }
                ui.Rect(x+22,row,438,1,0x495053ff);
                ui.Label(Rules.Time(e.Tick)+"   "+(State.Find(e.Actor)?.Name??"Двор"),x+22,row+6,13,Muted,true);
                if(e.Cause!=0)
                {
                    int cause=events.FindIndex(f=>f.Id==e.Cause && f.Id<e.Id);
                    if(cause>=0)
                    {
                        if(Button("Причина",x+342,row+3,118,22,false,12))
                        {
                            historyCause=e.Cause;
                            history=events.Count-1-cause;
                            return;
                        }
                    }
                    else ui.Label("Нет в журнале",x+401,row+7,11,Muted,false,true);
                }
                ui.Wrap(e.Text,x+22,row+27,431,14,Ink);
            }
            if(Button("Раньше",x+20,y+414,112,36) && history+5<events.Count)
            { historyCause=0; history+=5; }
            if(Button("Позже",x+142,y+414,112,36))
            { historyCause=0; history=Math.Max(0,history-5); }
        }
        void SessionPanel()
        {
            float x=width*.5f-223, y=height*.5f-137;
            Panel(x,y,446,274);
            if(Button("×",x+385,y+12,44,36)) { files=network=false; return; }
            if(network)
            {
                ui.Label("Общий двор",x+22,y+20,21,Ink,true);
                ui.Wrap(Hosting?"Хост открыт. Подключено гостей — "+host.Count:Connected?"Вы в гостях. Участок, деньги и жители общие.":"Запустите вторую копию на том же компьютере и выберите подключение.",x+22,y+66,387,16,Ink,3);
                ui.Label("127.0.0.1  ·  TCP "+Host.DefaultPort,x+22,y+151,14,Muted);
                if (client!=null || host!=null)
                { if(Button("Завершить сеанс",x+22,y+201,402,48,true)) Dispose(); }
                else
                {
                    if(Button("Открыть двор",x+22,y+200,194,49,true)) StartHost();
                    if(Button("Подключиться",x+225,y+200,199,49)) Join();
                }
            }
            else
            {
                ui.Label("Сохранения",x+22,y+20,21,Ink,true);
                for (int i=0;i<6;i++)
                    if(Button((i<3?"Слот ":"Авто ")+(i%3+1),x+22+i%3*137,y+67+i/3*48,128,40,i==slot))
                    { slot=i; backup=false; }
                if(backup && Button("Загрузить резервную копию",x+22,y+161,403,33)) Load(true);
                if(slot<3 && Button("Сохранить",x+22,y+201,194,48,true)) Save();
                if(Button("Загрузить",x+225,y+201,199,48)) Load();
            }
        }
    }
}
