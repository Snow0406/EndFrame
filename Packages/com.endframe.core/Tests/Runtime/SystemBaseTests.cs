using NUnit.Framework;
using EndFrame.Core.ECS;

namespace EndFrame.Core.Tests
{
    // 테스트용 시스템
    public class MovementSystem : SystemBase
    {
        public int CreateCount;
        public int UpdateCount;
        public int DestroyCount;

        public override void OnCreate(World world) => CreateCount++;
        public override void OnUpdate(World world)
        {
            UpdateCount++;
            world.CreateQuery().With<Position>().With<Velocity>()
                .ForEach((ref Position pos, ref Velocity vel) =>
                {
                    pos.X += vel.X;
                    pos.Y += vel.Y;
                    pos.Z += vel.Z;
                });
        }
        public override void OnDestroy() => DestroyCount++;
    }

    public class HealthSystem : SystemBase
    {
        public int UpdateCount;
        public override void OnUpdate(World world)
        {
            UpdateCount++;
        }
    }

    public sealed partial class AttributeQuerySystem : SystemBase
    {
        [Query(
            typeof(Position),
            typeof(Velocity),
            Without = new[] { typeof(Health) })]
        private QueryBuilder _moving;

        [Query(typeof(Health))]
        private QueryBuilder _healthy;

        public int MovingCount => _moving.Count();
        public int HealthyCount => _healthy.Count();

        public override void OnUpdate(World world) { }
    }

    [TestFixture]
    public class SystemBaseTests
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
        public void AddSystem_CallsOnCreate()
        {
            var system = _world.AddSystem<MovementSystem>();
            Assert.AreEqual(1, system.CreateCount);
        }

        [Test]
        public void Update_CallsOnUpdate()
        {
            var system = _world.AddSystem<MovementSystem>();
            _world.Update();
            Assert.AreEqual(1, system.UpdateCount);
            _world.Update();
            Assert.AreEqual(2, system.UpdateCount);
        }

        [Test]
        public void Dispose_CallsOnDestroy()
        {
            var system = _world.AddSystem<MovementSystem>();
            _world.Dispose();
            Assert.AreEqual(1, system.DestroyCount);
        }

        [Test]
        public void MultipleSystems_ExecuteInOrder()
        {
            var moveSys = _world.AddSystem<MovementSystem>();
            var healthSys = _world.AddSystem<HealthSystem>();

            _world.Update();
            Assert.AreEqual(1, moveSys.UpdateCount);
            Assert.AreEqual(1, healthSys.UpdateCount);
        }

        [Test]
        public void QueryAttribute_InitializesWithAndWithoutFilters()
        {
            _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>(),
                ComponentType.Of<Health>());
            _world.CreateEntity(ComponentType.Of<Health>());

            var system = _world.AddSystem<AttributeQuerySystem>();

            Assert.AreEqual(1, system.MovingCount);
            Assert.AreEqual(2, system.HealthyCount);
        }

        [Test]
        public void MovementSystem_UpdatesPositions()
        {
            _world.AddSystem<MovementSystem>();

            var entity = _world.CreateEntity(
                ComponentType.Of<Position>(),
                ComponentType.Of<Velocity>());
            _world.SetComponent(entity, new Position { X = 0f, Y = 0f, Z = 0f });
            _world.SetComponent(entity, new Velocity { X = 1f, Y = 2f, Z = 3f });

            _world.Update();

            var pos = _world.GetComponent<Position>(entity);
            Assert.AreEqual(1f, pos.X);
            Assert.AreEqual(2f, pos.Y);
            Assert.AreEqual(3f, pos.Z);

            _world.Update();

            pos = _world.GetComponent<Position>(entity);
            Assert.AreEqual(2f, pos.X);
            Assert.AreEqual(4f, pos.Y);
            Assert.AreEqual(6f, pos.Z);
        }

        [Test]
        public void System_IgnoresNonMatchingEntities()
        {
            _world.AddSystem<MovementSystem>();

            // Position만 있는 엔티티 — MovementSystem은 무시해야 함
            var e1 = _world.CreateEntity(ComponentType.Of<Position>());
            _world.SetComponent(e1, new Position { X = 10f });

            _world.Update();

            // 변경 없어야 함
            Assert.AreEqual(10f, _world.GetComponent<Position>(e1).X);
        }
    }
}
