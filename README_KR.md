# EndFrame

[![Unity](https://img.shields.io/badge/Unity-6000.0%2B-000000?logo=unity&logoColor=white)](https://unity.com/)
[![C#](https://img.shields.io/badge/C%23-ECS-512BD4?logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Version](https://img.shields.io/badge/version-0.1.0-blue)](https://github.com/Snow0406/EndFrame)
[![GitHub stars](https://img.shields.io/github/stars/Snow0406/EndFrame?style=flat)](https://github.com/Snow0406/EndFrame/stargazers)

[English](README.md)

EndFrame은 Unity를 위한 가볍고 고성능인 Entity Component System입니다. 
언매니지드 컴포넌트를 아키타입 기반의 캐시 친화적인 청크에 저장하며, 
익숙한 `BurstForEach` 람다를 Burst 컴파일 루프로 변환하는 Roslyn Source Generator를 패키지에 함께 제공합니다.

> **프로젝트 상태:** EndFrame은 현재 `v0.1.0`이며 활발히 개발 중입니다. 안정 버전 출시 전까지 API가 변경될 수 있습니다.

---

## 주요 기능

- **아키타입 스토리지** — 동일한 컴포넌트 구성을 가진 엔티티가 하나의 아키타입을 공유합니다.
- **16 KB 네이티브 청크** — 컴포넌트 배열을 연속적으로 배치하고 네이티브 메모리 풀을 통해 재사용합니다.
- **버전이 지정된 엔티티 핸들** — ID가 재사용되더라도 오래된 엔티티 참조가 다시 유효해지는 것을 방지합니다.
- **빠른 쿼리** — `With<T>()`와 `Without<T>()`로 필터를 구성하고 컴포넌트를 `ref`로 순회합니다.
- **struct 콜백 순회** — 엔티티별 delegate 호출이나 Burst 제약 없이 관리형 hot path를 명시적으로 선택할 수 있습니다.
- **구조 변경 캐시** — 컴포넌트 추가 및 제거 전환을 아키타입 간의 엣지로 캐싱합니다.
- **Command Buffer** — 쿼리를 순회하는 동안 생성, 삭제, 추가, 제거 및 값 설정 작업을 지연할 수 있습니다.
- **시스템 생명주기** — `World`가 `OnCreate`, `OnUpdate`, `OnDestroy`를 관리합니다.
- **Burst Source Generator** — 인라인 `BurstForEach` 람다로부터 Burst 호환 청크 루프를 생성합니다.
- **일괄 생성** — 한 번의 아키타입 조회로 여러 엔티티를 생성합니다.
- **테스트 및 샘플** — 런타임 정확성 테스트와 OOP/ECS/Burst를 비교하는 인터랙티브 씬을 포함합니다.

## 시작하기

### 요구 사항

- Unity `6000.0` 이상
- Burst `1.8.18` 이상
- Collections `2.5.1` 이상
- Mathematics `1.3.2` 이상

이 Unity 패키지 의존성들은 패키지 매니페스트에 선언되어 있습니다.

### 설치

Unity Package Manager를 통해 코어 패키지를 설치합니다.

1. **Window > Package Management > Package Manager**를 엽니다.
2. 왼쪽 상단의 **+** 버튼을 클릭합니다.
3. **Install package from git URL...**을 선택합니다.
4. 다음 URL을 입력합니다.

```text
https://github.com/Snow0406/EndFrame.git?path=Packages/com.endframe.core
```

5. **Install**을 클릭합니다.

코어 패키지에는 `BurstForEach` Source Generator와 미리 빌드된 Roslyn Analyzer DLL이 포함되어 있으므로 별도 패키지를 설치할 필요가 없습니다. 릴리스가 제공된 이후에는 Git URL 뒤에 `#<tag-or-commit>`을 붙여 특정 태그나 커밋으로 버전을 고정할 수 있습니다.

## 빠른 시작

### 1. 컴포넌트 정의

컴포넌트는 언매니지드 구조체여야 합니다.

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

### 2. 시스템 생성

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

`[Query(typeof(...))]`는 기존 수동 `OnCreate`와 동일한 쿼리 초기화 코드를 컴파일 타임에 생성합니다. 리플렉션이나 프레임별 쿼리 생성은 사용하지 않습니다. 제외 필터는 `Without = new[] { typeof(Frozen) }`으로 지정할 수 있습니다. 이 속성을 사용하는 시스템은 `partial`이어야 하며 별도의 `OnCreate`를 함께 선언할 수 없습니다.

### 3. World 생성 및 업데이트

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

원하는 Unity 생명주기 객체에서 `World.Update()`를 호출하고, World가 더 이상 필요하지 않을 때 Dispose합니다. `World.Dispose()`는 모든 네이티브 청크 메모리를 해제하고 각 시스템의 `OnDestroy()` 메서드를 호출합니다.

## BurstForEach

패키지에 포함된 Source Generator는 시스템 내부의 `BurstForEach` 호출을 네이티브 Chunk descriptor를 한 번에 순회하는 `[BurstCompile]` 커널로 변환합니다. descriptor는 World가 쿼리 키별로 Persistent 캐시하며, 엔티티 생성·삭제나 컴포넌트 추가·제거 같은 구조 변경 후에만 재구성합니다. `BurstForEachParallel`을 사용하면 같은 descriptor를 `IJobParallelFor`로 병렬 실행합니다.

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

Chunk 간 공유 쓰기가 없는 로직은 병렬 API를 명시적으로 선택할 수 있습니다.

```csharp
_query.BurstForEachParallel((ref Position position, ref Velocity velocity) =>
{
    position.Value += velocity.Value * deltaTime;
});
```

`BurstForEachParallel`은 완료를 기다린 뒤 반환하므로 현재의 순차 시스템 실행 순서는 유지됩니다. 병렬 순회 중에는 구조 변경이나 공유 컨테이너 쓰기를 수행하면 안 됩니다. Burst API를 사용하는 asmdef에는 `Unity.Burst`와 `Unity.Collections` 참조가 필요합니다.

현재 생성기는 다음 조건을 요구합니다.

- `SystemBase`를 상속하는 `partial` 클래스여야 합니다.
- 재정의한 `OnUpdate(World)` 메서드 내부에서 호출해야 합니다.
- 괄호가 있는 인라인 람다를 사용해야 합니다.
- 언매니지드 컴포넌트 타입과 언매니지드 캡처 지역 변수만 사용할 수 있습니다.
- 인스턴스 필드는 람다 앞에서 지역 변수로 복사해야 합니다.
- 생성되는 `BurstForEach` 호출 하나당 최대 4개의 컴포넌트를 쿼리할 수 있습니다.

생성된 코드를 사용할 수 없는 경우에도 런타임 `BurstForEach`와 `BurstForEachParallel` API가 관리형 `ForEach` 구현으로 폴백하므로 동일한 로직을 계속 실행할 수 있습니다. 이때 `BurstForEachParallel` 폴백은 병렬 작업을 예약하지 않고 현재 스레드에서 순차 실행됩니다.

### 저수준 Burst Chunk Descriptor

직접 Job을 구성하는 사용자를 위해 `BurstChunkRange`와 두 가지 descriptor API를 제공합니다. Query에는 descriptor로 요청할 모든 컴포넌트를 `With<T>()`로 포함해야 합니다.

- `GetBurstChunkRanges(...)`는 World가 소유하고 쿼리 키별로 캐시하는 `Allocator.Persistent` 배열을 빌립니다. 반환 배열을 Dispose하면 안 되며 구조 변경 후에는 다시 조회해야 합니다.
- `CreateBurstChunkRanges(..., Allocator)`는 호출자가 소유하는 배열을 새로 만듭니다. 사용 후 반드시 Dispose해야 하며, 배열을 직접 소유하더라도 내부 포인터와 `EntityCount`는 World 구조 변경 후 유효하지 않습니다.
- 두 API는 1~4개의 컴포넌트 ID를 받습니다. 전달 순서대로 `Component0`~`Component3`에 저장되며 `EntityArray`는 `includeEntity: true`일 때만 설정됩니다.
- 두 API의 descriptor를 사용하는 동안에는 엔티티 생성·삭제나 컴포넌트 추가·제거를 수행하지 마세요. `World.Dispose()` 이후에도 사용할 수 없습니다.

```csharp
using Unity.Collections;

int positionId = ComponentType.Of<Position>().Id;

// World 소유 캐시: Dispose 금지
var borrowed = _query.GetBurstChunkRanges(positionId, includeEntity: false);

// 호출자 소유 배열: Dispose 필수
using var owned = _query.CreateBurstChunkRanges(
    positionId, includeEntity: false, Allocator.TempJob);
```

## 벤치마크

다음 결과는 Unity Performance Test Framework에서 측정한 중앙값이며, 낮을수록 좋습니다.

### 순회

각 테스트는 100만 개의 엔티티에서 쿼리와 일치하는 모든 엔티티를 업데이트합니다.

| 컴포넌트 수 | EndFrame (Managed) | EndFrame (Burst) | EndFrame (Burst Parallel) | Arch 2.1.0 | LeoECS Lite 2025.4.22 |
|---|---:|---:|---:|---:|---:|
| 1개 | 2.61 ms | 0.36 ms | **0.08 ms** | 4.59 ms | 5.80 ms |
| 2개 | 3.26 ms | **0.42 ms** | — | 5.47 ms | 10.96 ms |
| 3개 | 3.85 ms | **1.75 ms** | — | 6.12 ms | 17.56 ms |

EndFrame Burst 결과는 Source Generator가 생성한 Burst 커널을 사용합니다. Arch와 LeoECS Lite 결과는 각 라이브러리의 표준 관리형 순회 API를 사용합니다. Burst 병렬 순회는 현재 단일 컴포넌트 쿼리만 측정했습니다.

### 구조 변경

| 시나리오 | EndFrame | Arch 2.1.0 | LeoECS Lite 2025.4.22 |
|---|---:|---:|---:|
| 엔티티 100만 개 생성, 컴포넌트 1개 | 76.55 ms | 170.50 ms | **65.25 ms** |
| 엔티티 100만 개 생성, 컴포넌트 3개 | **85.77 ms** | 179.43 ms | 151.40 ms |
| 엔티티 10만 개에 컴포넌트 추가 | 18.78 ms | 29.26 ms | **9.77 ms** |
| 엔티티 50만 개 삭제 | 53.26 ms | 101.50 ms | **27.13 ms** |

2026년 7월 16일에 Unity 6000.3.6f1, Windows 11, AMD Ryzen 7 5800X, Mono 스크립팅 백엔드 및 Windows Editor의 Play Mode에서 측정했습니다. 이 수치는 비교를 위한 스냅샷이며 다른 하드웨어나 Player 빌드의 성능을 보장하지 않습니다. 구조 변경 테스트에는 각 벤치마크 구현의 World 생성과 정리 비용이 포함됩니다. LeoECS Lite는 아키타입 전환 대신 sparse-set 컴포넌트 풀을 사용합니다.

## 쿼리

쿼리는 모든 `With<T>()` 컴포넌트를 포함하면서 `Without<T>()` 컴포넌트는 하나도 포함하지 않는 아키타입을 검색합니다.

`QueryBuilder`는 `OnCreate` 같은 업데이트 루프 밖에서 생성해 재사용하는 것을 권장합니다. 캐시된 Query는 이후 새로 만들어진 아키타입도 증분 검색하므로 다시 생성할 필요가 없습니다.

```csharp
var query = world.CreateQuery()
    .With<Position>()
    .With<Velocity>()
    .Without<Frozen>();

int movingEntityCount = query.Count();

query.ForEach((Entity entity, ref Position position, ref Velocity velocity) =>
{
    // Entity는 선택 사항이며, 컴포넌트 참조는 저장된 값을 직접 변경합니다.
});
```

관리형 delegate `ForEach` 오버로드는 1개부터 4개까지의 컴포넌트를 지원합니다. 고급 사용 사례를 위한 저수준 청크 순회 API도 제공됩니다.

### 순회 API 선택

EndFrame은 네 가지 순회 경로를 명시적으로 제공합니다. delegate 호출을 런타임에 struct 또는 Burst 콜백으로 자동 변환하지 않습니다.

| API | 선택 기준 | 고려 사항 |
| --- | --- | --- |
| `ForEach(delegate)` | 편의성과 관리형 상태 캡처가 가장 중요할 때 | 엔티티마다 managed delegate를 호출합니다 |
| `ForEach<T..., TAction>(ref action)` | 관리형 쿼리가 실제 병목이지만 Burst 제약을 적용하기 어려울 때 | 콜백 struct와 명시적인 제네릭 인자가 필요합니다 |
| `BurstForEach` | 콜백이 Source Generator와 Burst 제약을 만족할 때 | 가장 강한 최적화 경로지만 사용할 수 있는 코드 범위가 좁습니다 |
| `BurstForEachParallel` | Chunk들이 공유 데이터를 쓰지 않고 병렬 처리 이득이 있을 때 | `IJobParallelFor` 완료를 기다린 뒤 반환하며 생성기 미적용 시 순차 폴백합니다 |

struct 콜백 경로를 사용하려면 `IQueryAction`을 구현합니다. 콜백을 `ref`로 전달하므로 필드로 입력값을 제공하고 순회 후 누적 결과를 읽을 수 있습니다.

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

Debug.Log($"{move.ProcessedCount}개 엔티티 업데이트");
```

컴포넌트 타입은 계속 `unmanaged`여야 하지만 `TAction`은 `struct`이기만 하면 되며 Burst의 unmanaged 콜백 제약을 만족할 필요는 없습니다. Entity 핸들도 필요한 경우 `IQueryEntityAction<T...>`을 구현하고 `ForEachEntity<T..., TAction>(ref action)`을 호출합니다. struct 콜백은 최대 4개 컴포넌트를 지원하며 Entity 핸들을 포함하는 경우 최대 3개를 지원합니다.

이 경로는 delegate 디스패치 장벽을 제거하여 Mono 또는 IL2CPP에 타입이 특수화된 호출 지점을 제공합니다. 인라이닝과 추가 최적화를 가능하게 하지만 자동 벡터화를 보장하지는 않습니다. Burst 호환 벡터화가 필요하면 `BurstForEach`를 사용하세요.

## 구조 변경

컴포넌트를 추가하거나 제거하면 엔티티가 해당하는 아키타입으로 이동합니다. 순회 중에 구조 변경을 요청해야 한다면 `CommandBuffer`를 사용하세요.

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

`CommandBuffer.CreateEntity()`가 반환하는 지연 엔티티는 동일한 버퍼의 이후 명령에서 참조할 수 있으며 Playback 중 실제 엔티티로 변환됩니다.

`CommandBuffer.CreateEntity`는 컴포넌트 0~3개에 대해 전용 오버로드를 제공하며, 반복 기록 시 명령마다 `params` 배열을 만들지 않습니다. 4개 이상의 컴포넌트나 런타임 배열은 `params ComponentInfo[]` 오버로드를 사용합니다.

```csharp
var deferred = commands.CreateEntity(
    ComponentType.Of<Position>(),
    ComponentType.Of<Velocity>());

commands.SetComponent(deferred, new Position());
commands.SetComponent(deferred, new Velocity());
```

## 아키텍처

```text
World
├── EntityIdPool             # ID 할당, 재사용 및 버전 검사
├── ComponentType            # 언매니지드 타입 메타데이터 레지스트리
├── Archetype Map            # 컴포넌트 마스크 -> 아키타입
│   └── Archetype
│       └── Chunk(s)         # 16 KB 네이티브 SoA 스토리지 블록
├── QueryBuilder             # With/Without 검색 및 delegate/struct ref 순회
├── CommandBuffer            # 지연된 구조 변경
└── SystemBase[]             # 순차 시스템 생명주기

BurstForEach 호출
└── Roslyn Source Generator
    ├── 생성된 청크 순회 코드
    └── 생성된 Burst 커널
```

### 아키타입 전환

컴포넌트를 추가하거나 제거하면 EndFrame은 공통 컴포넌트 데이터를 대상 아키타입으로 복사하고 swap-back 방식으로 원본 행을 제거합니다. 전환 경로와 컴포넌트 매핑은 캐싱되므로 동일한 컴포넌트 구성 사이의 변경을 반복할 때 비용이 줄어듭니다.

### 메모리 모델

각 아키타입은 엔티티 핸들과 컴포넌트 크기를 기준으로 16 KB 블록 하나에 저장할 수 있는 엔티티 수를 계산합니다. 청크에는 엔티티 배열이 먼저 배치되고 그 뒤로 각 컴포넌트 타입의 연속적인 배열이 저장됩니다. 빈 블록은 World의 풀로 반환되며, 할당된 모든 네이티브 메모리는 World가 Dispose될 때 해제됩니다.

## Bounce Benchmark 샘플

저장소에는 동일한 공 튕기기 작업을 세 가지 구현으로 비교할 수 있는 인터랙티브 씬이 포함되어 있습니다.

- GameObject + Rigidbody (`OOP`)
- EndFrame 관리형 쿼리 순회 (`ECS`)
- EndFrame 생성형 Burst 순회 (`Burst`)

Unity `6000.3.6f1`로 프로젝트를 연 다음 아래 씬을 여세요.

```text
Assets/Samples/BounceBenchmark/Scenes/BounceBenchmark.unity
```

또는 **EndFrame > Setup Bounce Benchmark Scene** 메뉴에서 씬을 다시 생성할 수 있습니다. Play Mode에 진입해 모드를 선택하고 로그 스케일 슬라이더로 100개부터 500,000개까지의 엔티티를 테스트하세요. 오버레이에는 활성 엔티티 수, FPS, 프레임 시간이 표시됩니다.

> 벤치마크 결과는 하드웨어, Unity 버전, 빌드 설정, 안전성 검사 및 Editor 오버헤드에 따라 달라집니다. 결론을 내리기 전에 대상 플랫폼의 Player 빌드에서 측정하세요.

## 프로젝트 구조

```text
Packages/
└── com.endframe.core/
    ├── Runtime/
    │   ├── ECS/               # World, 엔티티, 아키타입, 청크, 쿼리
    │   └── Memory/            # 네이티브 할당 및 16 KB 블록 풀
    ├── SourceGen~/            # Roslyn 생성기 소스 및 빌드 프로젝트
    ├── EndFrame.SourceGen.dll # 패키지에 포함된 Unity Roslyn Analyzer
    └── Tests/Runtime/         # 정확성 테스트

Assets/Samples/
└── BounceBenchmark/           # OOP vs ECS vs Burst 인터랙티브 샘플
```

## 테스트

**Window > General > Test Runner**를 열고 다음 Edit Mode 테스트 어셈블리를 실행합니다.

- `EndFrame.Core.Tests`

테스트 스위트는 런타임 정확성을 다룹니다. 로컬 성능 탐색에는 인터랙티브 Bounce Benchmark 샘플을 사용하고, 결론을 내리기 전 대상 플랫폼의 Player 빌드에서 측정하는 것을 권장합니다.

### Source Generator 다시 빌드하기

패키지는 미리 빌드된 Analyzer DLL을 제공합니다. 기여자는 다음 명령으로 패키지에 포함된 프로젝트를 다시 빌드할 수 있습니다.

```powershell
dotnet build "Packages/com.endframe.core/SourceGen~/EndFrame.SourceGen.csproj" -c Release
```

Release 빌드는 `EndFrame.SourceGen.dll`을 `com.endframe.core` 패키지 루트에 생성하며, Unity는 이 DLL을 `RoslynAnalyzer` 라벨로 불러옵니다.

## 현재 제한 사항

- 컴포넌트는 C#의 `unmanaged` 제약 조건을 만족해야 합니다.
- 컴포넌트 마스크는 현재 최대 256개의 서로 다른 컴포넌트 타입을 지원합니다.
- 시스템은 순차적으로 실행되며 스케줄러나 작업 의존성 그래프는 아직 제공하지 않습니다.
- 쿼리 순회 중 직접적인 구조 변경은 지원하지 않습니다. `CommandBuffer`를 사용하세요.
- 생성형 Burst 순회는 현재 최대 4개의 컴포넌트와 위에서 설명한 구문을 지원합니다.
- EndFrame은 실험적인 `0.x` API이며 아직 시맨틱 버저닝의 안정성 보장 대상이 아닙니다.

## 기여하기

Issue, 버그 리포트, 벤치마크 재현 결과 및 Pull Request를 환영합니다. 동작을 변경할 때는 관련 테스트를 포함하고, 성능 수치를 제시할 때는 사용한 Unity 버전과 대상 플랫폼을 설명해 주세요.

## 라이선스

이 프로젝트는 MIT 라이선스를 따릅니다 - 자세한 내용은 [LICENSE](LICENSE) 파일을 참조하세요.

---

Made with ♥ by hy
