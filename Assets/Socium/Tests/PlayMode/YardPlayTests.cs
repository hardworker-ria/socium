using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Socium.Tests
{
    public class YardPlayTests
    {
        [UnityTest] public IEnumerator PlayWithoutInspectorBindings()
        {
            var root=new GameObject("Проверка двора");
            try
            {
                var player=root.AddComponent<YardPlayer>();
                player.Session.Send(Order.Eat);
                yield return null;
                yield return null;
                Assert.Greater(player.Session.Stage.Parts.Count,60);
                Assert.AreEqual(10,player.Session.State.People.Count);
                for(int i=0;i<420;i++) player.Session.Server.Step();
                Assert.AreEqual(0,player.Session.State.Stock);
                Assert.IsTrue(root.GetComponentInChildren<Camera>().orthographic);
            }
            finally { Object.Destroy(root); }
        }
    }
}
