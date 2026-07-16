using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    public partial class ParallelMovementSystem : SystemBase
    {
        public override void OnUpdate(World world)
        {
            float scale = 2f;
            world.CreateQuery().With<Position>().With<Velocity>()
                .BurstForEachParallel((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X * scale;
                    pos.Y += vel.Y * scale;
                    pos.Z += vel.Z * scale;
                });
        }
    }

    [TestFixture]
    public class BurstForEachTests
    {
        private World _world;

        [SetUp]
        public void SetUp()
        {
            _world = new World();
        }

        [TearDown]
        public void TearDown()
        {
            _world.Dispose();
        }

        #region BurstForEach Managed Fallback (Source Generator 없이)

        [Test]
        public void BurstForEach_SingleComponent_Fallback()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .BurstForEach((ref Position pos) => { sum += pos.X; });

            Assert.AreEqual(3f, sum);
        }

        [Test]
        public void BurstForEach_TwoComponents_Fallback()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Position { X = 10f });
            _world.SetComponent(e, new Velocity { X = 5f });

            _world.CreateQuery().With<Position>().With<Velocity>()
                .BurstForEach((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X;
                });

            Assert.AreEqual(15f, _world.GetComponent<Position>(e).X);
        }

        [Test]
        public void BurstForEach_ThreeComponents_Fallback()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>());
            _world.SetComponent(e, new Position { X = 1f });
            _world.SetComponent(e, new Velocity { X = 2f });
            _world.SetComponent(e, new Health { Current = 50, Max = 100 });

            int healthSum = 0;
            _world.CreateQuery().With<Position>().With<Velocity>().With<Health>()
                .BurstForEach((ref Position pos, ref Velocity vel, ref Health hp) =>
                {
                    healthSum += hp.Current;
                });

            Assert.AreEqual(50, healthSum);
        }

        [Test]
        public void BurstForEach_FourComponents_Fallback()
        {
            // Tag를 제외한 데이터 컴포넌트 3개 + Health 4개로 테스트
            // (빈 struct Tag는 SoA 레이아웃 size=0 엣지케이스)
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>(),
                ComponentType.Of<Tag>());
            _world.SetComponent(e, new Position { X = 1f });
            _world.SetComponent(e, new Velocity { X = 2f });
            _world.SetComponent(e, new Health { Current = 100, Max = 100 });

            int iterations = 0;
            _world.CreateQuery().With<Position>().With<Velocity>().With<Health>().With<Tag>()
                .BurstForEach((ref Position pos, ref Velocity vel, ref Health hp, ref Tag tag) =>
                {
                    iterations++;
                });

            Assert.AreEqual(1, iterations);
        }

        [Test]
        public void BurstForEach_WithEntity_Fallback()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 42f });

            Entity capturedEntity = Entity.Null;
            _world.CreateQuery().With<Position>()
                .BurstForEach((Entity entity, ref Position pos) =>
                {
                    capturedEntity = entity;
                });

            Assert.AreEqual(e1, capturedEntity);
        }

        [Test]
        public void BurstForEach_CapturedVariable_Fallback()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Velocity { X = 10f });

            // 캡처 변수 시뮬레이션 — Burst에서는 delegate 파라미터로 승격
            float dt = 0.5f;
            _world.CreateQuery().With<Position>().With<Velocity>()
                .BurstForEach((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X * dt;
                });

            Assert.AreEqual(5f, _world.GetComponent<Position>(e).X, 0.001f);
        }

        [Test]
        public void BurstForEach_Empty_NoIteration()
        {
            int iterations = 0;
            _world.CreateQuery().With<Position>()
                .BurstForEach((ref Position pos) => { iterations++; });

            Assert.AreEqual(0, iterations);
        }

        [Test]
        public void BurstForEachParallel_ManagedFallback()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Velocity { X = 3f });

            _world.CreateQuery().With<Position>().With<Velocity>()
                .BurstForEachParallel((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X;
                });

            Assert.AreEqual(3f, _world.GetComponent<Position>(e).X);
        }

        [Test]
        public void BurstForEach_MultipleArchetypes()
        {
            // {Position}과 {Position, Velocity} 둘 다 With<Position>에 매칭
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .BurstForEach((ref Position pos) => { sum += pos.X; });

            Assert.AreEqual(3f, sum);
        }

        #endregion

        #region ForEachChunkRaw

        [Test]
        public void ForEachChunkRaw_SingleComponent()
        {
            var e = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e, new Position { X = 99f });

            int totalCount = 0;
            float sum = 0;
            int posId = ComponentType.Of<Position>().Id;

            _world.CreateQuery().With<Position>()
                .ForEachChunkRaw(posId, (chunk, ci0, count) =>
                {
                    totalCount += count;
                    unsafe
                    {
                        var arr = (Position*)chunk.GetComponentArray(ci0);
                        for (int i = 0; i < count; i++)
                            sum += arr[i].X;
                    }
                });

            Assert.AreEqual(1, totalCount);
            Assert.AreEqual(99f, sum);
        }

        [Test]
        public void ForEachChunkRaw_TwoComponents()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Position { X = 10f });
            _world.SetComponent(e, new Velocity { X = 3f });

            int posId = ComponentType.Of<Position>().Id;
            int velId = ComponentType.Of<Velocity>().Id;

            _world.CreateQuery().With<Position>().With<Velocity>()
                .ForEachChunkRaw(posId, velId, (chunk, ci0, ci1, count) =>
                {
                    unsafe
                    {
                        var posArr = (Position*)chunk.GetComponentArray(ci0);
                        var velArr = (Velocity*)chunk.GetComponentArray(ci1);
                        for (int i = 0; i < count; i++)
                            posArr[i].X += velArr[i].X;
                    }
                });

            Assert.AreEqual(13f, _world.GetComponent<Position>(e).X);
        }

        [Test]
        public void ForEachChunkRaw_ThreeComponents()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>());
            _world.SetComponent(e, new Health { Current = 77, Max = 100 });

            int posId = ComponentType.Of<Position>().Id;
            int velId = ComponentType.Of<Velocity>().Id;
            int hpId = ComponentType.Of<Health>().Id;

            int capturedHealth = 0;
            _world.CreateQuery().With<Position>().With<Velocity>().With<Health>()
                .ForEachChunkRaw(posId, velId, hpId, (chunk, ci0, ci1, ci2, count) =>
                {
                    unsafe
                    {
                        var hpArr = (Health*)chunk.GetComponentArray(ci2);
                        for (int i = 0; i < count; i++)
                            capturedHealth += hpArr[i].Current;
                    }
                });

            Assert.AreEqual(77, capturedHealth);
        }

        [Test]
        public void ForEachChunkRaw_ManyEntities_SpansMultipleChunks()
        {
            // Position(12B) + Entity(8B) = 20B/entity → 16384/20 = 819/Chunk
            // 1000개면 2개 Chunk에 걸침
            var entities = new Entity[1000];
            _world.CreateEntities(entities, 1000,
                new[] { ComponentType.Of<Position>() });

            for (int i = 0; i < 1000; i++)
                _world.SetComponent(entities[i], new Position { X = 1f });

            int chunkCallCount = 0;
            float sum = 0;
            int posId = ComponentType.Of<Position>().Id;

            _world.CreateQuery().With<Position>()
                .ForEachChunkRaw(posId, (chunk, ci0, count) =>
                {
                    chunkCallCount++;
                    unsafe
                    {
                        var arr = (Position*)chunk.GetComponentArray(ci0);
                        for (int i = 0; i < count; i++)
                            sum += arr[i].X;
                    }
                });

            Assert.Greater(chunkCallCount, 1, "여러 Chunk에 걸쳐야 함");
            Assert.AreEqual(1000f, sum);
        }

        [Test]
        public unsafe void ForEachChunkRaw_WithEntity()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 7f });

            int posId = ComponentType.Of<Position>().Id;
            Entity capturedEntity = Entity.Null;

            _world.CreateQuery().With<Position>()
                .ForEachChunkRaw(posId, (chunk, entities, ci0, count) =>
                {
                    capturedEntity = entities[0];
                });

            Assert.AreEqual(e1, capturedEntity);
        }

        [Test]
        public unsafe void NativeBurstChunkRanges_ExposeAllChunks()
        {
            var entities = new Entity[1000];
            _world.CreateEntities(entities, entities.Length,
                new[] { ComponentType.Of<Position>() });

            var query = _world.CreateQuery().With<Position>();
            var ranges = query.CreateBurstChunkRanges(
                ComponentType.Of<Position>().Id,
                includeEntity: true,
                global::Unity.Collections.Allocator.Temp);

            try
            {
                Assert.Greater(ranges.Length, 1);
                int entityCount = 0;
                for (int i = 0; i < ranges.Length; i++)
                {
                    Assert.AreNotEqual(System.IntPtr.Zero, (System.IntPtr)ranges[i].EntityArray);
                    Assert.AreNotEqual(System.IntPtr.Zero, (System.IntPtr)ranges[i].Component0);
                    entityCount += ranges[i].EntityCount;
                }

                Assert.AreEqual(entities.Length, entityCount);
            }
            finally
            {
                ranges.Dispose();
            }
        }

        [Test]
        public unsafe void CachedBurstChunkRanges_ReusedAndInvalidatedByStructuralChanges()
        {
            var positionInfo = ComponentType.Of<Position>();
            var first = _world.CreateEntity(positionInfo);

            var ranges1 = _world.CreateQuery().With<Position>()
                .GetBurstChunkRanges(positionInfo.Id, includeEntity: false);
            var pointer1 = global::Unity.Collections.LowLevel.Unsafe.NativeArrayUnsafeUtility
                .GetUnsafeReadOnlyPtr(ranges1);

            Assert.AreEqual(1, _world.BurstRangeCacheCount);
            Assert.AreEqual(1, _world.BurstRangeCacheBuildCount);
            Assert.AreEqual(1, ranges1[0].EntityCount);

            // QueryBuilder 인스턴스가 달라도 동일한 query key이면 같은 Persistent 배열을 빌린다.
            var ranges2 = _world.CreateQuery().With<Position>()
                .GetBurstChunkRanges(positionInfo.Id, includeEntity: false);
            var pointer2 = global::Unity.Collections.LowLevel.Unsafe.NativeArrayUnsafeUtility
                .GetUnsafeReadOnlyPtr(ranges2);
            Assert.AreEqual((System.IntPtr)pointer1, (System.IntPtr)pointer2);
            Assert.AreEqual(1, _world.BurstRangeCacheBuildCount);

            // 값 변경은 구조 변경이 아니므로 캐시를 유지한다.
            _world.SetComponent(first, new Position { X = 10f });
            _world.CreateQuery().With<Position>()
                .GetBurstChunkRanges(positionInfo.Id, includeEntity: false);
            Assert.AreEqual(1, _world.BurstRangeCacheBuildCount);

            // 생성/삭제는 복사된 EntityCount와 Chunk 포인터를 갱신해야 한다.
            var second = _world.CreateEntity(positionInfo);
            var ranges3 = _world.CreateQuery().With<Position>()
                .GetBurstChunkRanges(positionInfo.Id, includeEntity: false);
            Assert.AreEqual(2, _world.BurstRangeCacheBuildCount);
            Assert.AreEqual(2, ranges3[0].EntityCount);

            _world.DestroyEntity(second);
            var ranges4 = _world.CreateQuery().With<Position>()
                .GetBurstChunkRanges(positionInfo.Id, includeEntity: false);
            Assert.AreEqual(3, _world.BurstRangeCacheBuildCount);
            Assert.AreEqual(1, ranges4[0].EntityCount);
        }

        #endregion

        #region ExecuteUpdate fallback (Source Generator 없이)

        [Test]
        public void ExecuteUpdate_FallsBackToOnUpdate()
        {
            // Source Generator가 없으면 ExecuteUpdate → OnUpdate 호출
            var system = _world.AddSystem<MovementSystem>();

            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Velocity { X = 1f, Y = 2f, Z = 3f });

            _world.Update(); // World.Update → ExecuteUpdate → OnUpdate

            var pos = _world.GetComponent<Position>(e);
            Assert.AreEqual(1f, pos.X);
            Assert.AreEqual(2f, pos.Y);
            Assert.AreEqual(3f, pos.Z);
            Assert.AreEqual(1, system.UpdateCount);
        }

        [Test]
        public void ExecuteUpdate_BurstForEachParallel_UpdatesMultipleChunks()
        {
            const int count = 2000;
            var entities = new Entity[count];
            _world.CreateEntities(entities, count,
                new[] { ComponentType.Of<Position>(), ComponentType.Of<Velocity>() });

            for (int i = 0; i < count; i++)
                _world.SetComponent(entities[i], new Velocity { X = 1f, Y = 2f, Z = 3f });

            _world.AddSystem<ParallelMovementSystem>();
            _world.Update();

            for (int i = 0; i < count; i++)
            {
                var pos = _world.GetComponent<Position>(entities[i]);
                Assert.AreEqual(2f, pos.X);
                Assert.AreEqual(4f, pos.Y);
                Assert.AreEqual(6f, pos.Z);
            }
        }

        #endregion
    }
}
