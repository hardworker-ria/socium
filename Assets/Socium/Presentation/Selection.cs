using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class Game
    {
        bool picking;
        int previousSpeed, draftSeed=4207;
        string digits;
        List<Person> pool;
        readonly List<int> picked=new List<int>();
        void BeginDraft()
        {
            if (client!=null || host!=null) { Tell("Для новой игры закройте сетевой сеанс"); return; }
            previousSpeed=Timer.Speed;
            Timer.Speed=0;
            picking=true;
            Menu=Tool=Order.None;
            network=files=journal=wardrobe=false;
            Prepare(draftSeed);
        }
        void Prepare(int seed)
        {
            draftSeed=seed;
            digits=seed.ToString();
            pool=Roster.Candidates(seed);
            picked.Clear();
        }
        void Draft()
        {
            uiHover=true;
            float x=width*.5f-526, y=height*.5f-320;
            ui.Rect(0,0,width,height,0x112922a8);
            Panel(x,y,1052,640);
            ui.Label("С кем начнём?",x+28,y+20,26,Ink,true);
            ui.Label("Выберите троих. Первый получит просьбу Михаила.",x+30,y+62,15,Muted);
            ui.Label("Код мира",x+615,y+34,15,Muted,true);
            ui.Rect(x+707,y+23,128,40,Pale,9);
            ui.Label(digits.Length>0?digits:"0",x+718,y+32,16,Ink,true);
            if(Button("Другой состав",x+848,y+23,173,40,true)) Prepare((int)(((long)draftSeed*48271+29)%100000000));
            string changed=digits;
            if(keys.Backspace && changed.Length>0) changed=changed.Substring(0,changed.Length-1);
            if(keys.Digit>=0 && changed.Length<8) changed+=keys.Digit.ToString();
            if(changed!=digits)
            {
                Prepare(changed==""?0:int.Parse(changed));
                digits=changed;
            }
            for(int i=0;i<8;i++)
            {
                var p=pool[i];
                float xx=x+25+i%4*253, yy=y+100+i/4*207;
                int index=picked.IndexOf(p.Id);
                bool on=index>=0;
                if(Button("",xx,yy,242,196,on))
                {
                    if(on) picked.Remove(p.Id);
                    else if(picked.Count<3) picked.Add(p.Id);
                }
                var color=on?Gold:Ink;
                Portrait(p,xx+37,yy+40,1.14f);
                ui.Label(p.Name,xx+72,yy+17,15,color,true);
                ui.Label(p.Job+" · "+p.Age,xx+72,yy+42,13,on?Ink:Muted);
                ui.Rect(xx+13,yy+81,215,1,on?Muted:0xc9d2c4ff);
                ui.Wrap(Roster.Advantage(p),xx+16,yy+96,208,14,color);
                ui.Label(Roster.Trait(p)+" "+p.Empathy,xx+16,yy+153,14,on?Gold:Muted,true);
                if(on) { ui.Dot(xx+216,yy+164,14,Gold); ui.Label((index+1).ToString(),xx+216,yy+154,14,Green,true,true); }
            }
            ui.Label("В группе  "+picked.Count+" / 3",x+27,y+532,18,Ink,true);
            ui.Label("Новая игра заменит текущий двор в памяти.",x+27,y+571,14,Muted);
            ui.Label("Код меняется цифрами и клавишей Backspace.",x+27,y+594,13,Muted);
            if(Button("Рейс № 27",x+347,y+529,155,43))
            { picking=false; Local(Terminus.Create()); Roof=false; }
            if(Button("Назад",x+519,y+529,145,43) || keys.Escape)
            { picking=false; Timer.Speed=previousSpeed; }
            if(Button("Двор · двое",x+675,y+529,149,43))
            { picking=false; Local(Yard.Create()); Camera=new Orbit(); Roof=false; }
            if(Button("Начать втроём",x+835,y+529,187,43,picked.Count==3) && picked.Count==3)
            { picking=false; Local(State.District==null?Roster.Create(draftSeed,picked):Terminus.Create(draftSeed,picked)); Roof=false; }
        }
    }
}
