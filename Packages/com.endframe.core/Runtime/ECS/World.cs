// World.cs — ECS 월드: 엔티티/컴포넌트 CRUD + Archetype 관리 + 시스템 실행
// 모든 ECS 연산의 중앙 진입점

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EndFrame.Core.Memory;
using Unity.Collections;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// Entity → (Archetype, Chunk, IndexInChunk) 매핑 정보.
    /// </summary>
    internal struct EntityInfo
    {
        public Archetype Archetype;
        public Chunk Chunk;
        public int IndexInChunk;
    }

    internal readonly struct BurstRangeCacheKey : IEquatable<BurstRangeCacheKey>
    {
        private readonly BitSet _withMask;
        private readonly BitSet _withoutMask;
        private readonly int _componentId0;
        private readonly int _componentId1;
        private readonly int _componentId2;
        private readonly int _componentId3;
        private readonly byte _componentCount;
        private readonly bool _includeEntity;

        public BurstRangeCacheKey(in BitSet withMask, in BitSet withoutMask,
            int componentId0, int componentId1, int componentId2, int componentId3,
            int componentCount, bool includeEntity)
        {
            _withMask = withMask;
            _withoutMask = withoutMask;
            _componentId0 = componentId0;
            _componentId1 = componentId1;
            _componentId2 = componentId2;
            _componentId3 = componentId3;
            _componentCount = (byte)componentCount;
            _includeEntity = includeEntity;
        }

        public bool Equals(BurstRangeCacheKey other)
        {
            return _withMask == other._withMask
                && _withoutMask == other._withoutMask
                && _componentId0 == other._componentId0
                && _componentId1 == other._componentId1
                && _componentId2 == other._componentId2
                && _componentId3 == other._componentId3
                && _componentCount == other._componentCount
                && _includeEntity == other._includeEntity;
        }

        public override bool Equals(object obj) => obj is BurstRangeCacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _withMask.GetHashCode();
                hash = hash * 397 ^ _withoutMask.GetHashCode();
                hash = hash * 397 ^ _componentId0;
                hash = hash * 397 ^ _componentId1;
                hash = hash * 397 ^ _componentId2;
                hash = hash * 397 ^ _componentId3;
                hash = hash * 397 ^ _componentCount;
                hash = hash * 397 ^ (_includeEntity ? 1 : 0);
                return hash;
            }
        }
    }

    internal sealed class BurstRangeCacheEntry : IDisposable
    {
        public int StructuralVersion;
        public NativeArray<BurstChunkRange> Ranges;

        public void Dispose()
        {
            if (Ranges.IsCreated)
                Ranges.Dispose();
        }
    }

    /// <summary>
    /// ECS 월드. 엔티티의 생성/삭제, 컴포넌트 CRUD, Archetype 관리, 시스템 실행을 담당한다.
    ///
    /// 내부적으로 EntityIdPool에서 ID를 발급받고, Archetype을 BitSet으로 관리하며,
    /// EntityInfo 배열로 Entity → 물리 위치(Archetype, Chunk, Index)를 O(1) 역조회한다.
    /// </summary>
    public sealed class World : IDisposable
    {
        private readonly EntityIdPool _idPool;
        private readonly PoolAllocator _pool;

        // Entity ID → 물리 위치 매핑
        private EntityInfo[] _entityInfos;

        // BitSet → Archetype 맵 (같은 컴포넌트 조합 = 같은 Archetype)
        private readonly Dictionary<BitSet, Archetype> _archetypeMap = new();
        private readonly List<Archetype> _archetypes = new();

        // 시스템 관리
        private readonly List<SystemBase> _systems = new();

        // 동일한 query/component 조합이 재사용하는 Persistent Burst Chunk descriptor.
        private readonly Dictionary<BurstRangeCacheKey, BurstRangeCacheEntry> _burstRangeCache = new();
        private int _structuralVersion;
        private int _burstRangeCacheBuildCount;

        private bool _disposed;

        public World(int initialEntityCapacity = 1024)
        {
            _idPool = new EntityIdPool(initialEntityCapacity);
            _pool = new PoolAllocator();
            _entityInfos = new EntityInfo[initialEntityCapacity];
        }

        /// <summary>현재 살아있는 엔티티 수.</summary>
        public int EntityCount => _idPool.AliveCount;

        /// <summary>등록된 Archetype 수.</summary>
        public int ArchetypeCount => _archetypes.Count;

        /// <summary>등록된 Archetype 목록 (읽기 전용).</summary>
        public IReadOnlyList<Archetype> Archetypes => _archetypes;

        internal int BurstRangeCacheCount => _burstRangeCache.Count;
        internal int BurstRangeCacheBuildCount => _burstRangeCacheBuildCount;
        internal int EntityInfoCapacity => _entityInfos.Length;

        #region Entity Lifecycle

        /// <summary>
        /// 지정한 컴포넌트 조합으로 새 엔티티를 생성한다.
        /// </summary>
        public Entity CreateEntity(params ComponentInfo[] componentTypes)
        {
            var mask = new BitSet();
            foreach (var ct in componentTypes)
                mask.Set(ct.Id);

            var archetype = GetOrCreateArchetype(mask, componentTypes);
            return CreateEntityInternal(archetype);
        }

        /// <summary>
        /// 단일 컴포넌트 엔티티를 생성한다 (params 배열 할당 없음).
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);

            if (!_archetypeMap.TryGetValue(mask, out var archetype))
                archetype = GetOrCreateArchetype(mask, new[] { c1 });

            return CreateEntityInternal(archetype);
        }

        /// <summary>
        /// 2컴포넌트 엔티티를 생성한다 (params 배열 할당 없음).
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1, ComponentInfo c2)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);
            mask.Set(c2.Id);

            if (!_archetypeMap.TryGetValue(mask, out var archetype))
                archetype = GetOrCreateArchetype(mask, new[] { c1, c2 });

            return CreateEntityInternal(archetype);
        }

        /// <summary>
        /// 3컴포넌트 엔티티를 생성한다 (params 배열 할당 없음).
        /// </summary>
        public Entity CreateEntity(ComponentInfo c1, ComponentInfo c2, ComponentInfo c3)
        {
            var mask = new BitSet();
            mask.Set(c1.Id);
            mask.Set(c2.Id);
            mask.Set(c3.Id);

            if (!_archetypeMap.TryGetValue(mask, out var archetype))
                archetype = GetOrCreateArchetype(mask, new[] { c1, c2, c3 });

            return CreateEntityInternal(archetype);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Entity CreateEntityInternal(Archetype archetype)
        {
            var entity = _idPool.Rent();
            EnsureEntityInfoCapacity(entity.Id);

            var chunk = archetype.GetOrCreateChunk();
            int indexInChunk = chunk.AddEntity(entity);

            _entityInfos[entity.Id] = new EntityInfo
            {
                Archetype = archetype,
                Chunk = chunk,
                IndexInChunk = indexInChunk
            };

            MarkStructuralChange();

            return entity;
        }

        /// <summary>
        /// 지정한 컴포넌트 조합으로 엔티티를 일괄 생성한다.
        /// Archetype 조회 1회, Chunk 채우기를 배치 처리하여 개별 CreateEntity보다 빠르다.
        /// </summary>
        /// <param name="output">생성된 엔티티를 받을 배열 (null이면 저장하지 않음)</param>
        /// <param name="count">생성할 엔티티 수</param>
        /// <param name="componentTypes">컴포넌트 조합</param>
        public void CreateEntities(Entity[] output, int count, ComponentInfo[] componentTypes)
        {
            CreateEntities(output, 0, count, componentTypes);
        }

        /// <summary>
        /// 지정한 출력 구간에 생성된 엔티티를 일괄 저장한다.
        /// CommandBuffer의 deferred 매핑 배열을 추가 복사 없이 채우기 위한 내부 경로다.
        /// </summary>
        internal void CreateEntities(
            Entity[] output, int outputOffset, int count, ComponentInfo[] componentTypes)
        {
            if (count <= 0) return;
            if (output != null &&
                (outputOffset < 0 || outputOffset > output.Length - count))
                throw new ArgumentOutOfRangeException(nameof(outputOffset));

            // Archetype 조회 1회
            var mask = new BitSet();
            for (int i = 0; i < componentTypes.Length; i++)
                mask.Set(componentTypes[i].Id);
            var archetype = GetOrCreateArchetype(mask, componentTypes);

            // EntityInfo 배열 사전 확장 (리사이즈 횟수 최소화)
            int requiredCapacity = _idPool.GetRequiredCapacityAfterRent(count);
            EnsureEntityInfoCapacity(requiredCapacity - 1);

            int created = 0;
            while (created < count)
            {
                var chunk = archetype.GetOrCreateChunk();
                int available = chunk.EntityCapacity - chunk.EntityCount;
                int batch = count - created;
                if (batch > available) batch = available;

                for (int i = 0; i < batch; i++)
                {
                    var entity = _idPool.Rent();

                    int indexInChunk = chunk.AddEntity(entity);
                    _entityInfos[entity.Id] = new EntityInfo
                    {
                        Archetype = archetype,
                        Chunk = chunk,
                        IndexInChunk = indexInChunk
                    };

                    if (output != null)
                        output[outputOffset + created + i] = entity;
                }

                created += batch;
            }

            MarkStructuralChange();
        }

        /// <summary>
        /// 엔티티를 삭제한다. Chunk에서 swap-back으로 제거.
        /// </summary>
        public void DestroyEntity(Entity entity)
        {
            ThrowIfNotAlive(entity);

            ref var info = ref _entityInfos[entity.Id];
            var movedEntity = info.Chunk.RemoveEntity(info.IndexInChunk);

            // swap-back으로 인해 다른 엔티티가 이동했으면 그 엔티티의 인덱스 갱신
            if (!movedEntity.IsNull)
            {
                _entityInfos[movedEntity.Id].IndexInChunk = info.IndexInChunk;
            }

            info = default;
            _idPool.Return(entity);
            MarkStructuralChange();
        }

        /// <summary>엔티티가 살아있는지 확인한다.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsAlive(Entity entity)
        {
            return _idPool.IsAlive(entity);
        }

        #endregion

        #region Component Access

        /// <summary>
        /// 엔티티의 컴포넌트에 대한 참조를 반환한다.
        /// </summary>
        public unsafe ref T GetComponent<T>(Entity entity) where T : unmanaged
        {
            ThrowIfNotAlive(entity);

            var componentInfo = ComponentType.Of<T>();
            ref var info = ref _entityInfos[entity.Id];
            int compIndex = info.Archetype.GetComponentIndex(componentInfo.Id);

            if (compIndex < 0)
                throw new InvalidOperationException(
                    $"Entity {entity} does not have component {typeof(T).Name}");

            var ptr = (T*)info.Chunk.GetComponentArray(compIndex) + info.IndexInChunk;
            return ref *ptr;
        }

        /// <summary>
        /// 엔티티에 컴포넌트 값을 설정한다.
        /// </summary>
        public void SetComponent<T>(Entity entity, T value) where T : unmanaged
        {
            GetComponent<T>(entity) = value;
        }

        /// <summary>
        /// 엔티티가 해당 컴포넌트를 가지고 있는지 확인한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasComponent<T>(Entity entity) where T : unmanaged
        {
            if (!_idPool.IsAlive(entity)) return false;

            var componentInfo = ComponentType.Of<T>();
            ref var info = ref _entityInfos[entity.Id];
            return info.Archetype.Mask.Has(componentInfo.Id);
        }

        #endregion

        #region Structural Changes (Add/Remove Component → Archetype 전환)

        /// <summary>
        /// 엔티티에 컴포넌트를 추가한다. Archetype가 전환된다.
        /// </summary>
        public unsafe void AddComponent<T>(Entity entity, T value = default) where T : unmanaged
        {
            ThrowIfNotAlive(entity);

            var componentInfo = ComponentType.Of<T>();
            ref var info = ref _entityInfos[entity.Id];

            // 이미 가지고 있으면 무시
            if (info.Archetype.Mask.Has(componentInfo.Id))
            {
                int existingComponentIndex = info.Archetype.GetComponentIndex(componentInfo.Id);
                var existingPtr = (T*)info.Chunk.GetComponentArray(existingComponentIndex)
                                  + info.IndexInChunk;
                *existingPtr = value;
                return;
            }

            // Archetype Graph에서 전환 대상 조회
            var srcArchetype = info.Archetype;
            if (!srcArchetype.TryGetAddEdge(componentInfo.Id, out var dstArchetype, out var mapping))
            {
                // 새 마스크 생성
                var newMask = srcArchetype.Mask;
                newMask.Set(componentInfo.Id);

                // 새 컴포넌트 목록 생성 (기존 + 추가)
                var newInfos = new ComponentInfo[srcArchetype.ComponentInfos.Length + 1];
                Array.Copy(srcArchetype.ComponentInfos, newInfos, srcArchetype.ComponentInfos.Length);
                newInfos[newInfos.Length - 1] = componentInfo;

                dstArchetype = GetOrCreateArchetype(newMask, newInfos);

                // 컴포넌트 매핑 계산 및 양방향 캐시
                mapping = dstArchetype.ComputeComponentMapping(srcArchetype);
                var reverseMapping = srcArchetype.ComputeComponentMapping(dstArchetype);
                srcArchetype.SetAddEdge(componentInfo.Id, dstArchetype, mapping);
                dstArchetype.SetRemoveEdge(componentInfo.Id, srcArchetype, reverseMapping);
            }

            int componentIndex = dstArchetype.GetComponentIndex(componentInfo.Id);
            MoveEntity(entity, ref info, srcArchetype, dstArchetype, mapping);

            // MoveEntity가 갱신한 위치에 직접 기록한다.
            // SetComponent를 다시 호출하면서 발생하는 생존/타입/컬럼 재조회를 피한다.
            var ptr = (T*)info.Chunk.GetComponentArray(componentIndex) + info.IndexInChunk;
            *ptr = value;
        }

        /// <summary>
        /// 엔티티에서 컴포넌트를 제거한다. Archetype가 전환된다.
        /// </summary>
        public void RemoveComponent<T>(Entity entity) where T : unmanaged
        {
            ThrowIfNotAlive(entity);

            var componentInfo = ComponentType.Of<T>();
            ref var info = ref _entityInfos[entity.Id];

            if (!info.Archetype.Mask.Has(componentInfo.Id))
                throw new InvalidOperationException(
                    $"Entity {entity} does not have component {typeof(T).Name}");

            var srcArchetype = info.Archetype;
            if (!srcArchetype.TryGetRemoveEdge(componentInfo.Id, out var dstArchetype, out var mapping))
            {
                // 새 마스크 생성
                var newMask = srcArchetype.Mask;
                newMask.Clear(componentInfo.Id);

                // 새 컴포넌트 목록 생성 (기존 - 제거)
                var newInfos = new ComponentInfo[srcArchetype.ComponentInfos.Length - 1];
                int idx = 0;
                for (int i = 0; i < srcArchetype.ComponentInfos.Length; i++)
                {
                    if (srcArchetype.ComponentInfos[i].Id != componentInfo.Id)
                        newInfos[idx++] = srcArchetype.ComponentInfos[i];
                }

                dstArchetype = GetOrCreateArchetype(newMask, newInfos);

                // 컴포넌트 매핑 계산 및 양방향 캐시
                mapping = dstArchetype.ComputeComponentMapping(srcArchetype);
                var reverseMapping = srcArchetype.ComputeComponentMapping(dstArchetype);
                srcArchetype.SetRemoveEdge(componentInfo.Id, dstArchetype, mapping);
                dstArchetype.SetAddEdge(componentInfo.Id, srcArchetype, reverseMapping);
            }

            MoveEntity(entity, ref info, srcArchetype, dstArchetype, mapping);
        }

        #endregion

        #region Systems

        /// <summary>
        /// 시스템을 등록한다.
        /// </summary>
        public T AddSystem<T>() where T : SystemBase, new()
        {
            var system = new T();
            system.OnCreate(this);
            _systems.Add(system);
            return system;
        }

        /// <summary>
        /// 모든 등록된 시스템을 순차 실행한다.
        /// </summary>
        public void Update()
        {
            for (int i = 0; i < _systems.Count; i++)
            {
                _systems[i].ExecuteUpdate(this);
            }
        }

        #endregion

        #region Query

        /// <summary>
        /// Query를 생성한다.
        /// </summary>
        public QueryBuilder CreateQuery()
        {
            return new QueryBuilder(this);
        }

        /// <summary>
        /// 내부용: 지정된 범위에서 마스크 조건과 매칭되는 Archetype을 결과에 추가한다.
        /// Archetype 목록은 추가 전용이므로 Query가 이전 검사 이후의 구간만 증분 탐색할 수 있다.
        /// </summary>
        internal void AppendMatchingArchetypes(in BitSet withMask, in BitSet withoutMask,
            int startIndex, int endIndex, List<Archetype> results)
        {
            for (int i = startIndex; i < endIndex; i++)
            {
                var arch = _archetypes[i];
                if (arch.Mask.ContainsAll(withMask) && !arch.Mask.ContainsAny(withoutMask))
                {
                    results.Add(arch);
                }
            }
        }

        #endregion

        #region Dynamic Component Operations (CommandBuffer용)

        /// <summary>
        /// 런타임 ComponentInfo로 컴포넌트를 추가한다 (CommandBuffer Playback 전용).
        /// byte* 포인터에서 직접 복사하여 boxing 오버헤드를 제거.
        /// </summary>
        internal unsafe void AddComponentFromBuffer(Entity entity, ComponentInfo componentInfo, byte* data)
        {
            ThrowIfNotAlive(entity);
            ref var info = ref _entityInfos[entity.Id];

            if (info.Archetype.Mask.Has(componentInfo.Id))
            {
                if (data != null)
                {
                    int existingComponentIndex = info.Archetype.GetComponentIndex(componentInfo.Id);
                    var existingPtr = info.Chunk.GetComponentPtr(
                        existingComponentIndex, info.IndexInChunk);
                    Memory.MemoryUtility.MemCpy(existingPtr, data, componentInfo.Size);
                }
                return;
            }

            var srcArchetype = info.Archetype;
            if (!srcArchetype.TryGetAddEdge(componentInfo.Id, out var dstArchetype, out var mapping))
            {
                var newMask = srcArchetype.Mask;
                newMask.Set(componentInfo.Id);

                var newInfos = new ComponentInfo[srcArchetype.ComponentInfos.Length + 1];
                Array.Copy(srcArchetype.ComponentInfos, newInfos, srcArchetype.ComponentInfos.Length);
                newInfos[newInfos.Length - 1] = componentInfo;

                dstArchetype = GetOrCreateArchetype(newMask, newInfos);
                mapping = dstArchetype.ComputeComponentMapping(srcArchetype);
                var reverseMapping = srcArchetype.ComputeComponentMapping(dstArchetype);
                srcArchetype.SetAddEdge(componentInfo.Id, dstArchetype, mapping);
                dstArchetype.SetRemoveEdge(componentInfo.Id, srcArchetype, reverseMapping);
            }

            int componentIndex = dstArchetype.GetComponentIndex(componentInfo.Id);
            MoveEntity(entity, ref info, srcArchetype, dstArchetype, mapping);

            if (data != null)
            {
                var ptr = info.Chunk.GetComponentPtr(componentIndex, info.IndexInChunk);
                Memory.MemoryUtility.MemCpy(ptr, data, componentInfo.Size);
            }
        }

        /// <summary>
        /// 런타임 ComponentInfo로 컴포넌트를 제거한다 (CommandBuffer Playback 전용).
        /// </summary>
        internal void RemoveComponentDynamic(Entity entity, ComponentInfo componentInfo)
        {
            ThrowIfNotAlive(entity);
            ref var info = ref _entityInfos[entity.Id];

            if (!info.Archetype.Mask.Has(componentInfo.Id))
                return;

            var srcArchetype = info.Archetype;
            if (!srcArchetype.TryGetRemoveEdge(componentInfo.Id, out var dstArchetype, out var mapping))
            {
                var newMask = srcArchetype.Mask;
                newMask.Clear(componentInfo.Id);

                var newInfos = new ComponentInfo[srcArchetype.ComponentInfos.Length - 1];
                int idx = 0;
                for (int i = 0; i < srcArchetype.ComponentInfos.Length; i++)
                {
                    if (srcArchetype.ComponentInfos[i].Id != componentInfo.Id)
                        newInfos[idx++] = srcArchetype.ComponentInfos[i];
                }

                dstArchetype = GetOrCreateArchetype(newMask, newInfos);
                mapping = dstArchetype.ComputeComponentMapping(srcArchetype);
                var reverseMapping = srcArchetype.ComputeComponentMapping(dstArchetype);
                srcArchetype.SetRemoveEdge(componentInfo.Id, dstArchetype, mapping);
                dstArchetype.SetAddEdge(componentInfo.Id, srcArchetype, reverseMapping);
            }

            MoveEntity(entity, ref info, srcArchetype, dstArchetype, mapping);
        }

        /// <summary>
        /// byte* 포인터에서 컴포넌트 값을 직접 복사한다 (boxing 없음).
        /// </summary>
        internal unsafe void SetComponentFromBuffer(Entity entity, ComponentInfo componentInfo, byte* data)
        {
            ThrowIfNotAlive(entity);
            ref var info = ref _entityInfos[entity.Id];
            int compIndex = info.Archetype.GetComponentIndex(componentInfo.Id);
            if (compIndex < 0) return;

            var ptr = info.Chunk.GetComponentPtr(compIndex, info.IndexInChunk);
            Memory.MemoryUtility.MemCpy(ptr, data, componentInfo.Size);
        }

        #endregion

        #region Internal

        internal unsafe NativeArray<BurstChunkRange> GetCachedBurstChunkRanges(
            in BitSet withMask, in BitSet withoutMask,
            int componentId0, int componentId1, int componentId2, int componentId3,
            int componentCount, bool includeEntity)
        {
            var key = new BurstRangeCacheKey(
                withMask, withoutMask,
                componentId0, componentId1, componentId2, componentId3,
                componentCount, includeEntity);

            if (_burstRangeCache.TryGetValue(key, out var entry))
            {
                if (entry.StructuralVersion == _structuralVersion)
                    return entry.Ranges;

                entry.Dispose();
            }
            else
            {
                entry = new BurstRangeCacheEntry();
                _burstRangeCache.Add(key, entry);
            }

            int chunkCount = 0;
            for (int a = 0; a < _archetypes.Count; a++)
            {
                var arch = _archetypes[a];
                if (arch.Mask.ContainsAll(withMask) && !arch.Mask.ContainsAny(withoutMask))
                    chunkCount += arch.ChunkCount;
            }

            var ranges = new NativeArray<BurstChunkRange>(
                chunkCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);

            int rangeIndex = 0;
            for (int a = 0; a < _archetypes.Count; a++)
            {
                var arch = _archetypes[a];
                if (!arch.Mask.ContainsAll(withMask) || arch.Mask.ContainsAny(withoutMask))
                    continue;

                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = componentCount > 1 ? arch.GetComponentIndex(componentId1) : -1;
                int ci2 = componentCount > 2 ? arch.GetComponentIndex(componentId2) : -1;
                int ci3 = componentCount > 3 ? arch.GetComponentIndex(componentId3) : -1;

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    ranges[rangeIndex++] = new BurstChunkRange
                    {
                        EntityArray = includeEntity ? chunk.GetEntityArray() : null,
                        Component0 = chunk.GetComponentArray(ci0),
                        Component1 = ci1 >= 0 ? chunk.GetComponentArray(ci1) : null,
                        Component2 = ci2 >= 0 ? chunk.GetComponentArray(ci2) : null,
                        Component3 = ci3 >= 0 ? chunk.GetComponentArray(ci3) : null,
                        EntityCount = chunk.EntityCount
                    };
                }
            }

            entry.Ranges = ranges;
            entry.StructuralVersion = _structuralVersion;
            _burstRangeCacheBuildCount++;
            return ranges;
        }

        private Archetype GetOrCreateArchetype(BitSet mask, ComponentInfo[] componentInfos)
        {
            if (_archetypeMap.TryGetValue(mask, out var existing))
                return existing;

            var archetype = new Archetype(mask, componentInfos, _pool);
            _archetypeMap[mask] = archetype;
            _archetypes.Add(archetype);
            return archetype;
        }

        /// <summary>
        /// 엔티티를 srcArchetype → dstArchetype로 이동한다.
        /// 사전 계산된 매핑으로 공통 컴포넌트를 O(N) 복사하고, 원본에서 swap-back으로 제거.
        /// </summary>
        private void MoveEntity(Entity entity, ref EntityInfo info,
            Archetype srcArchetype, Archetype dstArchetype, int[] componentMapping)
        {
            var srcChunk = info.Chunk;
            int srcIndex = info.IndexInChunk;

            // 대상 Chunk에 엔티티+공통 컴포넌트 복사 (매핑 기반 O(N))
            var dstChunk = dstArchetype.GetOrCreateChunk();
            int dstIndex = dstChunk.CopyEntityFrom(
                entity, srcChunk, srcIndex,
                srcArchetype.ComponentOffsets, componentMapping);

            // 원본에서 제거 (swap-back)
            var movedEntity = srcChunk.RemoveEntity(srcIndex);
            if (!movedEntity.IsNull)
            {
                _entityInfos[movedEntity.Id].IndexInChunk = srcIndex;
            }

            // 새 위치 갱신
            info.Archetype = dstArchetype;
            info.Chunk = dstChunk;
            info.IndexInChunk = dstIndex;

            MarkStructuralChange();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void MarkStructuralChange()
        {
            // 캐시가 만들어지기 전의 구조 변경은 버전을 올릴 필요가 없다.
            if (_burstRangeCache.Count > 0)
                unchecked { _structuralVersion++; }
        }

        private void EnsureEntityInfoCapacity(int id)
        {
            if (id < _entityInfos.Length) return;
            int newSize = _entityInfos.Length * 2;
            while (newSize <= id) newSize *= 2;

            var newInfos = new EntityInfo[newSize];
            Array.Copy(_entityInfos, newInfos, _entityInfos.Length);
            _entityInfos = newInfos;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfNotAlive(Entity entity)
        {
            if (!_idPool.IsAlive(entity))
                throw new InvalidOperationException($"Entity {entity} is not alive");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < _systems.Count; i++)
                _systems[i].OnDestroy();
            _systems.Clear();

            foreach (var entry in _burstRangeCache.Values)
                entry.Dispose();
            _burstRangeCache.Clear();

            _pool.Dispose();
        }

        #endregion
    }
}
