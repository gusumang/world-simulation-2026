using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class CivFlagsTests
    {
        private static readonly string[] France = { "flag.png", "flag_era2-3.png", "flag_era4-5.png" };

        [Test]
        public void Pick_UsesTheEraFlag_WhenItsSpanHoldsTheEra()
        {
            Assert.AreEqual("flag_era2-3.png", CivFlags.Pick(France, 3));
            Assert.AreEqual("flag_era4-5.png", CivFlags.Pick(France, 4));
            Assert.AreEqual("flag_era4-5.png", CivFlags.Pick(France, 6), "the future uses the contemporary flag");
        }

        [Test]
        public void Pick_FallsBackToThePlainFlag()
        {
            Assert.AreEqual("flag.png", CivFlags.Pick(France, 1));
            Assert.AreEqual("flag.jpg", CivFlags.Pick(new[] { "flag_era3.jpg", "flag.jpg" }, 5));
            Assert.IsNull(CivFlags.Pick(new string[0], 1));
        }

        [Test]
        public void Pick_SkipsUnityMetaFiles()
        {
            var withMeta = new[] { "flag.png", "flag.png.meta", "flag_era2-3.png", "flag_era2-3.png.meta" };
            Assert.AreEqual("flag_era2-3.png", CivFlags.Pick(withMeta, 2));
            Assert.AreEqual("flag.png", CivFlags.Pick(withMeta, 5));
        }
    }
}
