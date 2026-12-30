using NUnit.Framework;
using UnityEngine;

namespace Socium.Tests
{
    public class YardTests
    {
        [Test] public void MealSurvivesSerialization()
        {
            var a=new World(Yard.Create());
            a.Submit(new Command { Actor=1,Kind=Order.Eat });
            for(int i=0;i<83;i++) a.Step();
            var b=new World(Wire<WorldState>.Decode(Wire<WorldState>.Encode(a.State)));
            for(int i=0;i<99;i++) b.Step();
            Assert.AreEqual(0,b.State.Stock);
            Assert.AreEqual(60,b.State.Find(1).Satiety);
            Saves.Validate(b.State);
        }
        [Test] public void ArtIsAvailable()
        {
            var models=Geometry.Read(Resources.Load<TextAsset>("Yard").bytes);
            Assert.IsTrue(models.ContainsKey(Yard.Apple.Model));
            Assert.IsNotNull(Resources.Load<Shader>("YardLit"));
            Assert.IsNotNull(Resources.Load<Font>("OpenSans-Regular"));
        }
    }
}
