using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class UiIconsTests
    {
        [Test]
        public void Every_icon_name_has_a_texture()
        {
            Assert.AreEqual(24, UiIcons.Names.Length);
            foreach (var name in UiIcons.Names)
                Assert.IsNotNull(Resources.Load<Texture2D>("UI/Icons/" + name), name);
        }

        [Test]
        public void Every_key_maps_to_a_known_icon()
        {
            foreach (var key in UiIcons.Keys)
                Assert.Contains(UiIcons.For(key), UiIcons.Names, key);
            Assert.AreEqual("star", UiIcons.For("없는키"));
        }

        [Test]
        public void Missing_icon_is_an_empty_box_of_the_same_size()
        {
            var e = UiKit.Icon("없음", 20);
            Assert.AreEqual(20f, e.style.width.value.value);
            Assert.AreEqual(20f, e.style.height.value.value);
            Assert.IsNull(e.style.backgroundImage.value.texture);
            Assert.AreEqual(PickingMode.Ignore, e.pickingMode);
        }
    }
}
