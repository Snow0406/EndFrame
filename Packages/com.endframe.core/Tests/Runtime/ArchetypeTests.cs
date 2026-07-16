using NUnit.Framework;
using EndFrame.Core.ECS;
using EndFrame.Core.Memory;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class ArchetypeTests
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

        private Archetype CreateArchetype(params ComponentInfo[] infos)
        {
            var mask = new BitSet();
            foreach (var info in infos)
                mask.Set(info.Id);
            return new Archetype(mask, infos, _pool);
        }

        [Test]
        public void EntityCapacity_CalculatedCorrectly()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            // Entity(8) + Position(12) = 20 → 16384/20 = 819
            Assert.AreEqual(819, arch.EntityCapacity);
        }

        [Test]
        public void EntityCapacity_MultipleComponents()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();
            var arch = CreateArchetype(posInfo, velInfo);

            // Entity(8) + Position(12) + Velocity(12) = 32 → 16384/32 = 512
            Assert.AreEqual(512, arch.EntityCapacity);
        }

        [Test]
        public void GetOrCreateChunk_CreatesFirst()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            Assert.AreEqual(0, arch.ChunkCount);
            var chunk = arch.GetOrCreateChunk();
            Assert.IsNotNull(chunk);
            Assert.AreEqual(1, arch.ChunkCount);
        }

        [Test]
        public void GetOrCreateChunk_ReusesNonFull()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            var chunk1 = arch.GetOrCreateChunk();
            var chunk2 = arch.GetOrCreateChunk();
            Assert.AreSame(chunk1, chunk2); // 같은 Chunk 반환
        }

        [Test]
        public void GetOrCreateChunk_AllocatesNewWhenFull()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            var chunk1 = arch.GetOrCreateChunk();
            // 용량까지 채우기
            for (int i = 0; i < arch.EntityCapacity; i++)
                chunk1.AddEntity(new Entity(i, 0));

            var chunk2 = arch.GetOrCreateChunk();
            Assert.AreNotSame(chunk1, chunk2);
            Assert.AreEqual(2, arch.ChunkCount);
        }

        [Test]
        public void GetOrCreateChunk_ReusesNonLastNonFullChunk()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            var chunk1 = arch.GetOrCreateChunk();
            for (int i = 0; i < arch.EntityCapacity; i++)
                chunk1.AddEntity(new Entity(i, 0));

            var chunk2 = arch.GetOrCreateChunk();
            chunk2.AddEntity(new Entity(9999, 0));

            // 첫 번째 Chunk가 full → non-full로 전환되어도 다시 선택되어야 한다.
            chunk1.RemoveEntity(0);

            Assert.AreSame(chunk1, arch.GetOrCreateChunk());
        }

        [Test]
        public void ComponentOffsets_CorrectLayout()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();
            var arch = CreateArchetype(posInfo, velInfo);

            // Entity 배열 다음에 Position, 그 다음 Velocity
            int entityArrayEnd = Memory.MemoryUtility.SizeOf<Entity>() * arch.EntityCapacity;
            Assert.AreEqual(entityArrayEnd, arch.ComponentOffsets[0]);
            Assert.AreEqual(entityArrayEnd + posInfo.Size * arch.EntityCapacity, arch.ComponentOffsets[1]);
        }

        [Test]
        public void GetComponentIndex_Found()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();
            var arch = CreateArchetype(posInfo, velInfo);

            Assert.AreEqual(0, arch.GetComponentIndex(posInfo.Id));
            Assert.AreEqual(1, arch.GetComponentIndex(velInfo.Id));
        }

        [Test]
        public void ArchetypeGraph_AddRemoveEdge()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();

            var archPos = CreateArchetype(posInfo);
            var archPosVel = CreateArchetype(posInfo, velInfo);

            var addMapping = archPosVel.ComputeComponentMapping(archPos);
            var removeMapping = archPos.ComputeComponentMapping(archPosVel);
            archPos.SetAddEdge(velInfo.Id, archPosVel, addMapping);
            archPosVel.SetRemoveEdge(velInfo.Id, archPos, removeMapping);

            Assert.IsTrue(archPos.TryGetAddEdge(velInfo.Id, out var target, out _));
            Assert.AreSame(archPosVel, target);

            Assert.IsTrue(archPosVel.TryGetRemoveEdge(velInfo.Id, out var backTarget, out _));
            Assert.AreSame(archPos, backTarget);
        }

        [Test]
        public void EmptyChunk_IsReturnedImmediately()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            var chunk = arch.GetOrCreateChunk();
            chunk.AddEntity(new Entity(0, 0));
            chunk.RemoveEntity(0);

            Assert.AreEqual(0, chunk.EntityCount);
            Assert.AreEqual(0, arch.ChunkCount);
            Assert.AreEqual(1, _pool.FreeCount);
        }

        [Test]
        public void TrimEmptyChunks_RemovesNeverUsedChunk()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            arch.GetOrCreateChunk();
            arch.TrimEmptyChunks();

            Assert.AreEqual(0, arch.ChunkCount);
            Assert.AreEqual(1, _pool.FreeCount);
        }

        [Test]
        public void EmptyChunk_SwapRemovePreservesActiveChunk()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            var chunk1 = arch.GetOrCreateChunk();
            for (int i = 0; i < arch.EntityCapacity; i++)
                chunk1.AddEntity(new Entity(i, 0));

            var chunk2 = arch.GetOrCreateChunk();
            chunk2.AddEntity(new Entity(9999, 0));

            for (int i = arch.EntityCapacity - 1; i >= 0; i--)
                chunk1.RemoveEntity(i);

            Assert.AreEqual(1, arch.ChunkCount);
            Assert.AreSame(chunk2, arch.GetChunk(0));
            Assert.AreSame(chunk2, arch.GetOrCreateChunk());
            Assert.AreEqual(1, _pool.FreeCount);
        }

        [Test]
        public void EntityCount_SumsAcrossChunks()
        {
            var posInfo = ComponentType.Of<Position>();
            var arch = CreateArchetype(posInfo);

            // 첫 Chunk 채우기
            var chunk1 = arch.GetOrCreateChunk();
            for (int i = 0; i < arch.EntityCapacity; i++)
                chunk1.AddEntity(new Entity(i, 0));

            // 두 번째 Chunk에 추가
            var chunk2 = arch.GetOrCreateChunk();
            chunk2.AddEntity(new Entity(9999, 0));

            Assert.AreEqual(arch.EntityCapacity + 1, arch.EntityCount);
        }
    }
}
