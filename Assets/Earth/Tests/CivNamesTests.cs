using System.Linq;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class CivNamesTests
    {
        [Test]
        public void Display_UsesKoreanName_ForEveryRailCiv()
        {
            var names = EarthData.LoadCivNames();
            var rail = EarthData.LoadRail();
            foreach (var civ in rail.Ownership.Select(o => o.CivId).Distinct())
            {
                Assert.AreNotEqual(civ, names.Display(civ, civ), civ);
            }
        }

        [Test]
        public void Display_EmergentTribe_GetsStableTribeName()
        {
            var names = EarthData.LoadCivNames();
            var a = names.Display("emergent:r339", "emergent:r339");
            Assert.IsTrue(a.EndsWith("족"));
            Assert.AreEqual(a, names.Display("emergent:r339", "x"));
            Assert.AreNotEqual(a, names.Display("emergent:r340", "x"));
        }

        [Test]
        public void Display_Split_NamedCivGetsHuPrefix_TribeGetsOwnName()
        {
            var names = EarthData.LoadCivNames();
            var goryeo = names.Display("goryeo", "goryeo");
            Assert.AreEqual("후" + goryeo, names.Display("split:goryeo:1", "x"));
            Assert.AreEqual("후" + goryeo + " 2", names.Display("split:goryeo:2", "x"));
            Assert.AreEqual("후" + goryeo + " 1·3", names.Display("split:split:goryeo:1:3", "x"));
            var tribe = names.Display("emergent:r339", "x");
            var piece = names.Display("split:emergent:r339:1", "x");
            Assert.IsTrue(piece.EndsWith("족"));
            Assert.AreNotEqual(tribe, piece);
            Assert.AreEqual(piece, names.Display("split:emergent:r339:1", "y"));
        }

        [Test]
        public void Origin_NamesTheParent_OnlyForSplits()
        {
            var names = EarthData.LoadCivNames();
            var tribe = names.Display("emergent:r339", "x");
            Assert.AreEqual(tribe + "에서 갈라져 나옴", names.Origin("split:emergent:r339:1"));
            Assert.AreEqual(names.Display("split:goryeo:1", "x") + "에서 갈라져 나옴", names.Origin("split:split:goryeo:1:3"));
            Assert.IsNull(names.Origin("goryeo"));
            Assert.IsNull(names.Origin("emergent:r339"));
        }

        [Test]
        public void Display_UnknownId_FallsBack()
        {
            var names = EarthData.LoadCivNames();
            Assert.AreEqual("새나라", names.Display("brand_new_civ", "새나라"));
            Assert.AreEqual("x", names.Display(null, "x"));
        }
    }
}
