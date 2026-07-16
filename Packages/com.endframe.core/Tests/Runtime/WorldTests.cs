using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class WorldTests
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

        [Test]
        public void CreateEntity_ReturnsValidEntity()
        {
            var posInfo = ComponentType.Of<Position>();
            var entity = _world.CreateEntity(posInfo);

            Assert.IsFalse(entity.IsNull);
            Assert.IsTrue(_world.IsAlive(entity));
            Assert.AreEqual(1, _world.EntityCount);
        }

        [Test]
        public void CreateEntity_NoComponents()
        {
            var entity = _world.CreateEntity();
            Assert.IsTrue(_world.IsAlive(entity));
        }

        [Test]
        public void DestroyEntity_RemovesFromWorld()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            var archetype = _world.Archetypes[0];
            _world.DestroyEntity(entity);

            Assert.IsFalse(_world.IsAlive(entity));
            Assert.AreEqual(0, _world.EntityCount);
            Assert.AreEqual(0, archetype.ChunkCount);
        }

        [Test]
        public void ReusedPartialChunkSlot_ClearsPreviousComponentValue()
        {
            var posInfo = ComponentType.Of<Position>();
            var first = _world.CreateEntity(posInfo);
            var removed = _world.CreateEntity(posInfo);
            _world.SetComponent(removed, new Position { X = 123f, Y = 456f, Z = 789f });

            _world.DestroyEntity(removed);
            var replacement = _world.CreateEntity(posInfo);

            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).X);
            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).Y);
            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).Z);
            Assert.IsTrue(_world.IsAlive(first));
        }

        [Test]
        public void ReusedPoolBlock_ClearsPreviousComponentValue()
        {
            var posInfo = ComponentType.Of<Position>();
            var removed = _world.CreateEntity(posInfo);
            _world.SetComponent(removed, new Position { X = 123f, Y = 456f, Z = 789f });

            _world.DestroyEntity(removed);
            var replacement = _world.CreateEntity(posInfo);

            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).X);
            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).Y);
            Assert.AreEqual(0f, _world.GetComponent<Position>(replacement).Z);
        }

        [Test]
        public void DestroyEntity_InvalidatesPreviousHandle()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.DestroyEntity(entity);

            // 같은 ID가 재활용되어도 Version이 달라 무효
            var newEntity = _world.CreateEntity(ComponentType.Of<Position>());
            Assert.IsFalse(_world.IsAlive(entity));
            Assert.IsTrue(_world.IsAlive(newEntity));
        }

        [Test]
        public void GetSetComponent()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(entity, new Position { X = 1f, Y = 2f, Z = 3f });

            ref var pos = ref _world.GetComponent<Position>(entity);
            Assert.AreEqual(1f, pos.X);
            Assert.AreEqual(2f, pos.Y);
            Assert.AreEqual(3f, pos.Z);
        }

        [Test]
        public void GetComponent_ByRef_ModifiesInPlace()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(entity, new Position { X = 1f, Y = 2f, Z = 3f });

            ref var pos = ref _world.GetComponent<Position>(entity);
            pos.X = 100f;

            Assert.AreEqual(100f, _world.GetComponent<Position>(entity).X);
        }

        [Test]
        public void HasComponent_True()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            Assert.IsTrue(_world.HasComponent<Position>(entity));
        }

        [Test]
        public void HasComponent_False()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            Assert.IsFalse(_world.HasComponent<Velocity>(entity));
        }

        [Test]
        public void HasComponent_DeadEntity()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.DestroyEntity(entity);
            Assert.IsFalse(_world.HasComponent<Position>(entity));
        }

        [Test]
        public void AddComponent_TransitionsArchetype()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            var sourceArchetype = _world.Archetypes[0];
            _world.SetComponent(entity, new Position { X = 1f, Y = 2f, Z = 3f });

            _world.AddComponent(entity, new Velocity { X = 10f, Y = 0f, Z = 0f });

            Assert.IsTrue(_world.HasComponent<Position>(entity));
            Assert.IsTrue(_world.HasComponent<Velocity>(entity));

            // 기존 컴포넌트 데이터가 보존되어야 한다
            Assert.AreEqual(1f, _world.GetComponent<Position>(entity).X);
            Assert.AreEqual(10f, _world.GetComponent<Velocity>(entity).X);
            Assert.AreEqual(0, sourceArchetype.ChunkCount);
        }

        [Test]
        public void AddComponent_AlreadyHas_SetsValue()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(entity, new Position { X = 1f });

            // 이미 있는 컴포넌트 추가 → SetComponent로 동작
            _world.AddComponent(entity, new Position { X = 99f });
            Assert.AreEqual(99f, _world.GetComponent<Position>(entity).X);
        }

        [Test]
        public void RemoveComponent_TransitionsArchetype()
        {
            var entity = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            _world.SetComponent(entity, new Position { X = 5f });
            _world.SetComponent(entity, new Velocity { X = 10f });

            _world.RemoveComponent<Velocity>(entity);

            Assert.IsTrue(_world.HasComponent<Position>(entity));
            Assert.IsFalse(_world.HasComponent<Velocity>(entity));

            // Position 데이터 보존
            Assert.AreEqual(5f, _world.GetComponent<Position>(entity).X);
        }

        [Test]
        public void RemoveComponent_NotHaving_Throws()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            Assert.Throws<System.InvalidOperationException>(() =>
                _world.RemoveComponent<Velocity>(entity));
        }

        [Test]
        public void MultipleEntities_SameArchetype()
        {
            var posInfo = ComponentType.Of<Position>();
            var entities = new Entity[100];
            for (int i = 0; i < 100; i++)
            {
                entities[i] = _world.CreateEntity(posInfo);
                _world.SetComponent(entities[i], new Position { X = i });
            }

            Assert.AreEqual(100, _world.EntityCount);

            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual((float)i, _world.GetComponent<Position>(entities[i]).X);
            }
        }

        [Test]
        public void DestroyEntity_SwapBack_PreservesOthers()
        {
            var posInfo = ComponentType.Of<Position>();
            var e0 = _world.CreateEntity(posInfo);
            var e1 = _world.CreateEntity(posInfo);
            var e2 = _world.CreateEntity(posInfo);

            _world.SetComponent(e0, new Position { X = 0f });
            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            // 중간 엔티티 삭제 → swap-back 발생
            _world.DestroyEntity(e1);

            Assert.AreEqual(0f, _world.GetComponent<Position>(e0).X);
            Assert.AreEqual(2f, _world.GetComponent<Position>(e2).X);
        }

        [Test]
        public void MassCreateAndDestroy()
        {
            var posInfo = ComponentType.Of<Position>();
            var entities = new Entity[1000];

            for (int i = 0; i < 1000; i++)
                entities[i] = _world.CreateEntity(posInfo);

            Assert.AreEqual(1000, _world.EntityCount);

            // 홀수 인덱스만 삭제
            for (int i = 1; i < 1000; i += 2)
                _world.DestroyEntity(entities[i]);

            Assert.AreEqual(500, _world.EntityCount);

            // 짝수 인덱스는 아직 유효
            for (int i = 0; i < 1000; i += 2)
                Assert.IsTrue(_world.IsAlive(entities[i]));
        }

        [Test]
        public void CreateEntities_ReusedIds_DoesNotExpandEntityInfoCapacity()
        {
            using var world = new World(8);
            var posInfo = ComponentType.Of<Position>();
            var entities = new Entity[8];
            world.CreateEntities(entities, entities.Length, new[] { posInfo });

            for (int i = 0; i < 4; i++)
                world.DestroyEntity(entities[i]);

            world.CreateEntities(null, 4, new[] { posInfo });

            Assert.AreEqual(8, world.EntityInfoCapacity);
            Assert.AreEqual(8, world.EntityCount);
        }

        [Test]
        public void ArchetypeCount_TracksUniqueArchetypes()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();

            _world.CreateEntity(posInfo);          // Archetype: {Position}
            _world.CreateEntity(posInfo, velInfo);  // Archetype: {Position, Velocity}
            _world.CreateEntity(posInfo);          // 재사용

            Assert.AreEqual(2, _world.ArchetypeCount);
        }

        [Test]
        public void ArchetypeTransition_CachesInGraph()
        {
            var posInfo = ComponentType.Of<Position>();
            var velInfo = ComponentType.Of<Velocity>();

            var e1 = _world.CreateEntity(posInfo);
            var e2 = _world.CreateEntity(posInfo);

            // 두 엔티티 모두 Velocity 추가 → 두 번째는 Graph 캐시에서 O(1) 조회
            _world.AddComponent<Velocity>(e1);
            int archetypeCountBefore = _world.ArchetypeCount;
            _world.AddComponent<Velocity>(e2);
            Assert.AreEqual(archetypeCountBefore, _world.ArchetypeCount); // 새 Archetype 생성 없음
        }
    }
}
