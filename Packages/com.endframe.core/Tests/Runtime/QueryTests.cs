using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public class QueryTests
    {
        private struct CountAndOffsetAction : IQueryAction<Position>
        {
            public float Offset;
            public int Count;

            public void Execute(ref Position position)
            {
                position.X += Offset;
                Count++;
            }
        }

        private struct MoveAction : IQueryAction<Position, Velocity>
        {
            public float DeltaTime;

            public void Execute(ref Position position, ref Velocity velocity)
            {
                position.X += velocity.X * DeltaTime;
            }
        }

        private struct StructPosition4 { public float X; }
        private struct StructVelocity4 { public float X; }
        private struct StructHealth4 { public int Current; }
        private struct StructTag4 { public int Value; }

        private struct DamageAction : IQueryAction<StructPosition4, StructVelocity4, StructHealth4>
        {
            public void Execute(ref StructPosition4 position, ref StructVelocity4 velocity,
                ref StructHealth4 health)
            {
                position.X += velocity.X;
                health.Current--;
            }
        }

        private struct FourComponentAction :
            IQueryAction<StructPosition4, StructVelocity4, StructHealth4, StructTag4>
        {
            public int Count;

            public void Execute(ref StructPosition4 position, ref StructVelocity4 velocity,
                ref StructHealth4 health, ref StructTag4 tag)
            {
                Count++;
            }
        }

        private struct CaptureEntityAction : IQueryEntityAction<Position, Velocity, Health>
        {
            public Entity Entity;

            public void Execute(Entity entity, ref Position position, ref Velocity velocity, ref Health health)
            {
                Entity = entity;
            }
        }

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
        public void ForEach_SingleComponent()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });

            Assert.AreEqual(3f, sum);
        }

        [Test]
        public void ForEach_TwoComponents()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(e, new Position { X = 10f });
            _world.SetComponent(e, new Velocity { X = 5f });

            _world.CreateQuery().With<Position>().With<Velocity>()
                .ForEach((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X;
                });

            Assert.AreEqual(15f, _world.GetComponent<Position>(e).X);
        }

        [Test]
        public void ForEach_ThreeComponents()
        {
            var e = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>());
            _world.SetComponent(e, new Position { X = 1f });
            _world.SetComponent(e, new Velocity { X = 2f });
            _world.SetComponent(e, new Health { Current = 100, Max = 100 });

            int healthSum = 0;
            _world.CreateQuery().With<Position>().With<Velocity>().With<Health>()
                .ForEach((ref Position pos, ref Velocity vel, ref Health hp) =>
                {
                    healthSum += hp.Current;
                });

            Assert.AreEqual(100, healthSum);
        }

        [Test]
        public void ForEach_WithEntity()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 42f });

            Entity capturedEntity = Entity.Null;
            _world.CreateQuery().With<Position>()
                .ForEach((Entity entity, ref Position pos) =>
                {
                    capturedEntity = entity;
                });

            Assert.AreEqual(e1, capturedEntity);
        }

        [Test]
        public void Without_ExcludesMatching()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            float sum = 0;
            _world.CreateQuery().With<Position>().Without<Velocity>()
                .ForEach((ref Position pos) => { sum += pos.X; });

            // e2는 Velocity가 있으므로 제외, e1만 순회
            Assert.AreEqual(1f, sum);
        }

        [Test]
        public void Count_ReturnsCorrectNumber()
        {
            _world.CreateEntity(ComponentType.Of<Position>());
            _world.CreateEntity(ComponentType.Of<Position>());
            _world.CreateEntity(ComponentType.Of<Velocity>());

            var count = _world.CreateQuery().With<Position>().Count();
            Assert.AreEqual(2, count);
        }

        [Test]
        public void ForEach_EmptyResult()
        {
            int iterations = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { iterations++; });

            Assert.AreEqual(0, iterations);
        }

        [Test]
        public void ForEach_MultipleArchetypesMatch()
        {
            // {Position} 과 {Position, Velocity} 둘 다 With<Position>에 매칭
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            float sum = 0;
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { sum += pos.X; });

            Assert.AreEqual(3f, sum); // 두 Archetype 모두 순회
        }

        [Test]
        public void ForEach_ModifiesComponentInPlace()
        {
            var entities = new Entity[100];
            for (int i = 0; i < 100; i++)
            {
                entities[i] = _world.CreateEntity(ComponentType.Of<Position>());
                _world.SetComponent(entities[i], new Position { X = i });
            }

            // 모든 Position.X에 10 더하기
            _world.CreateQuery().With<Position>()
                .ForEach((ref Position pos) => { pos.X += 10f; });

            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual(i + 10f, _world.GetComponent<Position>(entities[i]).X);
            }
        }

        [Test]
        public void StructForEach_SingleComponent_PreservesActionState()
        {
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            var e2 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 1f });
            _world.SetComponent(e2, new Position { X = 2f });

            var action = new CountAndOffsetAction { Offset = 10f };
            _world.CreateQuery().With<Position>()
                .ForEach<Position, CountAndOffsetAction>(ref action);

            Assert.AreEqual(2, action.Count);
            Assert.AreEqual(11f, _world.GetComponent<Position>(e1).X);
            Assert.AreEqual(12f, _world.GetComponent<Position>(e2).X);
        }

        [Test]
        public void StructForEach_TwoComponents_ModifiesComponents()
        {
            var entity = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(entity, new Position { X = 1f });
            _world.SetComponent(entity, new Velocity { X = 4f });

            var action = new MoveAction { DeltaTime = 0.5f };
            _world.CreateQuery().With<Position>().With<Velocity>()
                .ForEach<Position, Velocity, MoveAction>(ref action);

            Assert.AreEqual(3f, _world.GetComponent<Position>(entity).X);
        }

        [Test]
        public void StructForEach_ThreeAndFourComponentOverloads()
        {
            var entity = _world.CreateEntity(
                ComponentType.Of<StructPosition4>(),
                ComponentType.Of<StructVelocity4>(),
                ComponentType.Of<StructHealth4>(),
                ComponentType.Of<StructTag4>());
            _world.SetComponent(entity, new StructPosition4 { X = 0f });
            _world.SetComponent(entity, new StructVelocity4 { X = 2f });
            _world.SetComponent(entity, new StructHealth4 { Current = 10 });

            var damage = new DamageAction();
            _world.CreateQuery().With<StructPosition4>().With<StructVelocity4>().With<StructHealth4>()
                .ForEach<StructPosition4, StructVelocity4, StructHealth4, DamageAction>(ref damage);

            var count = new FourComponentAction();
            _world.CreateQuery().With<StructPosition4>().With<StructVelocity4>()
                .With<StructHealth4>().With<StructTag4>()
                .ForEach<StructPosition4, StructVelocity4, StructHealth4, StructTag4,
                    FourComponentAction>(ref count);

            Assert.AreEqual(2f, _world.GetComponent<StructPosition4>(entity).X);
            Assert.AreEqual(9, _world.GetComponent<StructHealth4>(entity).Current);
            Assert.AreEqual(1, count.Count);
        }

        [Test]
        public void StructForEachEntity_ReceivesEntity()
        {
            var entity = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>());

            var action = new CaptureEntityAction();
            _world.CreateQuery().With<Position>().With<Velocity>().With<Health>()
                .ForEachEntity<Position, Velocity, Health, CaptureEntityAction>(ref action);

            Assert.AreEqual(entity, action.Entity);
        }

        [Test]
        public void CachedQuery_DiscoversArchetypesCreatedAfterInitialRefresh()
        {
            var query = _world.CreateQuery().With<Position>();
            Assert.AreEqual(0, query.Count());

            _world.CreateEntity(ComponentType.Of<Position>());
            _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            Assert.AreEqual(2, query.Count());
            Assert.AreEqual(2, query.Count());
        }

        [Test]
        public void CachedQuery_TracksEntitiesAddedToExistingArchetype()
        {
            _world.CreateEntity(ComponentType.Of<Position>());
            var query = _world.CreateQuery().With<Position>();
            Assert.AreEqual(1, query.Count());

            _world.CreateEntity(ComponentType.Of<Position>());

            Assert.AreEqual(2, query.Count());
        }

        [Test]
        public void CachedQuery_RebuildsMatchesWhenConditionChanges()
        {
            _world.CreateEntity(ComponentType.Of<Position>());
            _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            var query = _world.CreateQuery().With<Position>();
            Assert.AreEqual(2, query.Count());

            query.With<Velocity>();

            Assert.AreEqual(1, query.Count());
        }

        [Test]
        public void CachedQuery_RebuildsMatchesWhenWithoutConditionChanges()
        {
            _world.CreateEntity(ComponentType.Of<Position>());
            _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());

            var query = _world.CreateQuery().With<Position>();
            Assert.AreEqual(2, query.Count());

            query.Without<Velocity>();

            Assert.AreEqual(1, query.Count());
        }

    }
}
