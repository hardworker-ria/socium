using System.Collections.Generic;
namespace Socium
{
    public static class Terminus
    {
        public static WorldState Create(int seed=4207,IList<int> chosen=null)
        {
            var w=chosen==null?Yard.Shift(seed):Roster.Create(seed,chosen);
            var d=w.District=new District();
            w.Tick=d.Start;
            w.Planks=7;
            w.Balance=chosen==null?24000:w.Balance-20000;
            w.People[1].Energy=49;
            w.People[1].Thought="Если зажечь фонарь, водитель увидит нас даже в ливень.";
            w.People[0].Thought="В грузовом дворе полно старых ящиков. Сниму петли, доски пойдут на печь.";
            w.People[2].Thought="За рейс надо бороться. Как люди без него доберутся до ночной смены?";
            w.People[0].At=w.People[0].Next=new Cell(18,9);
            w.People[1].At=w.People[1].Next=new Cell(20,6);
            w.People[2].At=w.People[2].Next=new Cell(15,8);
            foreach(var p in w.People) { p.DecideAt=w.Tick+100; p.NextBreak=w.Tick+500; p.ChangedAt=w.Tick; }
            w.Roof=new Invitation { To=w.People[0].Id,Opens=w.Tick+520,Last=w.Tick+1400,Due=w.Tick+1650,Until=w.Tick+2520 };
            for(int x=20;x<=25;x++)
            {
                if(x==22) w.Doors.Add(new Edge(new Cell(x,8)));
                else w.Walls.Add(new Edge(new Cell(x,8)));
                w.Walls.Add(new Edge(new Cell(x,12)));
                for(int z=8;z<=11;z++) w.Cover.Add(new Cell(x,z));
            }
            for(int z=8;z<=11;z++)
            {
                var left=new Edge(new Cell(20,z),true);
                if(z==9) w.Doors.Add(left);
                else w.Walls.Add(left);
                w.Walls.Add(new Edge(new Cell(26,z),true));
            }
            void Add(int id,string name,string role,int age,int style,int hair,int skill,Cell home,int t,int support,string thought)
            {
                w.People.Add(new Person { Id=id, Owner=2, Name=name, Job=role, Age=age, Style=style, Hair=hair,
                    At=home,Next=home,Satiety=73,Energy=74,Skill=skill,Outfit=id%2,Thought=thought,
                    ChangedAt=w.Tick,DecideAt=w.Tick+50*id });
                d.Neighbours.Add(new Passenger { Id=id,Home=home,Leaves=t,Seat=d.Neighbours.Count,Support=support });
            }
            Add(5,"Вера Рябова","Кондуктор",52,1,1,3,new Cell(23,6),5900,2,"Не снимайте табличку. Ещё успеем.");
            Add(3,"Михаил Котов","Кровельщик",43,0,1,2,new Cell(9,21),7300,0,"Сначала крышу надо закрыть.");
            Add(6,"Антон Жуков","Электрик",33,0,0,4,new Cell(29,22),9250,0,"У подстанции опять искрит.");
            Add(7,"Тамара Орлова","Пекарь",58,1,2,3,new Cell(32,8),7800,1,"К вечерней смене будут горячие пирожки.");
            Add(8,"Павел Юдин","Студент",21,0,1,1,new Cell(37,16),8450,0,"На попутке до института не наездишься.");
            Add(9,"Галина Громова","Медсестра",46,1,0,1,new Cell(48,25),10450,1,"Одной через пустырь в темноте идти страшно.");
            Add(10,"Борис Колин","Столяр",57,0,2,0,new Cell(21,21),10950,-1,"Не поверю, пока не увижу автобус.");
            return w;
        }
    }
}
