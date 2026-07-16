using NUnit.Framework;
using EndFrame.Core.ECS;
using EndFrame.Core.Memory;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public unsafe class ChunkTests
    {
        private PoolAllocator _pool;

        [SetUp]
        public void SetUp()
        {
            _pool = new PoolAllocator();
        }

        [TearDown]
        public void TearDown()
        {
            _pool.Dispose();
        }

        private (Chunk chunk, ComponentInfo[] infos, int[] offsets) CreateTestChunk(
            params ComponentInfo[] infos)
        {
            int perEntity = MemoryUtility.SizeOf<Entity>();
            foreach (var info in infos)
                perEntity += info.Size;

            int capacity = PoolAllocator.DefaultBlockSize / perEntity;
            if (capacity < 1) capacity = 1;

            var offsets = new int[infos.Length];
            int offset = MemoryUtility.SizeOf<Entity>() * capacity;
            for (int i = 0; i < infos.Length; i++)
            {
                offsets[i] = offset;
                offset += infos[i].Size * capacity;
            }

            var buffer = _pool.Rent();
            var chunk = new Chunk(buffer, capacity, offsets, infos);
            return (chunk, infos, offsets);
        }

        [Test]
        public void AddEntity_IncreasesCount()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            Assert.AreEqual(0, chunk.EntityCount);
            chunk.AddEntity(new Entity(0, 0));
            Assert.AreEqual(1, chunk.EntityCount);
        }

        [Test]
        public void AddEntity_StoresEntityCorrectly()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            var entity = new Entity(42, 3);
            int index = chunk.AddEntity(entity);

            Assert.AreEqual(0, index);
            Assert.AreEqual(entity, chunk.GetEntityArray()[0]);
        }

        [Test]
        public void SoA_ReadWriteComponent()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, infos, offsets) = CreateTestChunk(posInfo);

            chunk.AddEntity(new Entity(0, 0));

            // 컴포넌트 쓰기
            var posArray = (Position*)chunk.GetComponentArray(0);
            posArray[0] = new Position { X = 1f, Y = 2f, Z = 3f };

            // 컴포넌트 읽기
            var read = posArray[0];
            Assert.AreEqual(1f, read.X);
            Assert.AreEqual(2f, read.Y);
            Assert.AreEqual(3f, read.Z);
        }

        [Test]
        public void SoA_MultipleComponents()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();
            var (chunk, infos, offsets) = CreateTestChunk(posInfo, velInfo);

            chunk.AddEntity(new Entity(0, 0));

            var posArray = (Position*)chunk.GetComponentArray(0);
            var velArray = (Velocity*)chunk.GetComponentArray(1);

            posArray[0] = new Position { X = 10f, Y = 20f, Z = 30f };
            velArray[0] = new Velocity { X = 1f, Y = 0f, Z = -1f };

            Assert.AreEqual(10f, posArray[0].X);
            Assert.AreEqual(1f, velArray[0].X);
        }

        [Test]
        public void RemoveEntity_SwapBack()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            chunk.AddEntity(new Entity(0, 0));
            chunk.AddEntity(new Entity(1, 0));
            chunk.AddEntity(new Entity(2, 0));

            var posArray = (Position*)chunk.GetComponentArray(0);
            posArray[0] = new Position { X = 0f };
            posArray[1] = new Position { X = 1f };
            posArray[2] = new Position { X = 2f };

            // 인덱스 0 제거 → 마지막(인덱스 2) 엔티티가 인덱스 0으로 이동
            var moved = chunk.RemoveEntity(0);

            Assert.AreEqual(2, chunk.EntityCount);
            Assert.AreEqual(new Entity(2, 0), moved);
            Assert.AreEqual(new Entity(2, 0), chunk.GetEntityArray()[0]);

            // 컴포넌트 데이터도 swap-back 확인
            Assert.AreEqual(2f, posArray[0].X);
        }

        [Test]
        public void RemoveEntity_LastElement()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            chunk.AddEntity(new Entity(0, 0));
            chunk.AddEntity(new Entity(1, 0));

            // 마지막 엔티티 제거 → swap 없음
            var moved = chunk.RemoveEntity(1);
            Assert.AreEqual(Entity.Null, moved);
            Assert.AreEqual(1, chunk.EntityCount);
        }

        [Test]
        public void IsFull_RespectCapacity()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            Assert.IsFalse(chunk.IsFull);

            // 용량까지 채우기
            for (int i = 0; i < chunk.EntityCapacity; i++)
                chunk.AddEntity(new Entity(i, 0));

            Assert.IsTrue(chunk.IsFull);
        }

        [Test]
        public void EntityCapacity_ReasonableForPosition()
        {
            var posInfo = ComponentType.Of<Position>();
            var (chunk, _, _) = CreateTestChunk(posInfo);

            // Entity(8 bytes) + Position(12 bytes) = 20 bytes per entity
            // 16384 / 20 = 819
            Assert.AreEqual(819, chunk.EntityCapacity);
        }
    }
}
