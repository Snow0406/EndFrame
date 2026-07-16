using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class EntityIdPoolTests
    {
        [Test]
        public void Rent_ReturnsSequentialIds()
        {
            var pool = new EntityIdPool();
            var e0 = pool.Rent();
            var e1 = pool.Rent();
            var e2 = pool.Rent();

            Assert.AreEqual(0, e0.Id);
            Assert.AreEqual(1, e1.Id);
            Assert.AreEqual(2, e2.Id);
        }

        [Test]
        public void Rent_InitialVersionIsZero()
        {
            var pool = new EntityIdPool();
            var e = pool.Rent();
            Assert.AreEqual(0, e.Version);
        }

        [Test]
        public void Return_IncrementsVersion()
        {
            var pool = new EntityIdPool();
            var e0 = pool.Rent();
            pool.Return(e0);

            // 같은 ID를 다시 발급받으면 Version이 1 증가
            var e1 = pool.Rent();
            Assert.AreEqual(e0.Id, e1.Id);
            Assert.AreEqual(1, e1.Version);
        }

        [Test]
        public void IsAlive_ValidEntity()
        {
            var pool = new EntityIdPool();
            var e = pool.Rent();
            Assert.IsTrue(pool.IsAlive(e));
        }

        [Test]
        public void IsAlive_DestroyedEntity()
        {
            var pool = new EntityIdPool();
            var e = pool.Rent();
            pool.Return(e);
            Assert.IsFalse(pool.IsAlive(e)); // Version 불일치
        }

        [Test]
        public void IsAlive_ReusedSlot()
        {
            var pool = new EntityIdPool();
            var e0 = pool.Rent();
            pool.Return(e0);
            var e1 = pool.Rent(); // 같은 ID, 새 Version

            Assert.IsFalse(pool.IsAlive(e0)); // 이전 핸들은 무효
            Assert.IsTrue(pool.IsAlive(e1));   // 새 핸들은 유효
        }

        [Test]
        public void IsAlive_NullEntity()
        {
            var pool = new EntityIdPool();
            Assert.IsFalse(pool.IsAlive(Entity.Null));
        }

        [Test]
        public void AliveCount_TracksCorrectly()
        {
            var pool = new EntityIdPool();
            Assert.AreEqual(0, pool.AliveCount);

            var e0 = pool.Rent();
            var e1 = pool.Rent();
            Assert.AreEqual(2, pool.AliveCount);

            pool.Return(e0);
            Assert.AreEqual(1, pool.AliveCount);

            pool.Rent(); // 재활용
            Assert.AreEqual(2, pool.AliveCount);
        }

        [Test]
        public void Rent_RecycleOrder_LIFO()
        {
            var pool = new EntityIdPool();
            var e0 = pool.Rent(); // id 0
            var e1 = pool.Rent(); // id 1
            var e2 = pool.Rent(); // id 2

            pool.Return(e0);
            pool.Return(e2);

            // LIFO: e2 먼저 재활용
            var r1 = pool.Rent();
            Assert.AreEqual(2, r1.Id);
            var r2 = pool.Rent();
            Assert.AreEqual(0, r2.Id);
        }

        [Test]
        public void Rent_AutoExpandsCapacity()
        {
            var pool = new EntityIdPool(4); // 작은 초기 용량
            for (int i = 0; i < 100; i++)
            {
                var e = pool.Rent();
                Assert.AreEqual(i, e.Id);
            }
            Assert.AreEqual(100, pool.AliveCount);
        }

        [Test]
        public void GetRequiredCapacityAfterRent_AccountsForFreeIds()
        {
            var pool = new EntityIdPool(8);
            var entities = new Entity[8];
            for (int i = 0; i < entities.Length; i++)
                entities[i] = pool.Rent();

            pool.Return(entities[1]);
            pool.Return(entities[3]);
            pool.Return(entities[5]);

            Assert.AreEqual(8, pool.GetRequiredCapacityAfterRent(2));
            Assert.AreEqual(10, pool.GetRequiredCapacityAfterRent(5));
            Assert.AreEqual(8, pool.IssuedCount, "계산만으로 ID 풀 상태가 바뀌면 안 된다.");
        }
    }
}
