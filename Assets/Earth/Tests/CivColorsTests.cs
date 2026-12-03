using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class CivColorsTests
    {
        [Test]
        public void SameId_SameColour()
        {
            Assert.AreEqual(CivColors.For("han"), CivColors.For("han"));
        }

        [Test]
        public void DifferentIds_DifferentColours()
        {
            Assert.AreNotEqual(CivColors.For("han"), CivColors.For("tang"));
        }

        [Test]
        public void Colour_IsOpaque_AndNotAReservedColour()
        {
            var han = CivColors.For("han");
            Assert.AreEqual(255, han.a);
            Assert.AreNotEqual(CivColors.Unowned, han);
            Assert.AreNotEqual(CivColors.Ocean, han);
        }

        [Test]
        public void ReservedColours_MatchThePlan()
        {
            Assert.AreEqual(new Color32(0xC9, 0xC2, 0xA8, 255), CivColors.Unowned);
            Assert.AreEqual(new Color32(0x2F, 0x5D, 0x8A, 255), CivColors.Ocean);
        }
    }
}
