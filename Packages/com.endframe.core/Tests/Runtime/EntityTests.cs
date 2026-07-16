using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class EntityTests
    {
        [Test]
        public void Constructor_SetsFields()
        {
            var e = new Entity(42, 3);
            Assert.AreEqual(42, e.Id);
            Assert.AreEqual(3, e.Version);
        }

        [Test]
        public void Null_IsInvalid()
        {
            Assert.IsTrue(Entity.Null.IsNull);
            Assert.AreEqual(-1, Entity.Null.Id);
        }

        [Test]
        public void IsNull_NegativeId()
        {
            var e = new Entity(-5, 0);
            Assert.IsTrue(e.IsNull);
        }

        [Test]
        public void IsNull_ValidEntity()
        {
            var e = new Entity(0, 0);
            Assert.IsFalse(e.IsNull);
        }

        [Test]
        public void Equality_SameIdAndVersion()
        {
            var a = new Entity(1, 2);
            var b = new Entity(1, 2);
            Assert.IsTrue(a == b);
            Assert.IsFalse(a != b);
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        public void Equality_DifferentVersion()
        {
            var a = new Entity(1, 0);
            var b = new Entity(1, 1);
            Assert.IsFalse(a == b);
            Assert.IsTrue(a != b);
        }

        [Test]
        public void Equality_DifferentId()
        {
            var a = new Entity(0, 0);
            var b = new Entity(1, 0);
            Assert.IsFalse(a == b);
        }

        [Test]
        public void ToString_Format()
        {
            var e = new Entity(5, 2);
            Assert.AreEqual("Entity(5:2)", e.ToString());
        }

        [Test]
        public void CanBeUsedAsDictionaryKey()
        {
            var dict = new System.Collections.Generic.Dictionary<Entity, string>();
            var e = new Entity(1, 0);
            dict[e] = "test";
            Assert.AreEqual("test", dict[e]);
        }
    }
}
