# EndFrame Core

EndFrame is a lightweight, high-performance archetype Entity Component System for Unity. It stores unmanaged components in cache-friendly native chunks and includes a Roslyn Source Generator for Burst-compiled query iteration.

## Requirements

- Unity 6000.0 or newer
- Burst 1.8.18 or newer
- Collections 2.5.1 or newer
- Mathematics 1.3.2 or newer

The package manifest declares these dependencies.

## Installation

In Unity Package Manager, select **Install package from git URL...** and enter:

```text
https://github.com/Snow0406/EndFrame.git?path=Packages/com.endframe.core
```

Pin a release by appending a tag or commit, for example `#v0.1.0`.

## Quick start

Components must be unmanaged structs.

```csharp
using EndFrame.Core.ECS;
using Unity.Mathematics;

public struct Position
{
    public float3 Value;
}

public struct Velocity
{
    public float3 Value;
}

public static class Example
{
    public static void Run()
    {
        using var world = new World();

        var entity = world.CreateEntity(
            ComponentType.Of<Position>(),
            ComponentType.Of<Velocity>());

        world.SetComponent(entity, new Position { Value = float3.zero });
        world.SetComponent(entity, new Velocity { Value = new float3(1f, 0f, 0f) });

        world.CreateQuery()
            .With<Position>()
            .With<Velocity>()
            .ForEach((ref Position position, ref Velocity velocity) =>
            {
                position.Value += velocity.Value;
            });
    }
}
```

`BurstForEach` and `BurstForEachParallel` are available for compatible inline lambdas inside a `partial` `SystemBase` implementation. The bundled Analyzer DLL generates the Burst kernels automatically.

System queries can be initialized without a manual `OnCreate`:

```csharp
public sealed partial class MovementSystem : SystemBase
{
    [Query(typeof(Position), typeof(Velocity))]
    private QueryBuilder _moving;

    public override void OnUpdate(World world)
    {
        _moving.ForEach((ref Position position, ref Velocity velocity) =>
        {
            position.Value += velocity.Value;
        });
    }
}
```

`QueryAttribute` emits the same direct `CreateQuery().With<T>().Without<T>()` chain as a manual `OnCreate`; it performs no runtime reflection. Add exclusions with `Without = new[] { typeof(Disabled) }`. The containing system must be `partial` and must not declare another `OnCreate`.

## Benchmarks

The following results are medians from the Unity Performance Test Framework. Lower is better.

### Iteration

Each test updates every matching entity in a world containing one million entities.

| Components | EndFrame (Managed) | EndFrame (Burst) | EndFrame (Burst Parallel) | Arch 2.1.0 | LeoECS Lite 2025.4.22 |
|---|---:|---:|---:|---:|---:|
| 1 component | 2.61 ms | 0.36 ms | **0.08 ms** | 4.59 ms | 5.80 ms |
| 2 components | 3.26 ms | **0.42 ms** | — | 5.47 ms | 10.96 ms |
| 3 components | 3.85 ms | **1.75 ms** | — | 6.12 ms | 17.56 ms |

EndFrame Burst results use source-generated Burst kernels. Arch and LeoECS Lite results use their standard managed iteration APIs. Parallel Burst results have currently been measured only for the single-component query.

### Structural operations

| Scenario | EndFrame | Arch 2.1.0 | LeoECS Lite 2025.4.22 |
|---|---:|---:|---:|
| Create 1M entities, 1 component | 76.55 ms | 170.50 ms | **65.25 ms** |
| Create 1M entities, 3 components | **85.77 ms** | 179.43 ms | 151.40 ms |
| Add a component to 100K entities | 18.78 ms | 29.26 ms | **9.77 ms** |
| Destroy 500K entities | 53.26 ms | 101.50 ms | **27.13 ms** |

Measured on July 16, 2026 in Play Mode using Unity 6000.3.6f1, Windows 11, an AMD Ryzen 7 5800X, the Mono scripting backend, and the Windows Editor. These numbers are a comparative snapshot, not a guarantee of performance on other hardware or in player builds. Structural-operation tests include world setup and teardown as implemented by each benchmark; LeoECS Lite uses sparse-set component pools rather than archetype transitions.

## Documentation and support

See the [repository README](https://github.com/Snow0406/EndFrame#readme) for query APIs, command buffers, system lifecycle, Burst restrictions, architecture, samples, and contribution guidance.

## License

EndFrame Core is available under the MIT License. See [LICENSE.md](LICENSE.md).
