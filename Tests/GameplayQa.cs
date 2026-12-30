using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Xml;
using Socium;

internal static class GameplayQa
{
    static void Check(bool success,string what)
    { if(!success) throw new Exception(what); }

    static bool Reaches(WorldState state,long from,long target)
    {
        while(from>0)
        {
            var fact=state.Journal.Find(f=>f.Id==from);
            if(fact==null) return false;
            if(fact.Id==target) return true;
            if(fact.Cause>=fact.Id) return false;
            from=fact.Cause;
        }
        return false;
    }

    public static void NoiseCause()
    {
        var w=new World(Yard.Shift());
        var s=w.State;
        w.Submit(new Command { Actor=1,Kind=Order.Contract });
        w.Step();
        long contractCause=s.Shop.Cause;
        Activity sleep=null;
        for(int i=0;i<2000;i++)
        {
            w.Step();
            sleep=s.Find(2).Doing;
            if(sleep?.Kind==Order.Sleep && sleep.Noise>0) break;
        }
        Check(sleep?.Kind==Order.Sleep && sleep.Noise>0 && sleep.NoiseCause>0,
            "Не записана причина шума в действии сна");
        long noise=sleep.NoiseCause;
        int source=sleep.Source;
        var heard=s.Journal.Find(x=>x.Id==noise);
        Check(heard!=null && heard.Actor==2 && heard.Tick==sleep.FirstNoise &&
            s.Journal.Any(x=>x.Id==heard.Cause && x.Actor==source) &&
            Reaches(s,noise,contractCause),"Не найти работника и исходный заказ");
        // Old XML had no NoiseCause element: deserializing must still preserve the simulation.
        var doc=new XmlDocument();
        using(var bytes=new MemoryStream(Wire<WorldState>.Encode(s))) doc.Load(bytes);
        foreach(XmlNode node in doc.GetElementsByTagName("NoiseCause").Cast<XmlNode>().ToArray())
            node.ParentNode.RemoveChild(node);
        WorldState oldState;
        using(var bytes=new MemoryStream())
        {
            doc.Save(bytes);
            oldState=Wire<WorldState>.Decode(bytes.ToArray());
        }
        Saves.Validate(oldState);
        var oldWorld=new World(oldState);
        Check(oldState.Find(2).Doing?.NoiseCause==0,"Нет значения по умолчанию для старого сейва");
        for(int i=0;i<2000 && oldState.Find(2).LastGain==0;i++) oldWorld.Step();
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sav");
        try
        {
            Saves.Save(path,s);
            w=new World(Saves.Load(path));
            s=w.State;
            Check(s.Find(2).Doing?.NoiseCause==noise,"Ссылка на шум потеряна при загрузке");
            for(int i=0;i<2000 && s.Find(2).LastGain==0;i++) w.Step();
            var resident=s.Find(2);
            var outcome=s.Journal.FindLast(x=>x.Actor==resident.Id && x.Change==resident.LastGain &&
                x.Cause==noise);
            var bond=resident.Bonds.Find(b=>b.Id==source);
            Check(oldState.Find(2).LastGain==resident.LastGain && oldState.Find(2).LastLoss==resident.LastLoss,
                "Старый сейв изменил результат сна");
            Check(resident.LastGain>0 && resident.LastLoss>0 && outcome!=null &&
                Reaches(s,outcome.Id,contractCause),"Сон не связан с источником шума");
            Check(bond!=null && resident.Upset(source,s.Tick) &&
                Reaches(s,bond.Cause,noise) && Reaches(s,bond.Cause,contractCause),
                "Обида не связана с причиной шума");
            var guest=new WorldState();
            var frame=Frame.Capture(s,2,1,-1,-1);
            Wire<Frame>.Decode(Wire<Frame>.Encode(frame)).Apply(guest);
            Check(Reaches(guest,outcome.Id,contractCause) && Reaches(guest,bond.Cause,noise),
                "Гость не видит причинную цепочку");
        }
        finally { File.Delete(path); }
    }

    public static void JournalLink()
    {
        foreach(var size in new[]{new Vector2(1366,768),new Vector2(1920,1080),new Vector2(2560,1080)})
        {
            var state=Yard.Create();
            state.Tick=40;
            state.Journal.Clear();
            for(int id=1;id<=7;id++)
                state.Journal.Add(new Fact { Id=id,Tick=id,Actor=1,
                    Text=id==1?"История QA":id==7?"Итог QA":"Промежуток QA",Cause=id==7?1:0 });
            state.LastEvent=7;
            using var g=new Game(Path.GetTempPath(),state);
            var ui=new Canvas { Measure=(s,h,b)=>s.Length*h/2 };
            var input=new InputFrame { Size=size,Journal=true };
            g.Frame(input,ui,0);
            input.Journal=false;
            Check(!ui.Items.Any(x=>x.Text=="История QA"),"Источник уже виден без перехода");
            var button=ui.Items.Single(x=>x.Text=="Причина");
            input.Mouse=new Vector2(button.X,button.Y+5)*ui.Scale;
            input.Left=true;
            g.Frame(input,ui,0);
            input.Left=false;
            g.Frame(input,ui,0);
            Check(ui.Items.Any(x=>x.Text=="История QA"),"Не перешли к причине "+size);

            // Новые факты не сдвигают выбранную причину.
            state.Journal.Add(new Fact { Id=8,Tick=40,Actor=1,Text="Новый QA" });
            state.LastEvent=8;
            g.Frame(input,ui,0);
            Check(ui.Items.Any(x=>x.Text=="История QA"),"Новый факт сдвинул причину");
            state.Journal.RemoveAt(0);
            g.Frame(input,ui,0);
            Check(ui.Items.Any(x=>x.Text=="Нет в журнале"),"Нет признака утраченной причины");
        }
    }
}
