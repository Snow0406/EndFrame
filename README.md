# EndFrame

[![Unity](https://img.shields.io/badge/Unity-6000.0%2B-000000?logo=unity&logoColor=white)](https://unity.com/)
[![C#](https://img.shields.io/badge/C%23-ECS-512BD4?logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Version](https://img.shields.io/badge/version-0.1.0-blue)](https://github.com/Snow0406/EndFrame)
[![GitHub stars](https://img.shields.io/github/stars/Snow0406/EndFrame?style=flat)](https://github.com/Snow0406/EndFrame/stargazers)

[Korean Docs](README_KR.md)

EndFrame is a lightweight, high-performance Entity Component System for Unity. It stores unmanaged components in archetype-based, cache-friendly chunks and bundles a Roslyn Source Generator that turns familiar `BurstForEach` lambdas into Burst-compiled loops.

> **Project status:** EndFrame is currently at `v0.1.0` and is under active development. Expect API changes before a stable release.

---

## Features

- **Archetype storage** — entities with the same component signature share an archetype.
- **16 KB native chunks** — component arrays are laid out contiguously and reused through a native memory pool.
- **Versioned entity handles** — recycled IDs cannot silently revive stale entity references.
- **Fast queries** — compose filters with `With<T>()` and `Without<T>()`, then iterate components by `ref`.
- **Struct callback iteration** — opt into a managed hot path without per-entity delegate dispatch or Burst restrictions.
- **Structural change cache** — add/remove transitions are cached as edges between archetypes.
- **Command Buffer** — defer create, destroy, add, remove, and set operations while a query is being iterated.
- **System lifecycle** — `OnCreate`, `OnUpdate`, and `OnDestroy` are managed by a `World`.
- **Burst Source Generator** — generate Burst-compatible chunk loops from inline `BurstForEach` lambdas.
- **Batch creation** — create many entities after a single archetype lookup.
- **Tests and sample** — runtime correctness tests and an interactive OOP/ECS/Burst comparison scene are included.

## Getting Started

### Requirements

- Unity `6000.0` or newer
- Burst `1.8.18` or newer
- Collections `2.5.1` or newer
- Mathematics `1.3.2` or newer

The package manifest declares these Unity package dependencies.

### Installation

Install the core package through Unity Package Manager:

1. Open **Window > Package Management > Package Manager**.
2. Click the **+** button in the upper-left corner.
3. Select **Install package from git URL...**.
4. Enter the following URL:

```text
https://github.com/Snow0406/EndFrame.git?path=Packages/com.endframe.core
```

5. Click **Install**.

The core package includes the `BurstForEach` Source Generator and its prebuilt Roslyn Analyzer DLL; no second package is required. You can pin a tag or commit by appending `#<tag-or-commit>` to the Git URL once releases are available.

## Quick Start

### 1. Define components

Components must be unmanaged structs.

```csharp
using Unity.Mathematics;

public struct Position
{
    public float3 Value;
}

public struct Velocity
{
    public float3 Value;
}
```

### 2. Create a system

```csharp
using EndFrame.Core.ECS;
using UnityEngine;

public sealed partial class MovementSystem : SystemBase
{
    [Query(typeof(Position), typeof(Velocity))]
    private QueryBuilder _query;

    public override void OnUpdate(World world)
    {
        float deltaTime = Time.deltaTime;

        _query.ForEach((ref Position position, ref Velocity velocity) =>
        {
            position.Value += velocity.Value * deltaTime;
        });
    }
}
```

`[Query(typeof(...))]` generates the same query initialization code as a manual `OnCreate` at compile time. It uses neither reflection nor per-frame query construction. Specify exclusions with `Without = new[] { typeof(Frozen) }`. A system using this attribute must be `partial` and cannot also declare its own `OnCreate`.

### 3. Create and update a world

```csharp
using EndFrame.Core.ECS;
using Unity.Mathematics;

using var world = new World(initialEntityCapacity: 1_000);
world.AddSystem<MovementSystem>();

var entity = world.CreateEntity(
    ComponentType.Of<Position>(),
    ComponentType.Of<Velocity>());

world.SetComponent(entity, new Position { Value = float3.zero });
world.SetComponent(entity, new Velocity { Value = new float3(1f, 0f, 0f) });

world.Update();
```

Call `World.Update()` from your preferred Unity lifecycle owner, and dispose the world when it is no longer needed. `World.Dispose()` releases all native chunk memory and invokes each system's `OnDestroy()` method.

## BurstForEach

The bundled Source Generator translates a `BurstForEach` call inside a system into a `[BurstCompile]` kernel that traverses one native chunk-descriptor array. The World persistently caches descriptors by query key and rebuilds them only after structural changes such as creating or destroying entities or adding or removing components. `BurstForEachParallel` runs the same descriptors through `IJobParallelFor`.

```csharp
using EndFrame.Core.ECS;
using UnityEngine;

public sealed partial class BurstMovementSystem : SystemBase
{
    [Query(typeof(Position), typeof(Velocity))]
    private QueryBuilder _query;

    public override void OnUpdate(World world)
    {
        float deltaTime = Time.deltaTime;

        _query.BurstForEach((ref Position position, ref Velocity velocity) =>
        {
            position.Value += velocity.Value * deltaTime;
        });
    }
}
```

Use the explicit parallel API when chunks do not perform shared writes:

```csharp
_query.BurstForEachParallel((ref Position position, ref Velocity velocity) =>
{
    position.Value += velocity.Value * deltaTime;
});
```

`BurstForEachParallel` completes its job before returning, preserving the current sequential system order. Do not perform structural changes or shared-container writes during the parallel iteration. An asmdef that uses the Burst APIs must reference both `Unity.Burst` and `Unity.Collections`.

The current generator expects:

- A `partial` class derived from `SystemBase`.
- The call to be inside the overridden `OnUpdate(World)` method.
- An inline, parenthesized lambda.
- Unmanaged component types and unmanaged captured local variables.
- Instance fields to be copied into local variables before the lambda.
- Up to four queried components per generated `BurstForEach` call.

If generated code is unavailable, the runtime `BurstForEach` and `BurstForEachParallel` APIs fall back to the managed `ForEach` implementation so the same logic remains executable. In that case, the `BurstForEachParallel` fallback runs sequentially on the current thread and does not schedule a parallel job.

### Low-level Burst chunk descriptors

For users building custom jobs, EndFrame exposes `BurstChunkRange` and two descriptor APIs. The query must include every component requested by the descriptor through `With<T>()`.

- `GetBurstChunkRanges(...)` borrows an `Allocator.Persistent` array owned and cached by the World for the query key. Do not dispose the returned array, and retrieve it again after a structural change.
- `CreateBurstChunkRanges(..., Allocator)` creates a caller-owned array that must be disposed after use. Owning the array does not keep its pointers or copied `EntityCount` values valid across World structural changes.
- Both APIs accept one to four component IDs. They populate `Component0` through `Component3` in argument order, while `EntityArray` is populated only when `includeEntity: true`.
- Do not create or destroy entities, or add or remove components, while descriptors from either API are in use. They are also invalid after `World.Dispose()`.

```csharp
using Unity.Collections;

int positionId = ComponentType.Of<Position>().Id;

// Borrowed from the World cache: do not dispose
var borrowed = _query.GetBurstChunkRanges(positionId, includeEntity: false);

// Caller-owned array: disposal is required
using var owned = _query.CreateBurstChunkRanges(
    positionId, includeEntity: false, Allocator.TempJob);
```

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

## Queries

Queries match every archetype containing all `With<T>()` components and none of the `Without<T>()` components.

Create and reuse a `QueryBuilder` outside the update loop, such as in `OnCreate`. A cached query incrementally discovers archetypes created later, so it does not need to be rebuilt.

```csharp
var query = world.CreateQuery()
    .With<Position>()
    .With<Velocity>()
    .Without<Frozen>();

int movingEntityCount = query.Count();

query.ForEach((Entity entity, ref Position position, ref Velocity velocity) =>
{
    // Entity is optional; component references modify storage in place.
});
```

Managed delegate `ForEach` overloads support one to four components. Low-level chunk iteration APIs are also available for advanced use cases.

### Choosing an iteration API

EndFrame provides four explicit iteration paths. It does not dynamically convert a delegate call into a struct or Burst callback at runtime.

| API | Use it when | Tradeoff |
| --- | --- | --- |
| `ForEach(delegate)` | Convenience and captured managed state matter most | Invokes a managed delegate for every entity |
| `ForEach<T..., TAction>(ref action)` | A managed query is a measured hot path but Burst restrictions are unsuitable | Requires a callback struct and explicit generic arguments |
| `BurstForEach` | The callback satisfies the Source Generator and Burst restrictions | Fastest optimization path, but supports a narrower set of code |
| `BurstForEachParallel` | Chunks do not write shared data and benefit from parallel execution | Completes its `IJobParallelFor` before returning and falls back sequentially without generated code |

Implement `IQueryAction` to use the struct callback path. The callback is passed by `ref`, so fields can provide inputs and retain accumulated results after iteration.

```csharp
public struct MoveAction : IQueryAction<Position, Velocity>
{
    public float DeltaTime;
    public int ProcessedCount;

    public void Execute(ref Position position, ref Velocity velocity)
    {
        position.Value += velocity.Value * DeltaTime;
        ProcessedCount++;
    }
}

var move = new MoveAction { DeltaTime = deltaTime };
query.ForEach<Position, Velocity, MoveAction>(ref move);

Debug.Log($"Updated {move.ProcessedCount} entities");
```

The component types remain `unmanaged`, while `TAction` only needs to be a `struct`; it does not have to satisfy Burst's unmanaged callback restrictions. For callbacks that also need the entity handle, implement `IQueryEntityAction<T...>` and call `ForEachEntity<T..., TAction>(ref action)`. Struct callbacks support up to four components, or up to three when the entity handle is included.

This path removes the delegate dispatch barrier and gives Mono or IL2CPP a type-specialized call site. It enables inlining and further optimization but does not guarantee automatic vectorization; use `BurstForEach` when Burst-compatible vectorized code is required.

## Structural Changes

Adding or removing a component moves an entity to the matching archetype. Use a `CommandBuffer` when structural changes must be requested during iteration.

```csharp
var commands = new CommandBuffer();

world.CreateQuery().With<Health>()
    .ForEach((Entity entity, ref Health health) =>
    {
        if (health.Value <= 0)
            commands.DestroyEntity(entity);
    });

commands.Playback(world);
commands.Clear();
```

Deferred entities returned by `CommandBuffer.CreateEntity()` can be referenced by later commands in the same buffer and are resolved during playback.

`CommandBuffer.CreateEntity` provides dedicated overloads for zero to three components, avoiding a per-command `params` array while recording repeated commands. Four or more components, or a runtime array, use the `params ComponentInfo[]` overload.

```csharp
var deferred = commands.CreateEntity(
    ComponentType.Of<Position>(),
    ComponentType.Of<Velocity>());

commands.SetComponent(deferred, new Position());
commands.SetComponent(deferred, new Velocity());
```

## Architecture

```text
World
├── EntityIdPool             # ID allocation, recycling, and version checks
├── ComponentType            # unmanaged type metadata registry
├── Archetype Map            # component mask -> archetype
│   └── Archetype
│       └── Chunk(s)         # 16 KB native SoA storage blocks
├── QueryBuilder             # With/Without matching and delegate/struct ref iteration
├── CommandBuffer            # deferred structural changes
└── SystemBase[]             # sequential system lifecycle

BurstForEach call
└── Roslyn Source Generator
    ├── generated chunk traversal
    └── generated Burst kernel
```

### Archetype transitions

When a component is added or removed, EndFrame copies the shared component data into the destination archetype and removes the source row with swap-back. The transition and its component mapping are cached, making repeated changes between the same component signatures cheaper.

### Memory model

Each archetype calculates how many entities fit in a 16 KB block from the entity handle and component sizes. Chunks store an entity array followed by a contiguous array for each component type. Empty blocks are returned to the world's pool and all allocated native memory is released when the world is disposed.

## Bounce Benchmark Sample

The repository includes an interactive scene that compares three implementations of the same bouncing-ball workload:

- GameObject + Rigidbody (`OOP`)
- EndFrame managed query iteration (`ECS`)
- EndFrame generated Burst iteration (`Burst`)

Open the project with Unity `6000.3.6f1`, then open:

```text
Assets/Samples/BounceBenchmark/Scenes/BounceBenchmark.unity
```

Alternatively, regenerate the scene from **EndFrame > Setup Bounce Benchmark Scene**. Enter Play Mode, select a mode, and use the logarithmic slider to test between 100 and 500,000 entities. The overlay reports the active entity count, FPS, and frame time.

> Benchmark results vary by hardware, Unity version, build configuration, safety checks, and Editor overhead. Measure a Player build on your target platform before drawing conclusions.

## Project Structure

```text
Packages/
└── com.endframe.core/
    ├── Runtime/
    │   ├── ECS/               # World, entities, archetypes, chunks, queries
    │   └── Memory/            # native allocation and 16 KB block pool
    ├── SourceGen~/            # Roslyn generator source and build project
    ├── EndFrame.SourceGen.dll # bundled Unity Roslyn Analyzer binary
    └── Tests/Runtime/         # correctness tests

Assets/Samples/
└── BounceBenchmark/           # OOP vs ECS vs Burst interactive sample
```

## Testing

Open **Window > General > Test Runner** and run the Edit Mode test assemblies:

- `EndFrame.Core.Tests`

The suite covers runtime correctness. Use the interactive Bounce Benchmark sample for local performance exploration, and measure a Player build on your target platform before drawing conclusions.

### Rebuilding the Source Generator

The package ships with a prebuilt Analyzer DLL. Contributors can rebuild it from the bundled project:

```powershell
dotnet build "Packages/com.endframe.core/SourceGen~/EndFrame.SourceGen.csproj" -c Release
```

The Release build writes `EndFrame.SourceGen.dll` to the `com.endframe.core` package root, where Unity imports it with the `RoslynAnalyzer` label.

## Current Limitations

- Components must satisfy C#'s `unmanaged` constraint.
- Component masks currently support up to 256 distinct component types.
- Systems execute sequentially; there is no scheduler or job dependency graph yet.
- Structural changes are not supported directly during query iteration; use `CommandBuffer`.
- Generated Burst iteration currently supports up to four components and the syntax described above.
- EndFrame is an experimental `0.x` API and is not yet covered by semantic-versioning stability guarantees.

## Contributing

Issues, bug reports, benchmark reproductions, and pull requests are welcome. When contributing, please include tests for behavior changes and describe the Unity version and target platform used for performance claims.

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

Made with ♥ by hy
