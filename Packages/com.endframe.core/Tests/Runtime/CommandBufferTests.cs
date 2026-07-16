using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class CommandBufferTests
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
        public void CreateEntity_Playback()
        {
            var buffer = new CommandBuffer();
            buffer.CreateEntity(ComponentType.Of<Position>());
            buffer.CreateEntity(ComponentType.Of<Position>(), ComponentType.Of<Velocity>());

            Assert.AreEqual(0, _world.EntityCount);

            buffer.Playback(_world);
            Assert.AreEqual(2, _world.EntityCount);
        }

        [Test]
        public void CreateEntity_ZeroToFourComponents_Playback()
        {
            var buffer = new CommandBuffer();
            var position = ComponentType.Of<Position>();
            var velocity = ComponentType.Of<Velocity>();
            var health = ComponentType.Of<Health>();
            var tag = ComponentType.Of<Tag>();

            buffer.CreateEntity();
            buffer.CreateEntity(position);
            buffer.CreateEntity(position, velocity);
            buffer.CreateEntity(position, velocity, health);
            buffer.CreateEntity(position, velocity, health, tag);

            buffer.Playback(_world);

            Assert.AreEqual(5, _world.EntityCount);
            Assert.AreEqual(5, _world.ArchetypeCount);
        }

        [Test]
        public void CreateEntity_DynamicArray_IsOwnedByBuffer()
        {
            var position = ComponentType.Of<Position>();
            var velocity = ComponentType.Of<Velocity>();
            var health = ComponentType.Of<Health>();
            var tag = ComponentType.Of<Tag>();
            var componentTypes = new[] { position, velocity, health, tag };
            var buffer = new CommandBuffer();

            buffer.CreateEntity(componentTypes);
            componentTypes[0] = tag;
            buffer.Playback(_world);

            Assert.AreEqual(1, _world.EntityCount);
            Assert.AreEqual(1, _world.ArchetypeCount);
            var archetype = _world.Archetypes[0];
            Assert.IsTrue(archetype.Mask.Has(position.Id));
            Assert.IsTrue(archetype.Mask.Has(velocity.Id));
            Assert.IsTrue(archetype.Mask.Has(health.Id));
            Assert.IsTrue(archetype.Mask.Has(tag.Id));
        }

        [Test]
        public void DestroyEntity_Playback()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());

            var buffer = new CommandBuffer();
            buffer.DestroyEntity(entity);
            buffer.Playback(_world);

            Assert.AreEqual(0, _world.EntityCount);
            Assert.IsFalse(_world.IsAlive(entity));
        }

        [Test]
        public void AddComponent_Playback()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(entity, new Position { X = 5f });

            var buffer = new CommandBuffer();
            buffer.AddComponent(entity, new Velocity { X = 10f });
            buffer.Playback(_world);

            Assert.IsTrue(_world.HasComponent<Velocity>(entity));
            Assert.AreEqual(10f, _world.GetComponent<Velocity>(entity).X);
            // 기존 컴포넌트 보존
            Assert.AreEqual(5f, _world.GetComponent<Position>(entity).X);
        }

        [Test]
        public void RemoveComponent_Playback()
        {
            var entity = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            var buffer = new CommandBuffer();
            buffer.RemoveComponent<Velocity>(entity);
            buffer.Playback(_world);

            Assert.IsTrue(_world.HasComponent<Position>(entity));
            Assert.IsFalse(_world.HasComponent<Velocity>(entity));
        }

        [Test]
        public void SetComponent_Playback()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());

            var buffer = new CommandBuffer();
            buffer.SetComponent(entity, new Position { X = 42f, Y = 43f, Z = 44f });
            buffer.Playback(_world);

            var pos = _world.GetComponent<Position>(entity);
            Assert.AreEqual(42f, pos.X);
            Assert.AreEqual(43f, pos.Y);
            Assert.AreEqual(44f, pos.Z);
        }

        [Test]
        public void Playback_OrderIsPreserved()
        {
            var buffer = new CommandBuffer();
            var deferred = buffer.CreateEntity(ComponentType.Of<Position>());
            buffer.SetComponent(deferred, new Position { X = 99f });
            buffer.Playback(_world);

            Assert.AreEqual(1, _world.EntityCount);
            // Deferred entity에 대한 SetComponent가 실행되었는지 확인
            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });
            Assert.AreEqual(99f, sum);
        }

        [Test]
        public void Playback_ConsecutiveSameSignature_ResolvesEntireBatch()
        {
            var buffer = new CommandBuffer();
            var position = ComponentType.Of<Position>();
            var first = buffer.CreateEntity(position);
            var second = buffer.CreateEntity(position);
            var third = buffer.CreateEntity(position);
            buffer.SetComponent(first, new Position { X = 1f });
            buffer.SetComponent(second, new Position { X = 2f });
            buffer.SetComponent(third, new Position { X = 3f });
            buffer.DestroyEntity(second);

            buffer.Playback(_world);

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });
            Assert.AreEqual(2, _world.EntityCount);
            Assert.AreEqual(4f, sum);
        }

        [Test]
        public void Playback_NonCreateCommand_BreaksCreateBatch()
        {
            var buffer = new CommandBuffer();
            var position = ComponentType.Of<Position>();
            var first = buffer.CreateEntity(position);
            buffer.SetComponent(first, new Position { X = 4f });
            var second = buffer.CreateEntity(position);
            buffer.SetComponent(second, new Position { X = 8f });

            buffer.Playback(_world);

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });
            Assert.AreEqual(2, _world.EntityCount);
            Assert.AreEqual(12f, sum);
        }

        [Test]
        public void Playback_DifferentSignature_BreaksCreateBatch()
        {
            var buffer = new CommandBuffer();
            var position = ComponentType.Of<Position>();
            var velocity = ComponentType.Of<Velocity>();
            var first = buffer.CreateEntity(position);
            var middle = buffer.CreateEntity(velocity);
            var last = buffer.CreateEntity(position);
            buffer.SetComponent(first, new Position { X = 3f });
            buffer.SetComponent(middle, new Velocity { X = 5f });
            buffer.SetComponent(last, new Position { X = 7f });

            buffer.Playback(_world);

            float positionSum = 0;
            float velocitySum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { positionSum += pos.X; });
            _world.CreateQuery().With<Velocity>()
                .ForEach((ref Velocity vel) => { velocitySum += vel.X; });
            Assert.AreEqual(3, _world.EntityCount);
            Assert.AreEqual(10f, positionSum);
            Assert.AreEqual(5f, velocitySum);
        }

        [Test]
        public void CreateEntity_FirstDeferredHandle_DoesNotEqualNull()
        {
            var buffer = new CommandBuffer();

            var deferred = buffer.CreateEntity();

            Assert.AreNotEqual(Entity.Null, deferred);
            Assert.AreEqual(-2, deferred.Id);
        }

        [Test]
        public void EntityNull_DoesNotResolveToFirstDeferredEntity()
        {
            var buffer = new CommandBuffer();
            buffer.CreateEntity(ComponentType.Of<Position>());
            buffer.SetComponent(Entity.Null, new Position { X = 77f });

            buffer.Playback(_world);

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });
            Assert.AreEqual(0f, sum);
        }

        [Test]
        public void Clear_StaleDeferredHandle_DoesNotResolveInNextGeneration()
        {
            var buffer = new CommandBuffer();
            var stale = buffer.CreateEntity(ComponentType.Of<Position>());
            buffer.Clear();

            var current = buffer.CreateEntity(ComponentType.Of<Position>());
            Assert.AreEqual(stale.Id, current.Id);
            Assert.AreNotEqual(stale.Version, current.Version);
            buffer.SetComponent(stale, new Position { X = 88f });

            buffer.Playback(_world);

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });
            Assert.AreEqual(0f, sum);
        }

        [Test]
        public void Clear_ResetsBuffer()
        {
            var buffer = new CommandBuffer();
            buffer.CreateEntity(ComponentType.Of<Position>());
            Assert.AreEqual(1, buffer.CommandCount);

            buffer.Clear();
            Assert.AreEqual(0, buffer.CommandCount);

            buffer.Playback(_world);
            Assert.AreEqual(0, _world.EntityCount);
        }

        [Test]
        public void DestroyEntity_AlreadyDead_NoThrow()
        {
            var entity = _world.CreateEntity(ComponentType.Of<Position>());
            _world.DestroyEntity(entity);

            var buffer = new CommandBuffer();
            buffer.DestroyEntity(entity);
            Assert.DoesNotThrow(() => buffer.Playback(_world));
        }

        [Test]
        public void ForEach_SafeWithCommandBuffer()
        {
            // ForEach 도중 CommandBuffer에 명령을 쌓고, 이후 Playback
            for (int i = 0; i < 5; i++)
            {
                var e = _world.CreateEntity(ComponentType.Of<Position>());
                _world.SetComponent(e, new Position { X = i });
            }

            var buffer = new CommandBuffer();
            _world.CreateQuery().With<Position>()
                .ForEach((Entity entity, ref Position pos) =>
                {
                    if (pos.X > 2f)
                        buffer.DestroyEntity(entity);
                });

            buffer.Playback(_world);
            Assert.AreEqual(3, _world.EntityCount); // 0, 1, 2 만 생존
        }
    }
}
