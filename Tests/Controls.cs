using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Socium;

internal static class Controls
{
    static void Check(bool v,string label) { if(!v) throw new Exception(label); }

    public static void Art()
    {
        var all=Geometry.Read(File.ReadAllBytes("Assets/Socium/Art/Resources/Yard.bytes"));
        var cube=all["Metre"];
        Check(cube.Points.Max(p=>p.Y)==1 && cube.Points.Min(p=>p.Y)==0,"Масштаб");
        foreach(var entry in all)
        {
            var g=entry.Value;
            Check(g.Normals.All(n=>Math.Abs(n.Length()-1)<.01),entry.Key);
            Check(g.Points.All(p=>float.IsFinite(p.Length())),entry.Key);
            Check(g.UV.All(u=>float.IsFinite(u.Length())),entry.Key);
        }
        foreach(var style in new[] {0,1})
        foreach(var outfit in new[] {0,1})
        foreach(var emotion in new[] {0,1,2,3})
        foreach(var hair in new[] {0,1,2})
        {
            using var game=new Game(Path.GetTempPath());
            game.Selected.Style=style;
            game.Selected.Outfit=outfit;
            game.Emotion=emotion;
            game.HairOverride=hair;
            game.Stage.Build(game,.05f);
            Check(game.Stage.Parts.All(p=>all.ContainsKey(p.Name)),"Отсутствует модель");
        }
    }

    public static void Input(int width,int height)
    {
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        using var g=new Game(dir);
        var ui=new Canvas { Measure=(s,h,b)=>s.Length*h*.53f };
        var size=new Vector2(width,height);
        void Draw(InputFrame f=null,float dt=0)
        {
            f??=new InputFrame();
            f.Size=size;
            g.Frame(f,ui,dt);
        }
        void Hit(Vector2 p,bool right=false) => Draw(new InputFrame { Left=!right,Right=right,Mouse=p });
        void Btn(string label)
        {
            Draw();
            var op=ui.Items.Last(x=>x.Text==label);
            Hit(new Vector2(op.X,op.Y+5)*ui.Scale);
        }
        Draw();
        var pos=g.Project(13.5f,1.31f,9.5f);
        Hit(pos);
        Check(g.PersonId==2,"Выбор Нины");
        Hit(g.Project(10.5f,1.31f,9.5f));
        Check(g.PersonId==1,"Выбор Льва");
        var apple=g.Project(10.5f,.95f,13.31f);
        Hit(apple);
        Check(g.Menu==Order.Eat,"Меню яблока");
        Btn("Съесть яблоко");
        Draw(dt:.1f);
        Check(g.Selected.Doing?.Kind==Order.Eat,"Приказ из меню");
        for (int i=0;i<70;i++) Draw(dt:.05f);
        Check(g.Selected.Doing.Phase==Phase.Using,"Использование");
        Draw(new InputFrame{Save=true});
        for (int i=0;i<73;i++) Draw(dt:.05f);
        Check(g.Selected.Satiety==60 && g.Selected.Thought.Contains("+38"),"Причина");
        Draw(new InputFrame{Load=true});
        Check(g.Selected.Doing.Phase==Phase.Using && g.State.Stock==1,"Загрузка");
        for(int i=0;i<75;i++) Draw(dt:.05f);
        Hit(g.Project(13.5f,1.31f,9.5f));
        Hit(g.Project(13.5f,.56f,14.5f),true);
        Check(g.Menu==Order.Sleep && g.PersonId==2,"ПКМ и кровать");
        Btn("Поспать");
        Draw(dt:.06f);
        Check(g.Selected.Doing.Kind==Order.Sleep,"Сон");
        Draw(new InputFrame { Pause=true });
        var before=g.State.Tick;
        Draw(new InputFrame { Mouse=new Vector2(32,32),Wheel=1 },.5f);
        Check(g.State.Tick==before && g.Camera.Height==11.6f,"UI перехватывает мышь");
        Draw(new InputFrame { Mouse=apple,Wheel=1 });
        Check(g.Camera.Height<11.6f,"Зум");
        var ground=g.Camera.Ground(apple,size);
        var screen=g.Project(ground.X,0,ground.Z);
        Check(Vector2.Distance(apple,screen)<.03f,"Проекция");
        Draw(new InputFrame { Follow=true });
        Check(g.Follow,"Фокус");
        Draw(new InputFrame { Follow=true });
        Check(!g.Follow,"Возврат");
        Draw(new InputFrame { Build=true });
        Hit(g.Project(11.5f,0,11));
        Check(g.Server.Pending==1,"Планирование стены");
        Draw(new InputFrame { Pause=true },.1f);
        Draw(dt:.1f);
        Check(g.State.DoorBlocked,"Заколотить вход");
        Btn("Демонтаж");
        Hit(g.Project(11.5f,0,11));
        Draw(dt:.1f);
        Check(!g.State.DoorBlocked,"Открыть дверь");
        File.Delete(Path.Combine(dir,"yard-1.sav"));
        Directory.Delete(dir);
    }
}
