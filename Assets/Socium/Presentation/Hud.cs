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
        const uint Green=0x203f37ff, Ink=0x213833ff, Muted=0x597168ff, Cream=0xfffaebff, White=0xffffffff,
            Mint=0xddebd9ff, Pale=0xf0edddff, Orange=0xe57c48ff, Gold=0xffcd6cff, Rust=0xac492fff;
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
            ui.Rect(x+1,y+4,w,h,0x1b2c2936,17);
            ui.Rect(x,y,w,h,color,17);
        }
        bool Button(string title,float x,float y,float w,float h,bool active=false,float size=14)
        {
            bool over = Over(x,y,w,h);
            ui.Rect(x,y,w,h,over?(active?0x376454ff:0xd9e8d4ff):(active?Green:Pale),9);
            ui.Label(title,x+w*.5f,y+h*.5f-size*.63f,size,active?Cream:Ink,true,true);
            if (!over || consumed || !keys.Left) return false;
            consumed = true;
            Sound?.Invoke("Click",UiVolume);
            return true;
        }

        void Portrait(Person p,float x,float y,float scale)
        {
            void Dot(float dx,float dy,float r,uint c) => ui.Dot(x+dx*scale,y+dy*scale,r*scale,c);
            bool specs=p.Style==1;
            uint hair=p.Hair==1?0x403143ffu:p.Hair==2?0xa35e36ffu:0x603829ffu, face=0xffc48fff;
            Dot(0,0,24,specs?0xffdda4ff:0xc2ded4ff);
            Dot(0,11,12,p.Outfit==0?0x527a9eff:0xd56e3bff);
            if(p.Hair==2) Dot(5,-16,7,hair);
            Dot(0,-5,15,hair);
            Dot(0,1,13,face);
            for (int i=-1;i<=1;i+=2)
            {
                Dot(12*i,1,3,face);
                if (specs) { Dot(i*6,1,5,Ink); Dot(i*6,1,3.8f,face); }
                Dot(i*5.7f,1,1.52f,Ink);
                Dot(i*8,-10,5.6f,hair);
            }
            Dot(-2,-12,6,hair);
            if(!specs) ui.Line(x-5*scale,y+4.4f*scale,x+5*scale,y+4.4f*scale,2.4f*scale,hair);
            ui.Line(x-3*scale,y+7*scale,x+3*scale,y+7*scale,1.5f*scale,hair);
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
            Panel(22,20,218,58,Green);
            // Roof and two windows are the yard mark.
            ui.Line(39,47,54,34,3,Gold);
            ui.Line(54,34,69,47,3,Gold);
            ui.Rect(43,46,22,15,Gold,2);
            ui.Rect(47,49,5,6,Green,1);
            ui.Rect(56,49,5,12,Green,1);
            ui.Label("SOCIUM",82,29,25,Cream,true);
            ui.Label("Солнечный двор",84,57,11,Mint);
            float top=width*.5f-246;
            Panel(top,20,492,58);
            ui.Dot(top+29,49,9,0xf3a637ff);
            for(int i=0;i<8;i++)
            {
                float a=i*.7854f;
                ui.Dot(top+29+MathF.Sin(a)*14,49+MathF.Cos(a)*14,1.55f,0xe29d3fff);
            }
            ui.Label("Ясно",top+53,39,15,Muted,true);
            ui.Rect(top+110,33,1.3f,32,0xd1d7c6ff);
            ui.Label(new[]{"Сб","Вс","Пн","Вт","Ср","Чт","Пт"}[(int)((w.Tick+28800)/86400%7)],top+128,39,15,Muted,true);
            ui.Label(Rules.Time(w.Tick),top+159,32,25,Ink,true);
            int iSpeed=0;
            foreach (int s in new[]{0,1,2,4})
            {
                float x=top+253+iSpeed++*58;
                if (Button(s==0?"II":s+"×",x,30,50,38,Speed==s,16)) SpeedTo(s);
            }
            Panel(width-313,20,291,58,Green);
            ui.Dot(width-285,49,10,Gold);
            ui.Label("Р",width-285,39,14,Ink,true,true);
            ui.Label($"{w.Funds/100} руб.",width-264,36,19,Cream,true);
            ui.Rect(width-185,33,1,32,0x6a8575ff);
            ui.Label($"Доски   {w.AvailableWood}",width-165,38,16,Cream,true);
            ui.Label(Hosting?"Хост":Connected?"Сеть":"Двор",width-74,39,14,Gold,true);

            float leftH=people?56+w.People.Count*59:50;
            Panel(22,98,218,leftH);
            ui.Label("Жители",40,112,17,Ink,true);
            ui.Label(w.People.Count.ToString(),126,114,15,Muted,true);
            if(Button(people?"−":"+",193,107,34,31)) people=!people;
            if(people)
            {
                int row=0;
                foreach(var who in w.People)
                {
                    float y=145+row++*59;
                    if(Button("",31,y,200,53,PersonId==who.Id)) { PersonId=who.Id; wardrobe=false; }
                    Portrait(who,58,y+26,.85f);
                    uint color=PersonId==who.Id?Cream:Ink;
                    ui.Label(who.Name.Split(' ')[0],86,y+6,15,color,true);
                    ui.Label(Task(who),86,y+28,12,PersonId==who.Id?Mint:Muted);
                }
            }

            float card=width-313;
            Panel(card,98,291,414);
            Portrait(p,card+41,142,1.31f);
            ui.Label(p.Name,card+83,115,19,Ink,true);
            ui.Label(p.Job+" · "+p.Age,card+84,143,15,Muted);
            ui.Rect(card+17,179,257,93,Mint,12);
            ui.Label(Task(p),card+30,189,16,Ink,true);
            ui.Wrap(p.Thought,card+30,214,228,13,Ink,3);
            var active=p.Doing;
            if(active!=null && active.Phase==Phase.Using)
                ui.Rect(card+24,266,242f*active.Elapsed/active.Duration,4,0x488869ff,2);
            void Stat(string label,int value,int index)
            {
                float x=card+20,y=286+index*29;
                ui.Label(label,x,y,14,Muted);
                ui.Rect(x+100,y+6,112,8,Pale,4);
                ui.Rect(x+100,y+6,1.12f*value,8,value<31?Orange:0x599a71ff,4);
                ui.Label(value.ToString(),x+222,y-1,15,value<31?Rust:Ink,true);
            }
            Stat("Сытость",p.Satiety,0);
            Stat("Силы",p.Energy,1);
            Stat("Комфорт",p.Comfort,2);
            Stat("Общение",p.Social,3);
            if(Button(p.Autonomous?"Прервать":"Автономия",card+16,411,126,37,true))
                Send(p.Autonomous?Order.Stop:Order.Resume);
            if(Button(Follow?"Вернуться":"Следовать",card+149,411,126,37,Follow)) Track();
            if(Button("Одежда",card+16,457,126,37,wardrobe)) wardrobe=!wardrobe;
            if(Button("История",card+149,457,126,37,journal)) { journal=!journal; history=0; }

            if (wardrobe)
            {
                Panel(card,522,291,98);
                ui.Label(p.Outfit==0?"Рабочая куртка":"Тёплый свитер",card+20,535,16,Ink,true);
                if(Button("Сменить комплект",card+16,569,259,36,true)) Send(Order.Outfit);
            }
            else if(p.Queue.Count>0)
            {
                Panel(card,522,291,88);
                ui.Label("Затем · "+Rules.Label(p.Queue[0].Kind),card+15,534,14,Ink,true);
                if(Button("Убрать",card+16,563,91,33)) Send(Order.Drop);
                if(p.Queue.Count>1 && Button("Последнее вперёд",card+113,563,162,33))
                    Send(Order.Promote,index:p.Queue.Count-1);
            }

            var r=w.Roof;
            if(r.State==Reply.Open)
            {
                float y=113+leftH;
                Panel(22,y,291,193);
                ui.Label("Крыша в субботу",39,y+15,18,Ink,true);
                ui.Wrap(w.Find(r.To).Name+", поможешь мне с крышей в "+Rules.Time(r.Due)+"?",39,y+49,248,15,Ink);
                ui.Label("Решение через "+(r.Last-w.Tick)+" сек.",39,y+98,14,Rust,true);
                if(Button("Помогу",36,y+132,119,42,true)) Send(Order.Accept);
                if(Button("Не смогу",162,y+132,136,42)) Send(Order.Decline);
            }
            else if(r.State!=Reply.Upcoming)
            {
                float y=113+leftH;
                Panel(22,y,250,116);
                ui.Label("Михаил  ·  доверие "+r.Trust,39,y+14,15,Ink,true);
                ui.Wrap(r.Outcome,39,y+42,216,14,Muted,3);
            }

            float bar=width*.5f-365, by=height-78;
            Panel(bar,by,730,58);
            if(Button("Строить",bar+9,by+9,114,40,Tool!=Order.None)) Tool=Tool==Order.None?Order.Build:Order.None;
            if(Button(Roof?"Снять крышу":"Крыша",bar+130,by+9,119,40,Roof)) Roof=!Roof;
            if(Button("Журнал",bar+256,by+9,105,40,journal)) { journal=!journal; history=0; }
            if(Button("Сохранения",bar+368,by+9,131,40,files)) { files=!files; network=false; }
            if(Button("Кооператив",bar+506,by+9,127,40,network)) { network=!network; files=false; }
            if(Button("Домой",bar+640,by+9,80,40)) { Follow=false; Camera=new Orbit(); }
            if(Button("Новая игра",22,by+7,155,44)) BeginDraft();
            if(Button("Звук",width-137,by+7,115,44,audioPanel)) audioPanel=!audioPanel;
            if(audioPanel) SoundPanel();
            if (Tool!=Order.None)
            {
                Panel(bar,by-108,730,97);
                if(Button("Стена · 1 м",bar+12,by-97,145,35,Tool==Order.Build)) Tool=Order.Build;
                if(Button("Демонтаж",bar+164,by-97,135,35,Tool==Order.Remove)) Tool=Order.Remove;
                if(Button("Перенос кровати",bar+306,by-97,175,35,Tool==Order.MoveBed)) Tool=Order.MoveBed;
                if(w.Training)
                {
                    if(Button("Мгновенно · "+(instant?"вкл":"выкл"),bar+488,by-97,230,35,instant)) instant=!instant;
                }
                else ui.Label("Строит "+p.Name,bar+496,by-89,15,Ink,true);
                string hint=Tool==Order.Build?(HoverEdge.Equals(Rules.Door)?"Закроет выход! ":"")+"1 доска · 15 руб.":Tool==Order.Remove?"Вернётся 1 доска":"1 × 2 м · подход слева";
                ui.Label((PreviewError??hint)+"    /    ПКМ для выхода",bar+20,by-48,15,PreviewError!=null?Rust:Ink,true);
            }
            else if (!files && !network && !journal && Menu==Order.None)
            {
                string help=Follow?"F   Вернуться к участку":Speed==0?"Пауза   ·   Пробел продолжит игру":
                    "ЛКМ   Выбрать     /     ПКМ   Приказ     /     Shift   В очередь";
                ui.Rect(width*.5f-237,by-41,474,32,0x1b392fcf,12);
                ui.Label(help,width*.5f,by-34,13,Cream,true,true);
            }
            if(journal) LogPanel();
            if(files || network) SessionPanel();
            if(Menu!=Order.None)
            {
                var m=menuAt/ui.Scale;
                float x=Math.Clamp(m.X,18,width-258), y=Math.Clamp(m.Y,85,height-193);
                Panel(x,y,236,96);
                ui.Label(Menu==Order.Eat?"Яблоко на столе":Menu==Order.Buy?"Тарелка пуста":Menu==Order.Sleep?"Кровать":p.Name,x+16,y+11,16,Ink,true);
                string action=Menu==Order.Buy?"Яблоко · "+(p.FoodPrice/100)+" руб.":Rules.Label(Menu);
                if(Button(action,x+11,y+44,214,40,true)) Send(Menu,keys.Shift);
            }
            if(messageTime>0 || Timer.Debt>=2)
            {
                string s=messageTime>0?Message:"Замедление · долг "+(int)Timer.Debt+" тиков";
                ui.Rect(width*.5f-263,91,526,51,Green,12);
                ui.Wrap(s,width*.5f-244,99,493,14,Cream);
            }
        }

        string Task(Person p)
        {
            var a=p.Doing;
            if (a==null) return !p.Autonomous?"Ждёт приказа":p.Satiety<=30?"Хочет есть":p.Energy<=25?"Хочет спать":"Отдыхает";
            if (a.Phase==Phase.Waiting) return "Ждёт прохода";
            if (a.Kind==Order.Haul) return "За доской";
            if (a.Kind==Order.Work) return a.Phase==Phase.Using?"Строит стену":"Несёт доску";
            if (a.Phase==Phase.Walking) return a.Kind==Order.Eat?"Идёт за яблоком":a.Kind==Order.Sleep?"Идёт спать":a.Kind==Order.Help?"Идёт к соседу":"В пути";
            return a.Kind==Order.Sleep?"Спит":a.Kind==Order.Help?"Чинит крышу":a.Kind==Order.Eat?"Ест яблоко":"На месте";
        }
        void LogPanel()
        {
            float x=width*.5f-241, y=height*.5f-235;
            Panel(x,y,482,470);
            ui.Label("Журнал двора",x+22,y+17,22,Ink,true);
            if(Button("×",x+422,y+14,43,35)) journal=false;
            var events=State.Journal;
            if(events.Count==0) ui.Label("Здесь появятся первые решения жителей.",x+23,y+83,15,Muted);
            for (int j=0;j<5;j++)
            {
                int i=events.Count-1-j-history;
                if(i<0) break;
                var e=events[i];
                float row=y+63+j*68;
                ui.Rect(x+22,row,438,1,0xd3dccdff);
                ui.Label(Rules.Time(e.Tick)+"   "+(State.Find(e.Actor)?.Name??"Двор"),x+22,row+6,13,Muted,true);
                ui.Wrap(e.Text,x+22,row+25,431,14,Ink);
            }
            if(Button("Раньше",x+20,y+414,112,36) && history+5<events.Count) history+=5;
            if(Button("Позже",x+142,y+414,112,36)) history=Math.Max(0,history-5);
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
