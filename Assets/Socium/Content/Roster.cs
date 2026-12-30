using System;
using System.Collections.Generic;

namespace Socium
{
    public static class Roster
    {
        static readonly string[] Names = { "Антон Лисов", "Ирина Гущина", "Олег Дроздов", "Рита Клёнова", "Семён Серов",
            "Лида Власова", "Роман Ланин", "Жанна Мирная", "Виктор Носов", "Алла Зимина", "Фёдор Ежов", "Тамара Ежова" };
        static readonly string[] Jobs = { "Плотник", "Бухгалтер", "Кровельщик", "Продавец" };
        static readonly string[] Strengths = { "Строит стены быстрее", "Приносит 60 руб. в бюджет", "Быстрее чинит крышу", "Покупает еду на 5 руб. дешевле" };
        public static string Advantage(Person p) => Strengths[p.Skill];
        public static string Trait(Person p) => p.Empathy >= 60 ? "Отзывчивость" : "Осторожность";
        static int Next(ref uint state,int max)
        {
            state^=state<<13;
            state^=state>>17;
            state^=state<<5;
            return (int)(state%(uint)max);
        }
        public static List<Person> Candidates(int seed)
        {
            uint state=unchecked((uint)seed*1664525u+1013904223u)|1u;
            uint looks=state^0x75bcd15u;
            var names=new List<string>(Names);
            var results=new List<Person>(8);
            int start=Next(ref state,4);
            for(int i=0;i<8;i++)
            {
                int index=Next(ref state,names.Count);
                string name=names[index];
                int style=Array.IndexOf(Names,name)%2;
                names.RemoveAt(index);
                int skill=(i+start)%4;
                results.Add(new Person { Id=101+i, Name=name, Job=Jobs[skill], Skill=skill, Style=style,
                    Hair=Next(ref looks,3), Outfit=Next(ref looks,2), Age=25+Next(ref state,30),
                    Empathy=20+Next(ref state,71), Satiety=34+Next(ref state,52), Energy=35+Next(ref state,54) });
            }
            return results;
        }

        public static WorldState Create(int seed, IList<int> chosen)
        {
            var pool=Candidates(seed);
            if(chosen.Count!=3 || new HashSet<int>(chosen).Count!=3) throw new ArgumentException("Нужны трое разных жителей");
            var w=Yard.Create(seed);
            w.Training=false;
            w.People.Clear();
            w.Planks=20;
            w.Balance=44000;
            for(int i=0;i<3;i++)
            {
                var p=pool.Find(c=>c.Id==chosen[i]) ?? throw new ArgumentException("Нет такого кандидата");
                if(p.Skill==1) w.Balance+=6000;
                p.At=p.Next=new Cell(9+i*2,9);
                p.DecideAt=260+i*50;
                if(i==0) p.Satiety=22;
                if(i==1) p.Energy=16;
                p.Thought=i==0?"Пора перекусить.":i==1?"Надо отдохнуть.":"Можно заняться домом.";
                w.People.Add(p);
            }
            w.Roof.To=w.People[0].Id;
            w.Shop=new Workshop { Lead=(w.People.Find(p=>p.Skill==0)??w.People[0]).Id };
            return w;
        }
    }
}
