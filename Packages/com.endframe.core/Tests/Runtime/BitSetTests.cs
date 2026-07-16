using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class BitSetTests
    {
        [Test]
        public void Set_And_Has()
        {
            var bs = new BitSet();
            Assert.IsFalse(bs.Has(0));

            bs.Set(0);
            Assert.IsTrue(bs.Has(0));
            Assert.IsFalse(bs.Has(1));
        }

        [Test]
        public void Clear_RemovesBit()
        {
            var bs = new BitSet();
            bs.Set(5);
            Assert.IsTrue(bs.Has(5));

            bs.Clear(5);
            Assert.IsFalse(bs.Has(5));
        }

        [Test]
        public void Set_MultipleBitsAcrossSlots()
        {
            var bs = new BitSet();
            // 4 slots: 0-63, 64-127, 128-191, 192-255
            bs.Set(0);
            bs.Set(63);
            bs.Set(64);
            bs.Set(127);
            bs.Set(128);
            bs.Set(191);
            bs.Set(192);
            bs.Set(255);

            Assert.IsTrue(bs.Has(0));
            Assert.IsTrue(bs.Has(63));
            Assert.IsTrue(bs.Has(64));
            Assert.IsTrue(bs.Has(127));
            Assert.IsTrue(bs.Has(128));
            Assert.IsTrue(bs.Has(191));
            Assert.IsTrue(bs.Has(192));
            Assert.IsTrue(bs.Has(255));

            Assert.IsFalse(bs.Has(1));
            Assert.IsFalse(bs.Has(62));
            Assert.IsFalse(bs.Has(65));
        }

        [Test]
        public void ContainsAll_SubsetCheck()
        {
            var super = new BitSet();
            super.Set(0);
            super.Set(1);
            super.Set(2);

            var sub = new BitSet();
            sub.Set(0);
            sub.Set(2);

            Assert.IsTrue(super.ContainsAll(sub));
            Assert.IsFalse(sub.ContainsAll(super)); // sub doesn't have bit 1
        }

        [Test]
        public void ContainsAll_EmptySet()
        {
            var bs = new BitSet();
            bs.Set(5);

            var empty = new BitSet();
            Assert.IsTrue(bs.ContainsAll(empty)); // everything contains empty set
            Assert.IsTrue(empty.ContainsAll(empty));
        }

        [Test]
        public void ContainsAny_OverlapCheck()
        {
            var a = new BitSet();
            a.Set(0);
            a.Set(1);

            var b = new BitSet();
            b.Set(1);
            b.Set(2);

            Assert.IsTrue(a.ContainsAny(b)); // overlap at bit 1

            var c = new BitSet();
            c.Set(3);
            Assert.IsFalse(a.ContainsAny(c)); // no overlap
        }

        [Test]
        public void IsEmpty_DefaultIsEmpty()
        {
            var bs = new BitSet();
            Assert.IsTrue(bs.IsEmpty);

            bs.Set(100);
            Assert.IsFalse(bs.IsEmpty);

            bs.Clear(100);
            Assert.IsTrue(bs.IsEmpty);
        }

        [Test]
        public void Equality_SameBits()
        {
            var a = new BitSet();
            a.Set(10);
            a.Set(200);

            var b = new BitSet();
            b.Set(10);
            b.Set(200);

            Assert.IsTrue(a == b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        }

        [Test]
        public void Equality_DifferentBits()
        {
            var a = new BitSet();
            a.Set(10);

            var b = new BitSet();
            b.Set(11);

            Assert.IsTrue(a != b);
        }

        [Test]
        public void OutOfRange_Throws()
        {
            var bs = new BitSet();
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bs.Set(256));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bs.Has(256));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bs.Clear(256));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bs.Set(-1));
        }
    }
}
