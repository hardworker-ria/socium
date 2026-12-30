using System;
namespace Socium
{
    public sealed class Food
    {
        public string Id, Name, Model;
        public int Duration, Gain;
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Model))
                throw new ArgumentException("Food: отсутствует id, название или модель");
            if (Duration < 1 || Gain < 1 || Gain > 100)
                throw new ArgumentException(Id + ": недопустимая длительность или эффект");
        }
    }
    public static class Yard
    {
        public static readonly Food Apple = new Food { Id = "food.apple", Name = "Яблоко", Model = "Apple", Duration = 80, Gain = 38 };
        public static WorldState Shift(int seed = 4207)
        {
            var w=Create(seed);
            w.Training=false;
            w.Shop=new Workshop { Lead=1 };
            w.Planks=8;
            var lev=w.Find(1);
            lev.Satiety=64;
            lev.Thought="Нужна работа. На складе хватит досок на стол и спальню.";
            var nina=w.Find(2);
            nina.DecideAt=160;
            nina.Thought="Не спала с трёх. В комнате опять будут пилить?";
            w.People.Add(new Person { Id=4, Name="Вадим Карпов", Age=47, Hair=2, Skill=3, Outfit=1,
                Job="Продавец", Satiety=58, Energy=72, At=new Cell(11,8), Next=new Cell(11,8),
                Thought="Возьмусь за доставку. Могу и стену поставить.", DecideAt=200, Priority=2 });
            return w;
        }
        public static WorldState Create(int seed = 4207)
        {
            Apple.Validate();
            uint s = (uint)seed;
            var w = new WorldState { Seed = seed, MapRandom = s ^ 1257, PeopleRandom = s ^ 323, DecisionRandom = s ^ 51, ArtRandom = s ^ 968 };
            w.People.Add(new Person { Id = 1, Age = 36, Name = "Лев Соколов", Job = "Плотник", Satiety = 22, Energy = 84,
                At = new Cell(10,9), Next = new Cell(10,9), Thought = "С утра ни крошки. На столе осталось яблоко.", DecideAt = 260 });
            w.People.Add(new Person { Id = 2, Age = 41, Hair = 1, Skill = 1, Name = "Нина Белова", Job = "Бухгалтер", Style = 1, Outfit = 1, Satiety = 80, Energy = 16,
                At = new Cell(13,9), Next = new Cell(13,9), Thought = "Сводила отчёт до трёх утра. Поспать бы.", DecideAt = 310 });
            for (int x = 8; x < 15; x++)
            {
                if (x != 11) w.Walls.Add(new Edge(new Cell(x, 11)));
                w.Walls.Add(new Edge(new Cell(x, 16)));
            }
            for (int z = 11; z < 16; z++)
            {
                w.Walls.Add(new Edge(new Cell(8,z), true));
                w.Walls.Add(new Edge(new Cell(15,z), true));
            }
            return w;
        }
    }
}
