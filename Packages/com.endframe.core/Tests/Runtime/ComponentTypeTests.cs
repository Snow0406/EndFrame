using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    // 테스트용 unmanaged 컴포넌트
    public struct Position : System.IEquatable<Position>
    {
        public float X, Y, Z;
        public bool Equals(Position other) => X == other.X && Y == other.Y && Z == other.Z;
    }

    public struct Velocity : System.IEquatable<Velocity>
    {
        public float X, Y, Z;
        public bool Equals(Velocity other) => X == other.X && Y == other.Y && Z == other.Z;
    }

    public struct Health
    {
        public int Current, Max;
    }

    public struct Tag { }

    [TestFixture]
    public class ComponentTypeTests
    {
        [Test]
        public void Of_ReturnsSameIdForSameType()
        {
            var a = ComponentType.Of<Position>();
            var b = ComponentType.Of<Position>();
            Assert.AreEqual(a.Id, b.Id);
        }

        [Test]
        public void Of_ReturnsDifferentIdForDifferentTypes()
        {
            var pos = ComponentType.Of<Position>();
            var vel = ComponentType.Of<Velocity>();
            Assert.AreNotEqual(pos.Id, vel.Id);
        }

        [Test]
        public void Of_CachesSizeAndAlignment()
        {
            var info = ComponentType.Of<Position>();
            // Position = 3 floats = 12 bytes
            Assert.AreEqual(12, info.Size);
            Assert.IsTrue(info.Alignment > 0);
        }

        [Test]
        public void Of_ZeroSizeStruct()
        {
            var info = ComponentType.Of<Tag>();
            Assert.AreEqual(1, info.Size); // Unity UnsafeUtility reports 1 for empty structs
        }

        [Test]
        public void GetInfo_ThrowsForUnregisteredType()
        {
            Assert.Throws<System.ArgumentException>(() => ComponentType.GetInfo(typeof(int)));
        }

        [Test]
        public void ComponentInfo_Equality()
        {
            var a = ComponentType.Of<Position>();
            var b = ComponentType.Of<Position>();
            Assert.IsTrue(a == b);
            Assert.IsFalse(a != b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }
    }
}
