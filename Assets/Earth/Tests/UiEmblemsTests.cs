using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class UiEmblemsTests
    {
        [Test]
        public void Same_id_and_stage_always_give_the_same_emblem()
        {
            var first = UiEmblems.For("tribe-17", 1);
            Assert.IsNotNull(first);
            Assert.AreSame(first, UiEmblems.For("tribe-17", 1));
        }

        [Test]
        public void Different_ids_spread_over_several_emblems()
        {
            var seen = new System.Collections.Generic.HashSet<Texture2D>();
            for (var i = 0; i < 40; i++)
            {
                seen.Add(UiEmblems.For("civ-" + i, 1));
            }

            Assert.Greater(seen.Count, 4);
        }

        [Test]
        public void A_stage_without_emblems_gives_null()
        {
            Assert.IsNull(UiEmblems.For("tribe-17", 99));
            Assert.IsNull(UiEmblems.For("tribe-17", -1));
        }

        [Test]
        public void Crest_with_an_emblem_and_no_flag_shows_the_emblem_and_no_letter()
        {
            var emblem = UiEmblems.For("tribe-17", 1);
            var crest = UiKit.Crest(40, false, emblem, Color.red, "가");
            Assert.IsNull(crest.Q<Label>());
            var image = crest.Q("crest-emblem");
            Assert.IsNotNull(image);
            Assert.AreSame(emblem, image.style.backgroundImage.value.texture);
            Assert.AreEqual(BackgroundSizeType.Contain, image.style.backgroundSize.value.sizeType);
            Assert.AreEqual(Color.red, crest.style.backgroundColor.value);
            Assert.IsNull(crest.style.backgroundImage.value.texture);
        }
    }
}
