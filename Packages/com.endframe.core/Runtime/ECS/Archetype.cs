// Archetype.cs — 동일 컴포넌트 조합을 가진 엔티티 그룹
// BitSet으로 컴포넌트 마스크를 표현하고, Chunk 리스트로 엔티티를 저장
// Archetype Graph로 AddComponent/RemoveComponent 전환을 O(1)로 캐시

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EndFrame.Core.Memory;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// 동일한 컴포넌트 조합을 공유하는 엔티티 그룹.
    /// Chunk 풀에서 메모리를 할당받아 SoA 레이아웃으로 엔티티/컴포넌트를 저장한다.
    ///
    /// Archetype Graph: AddComponent/RemoveComponent 시 전환 대상 Archetype를
    /// ComponentType.Id → Archetype 맵으로 캐시하여 O(1) 조회를 제공한다.
    /// </summary>
    public sealed class Archetype
    {
        /// <summary>이 Archetype의 컴포넌트 조합을 나타내는 비트마스크.</summary>
        public readonly BitSet Mask;

        /// <summary>이 Archetype에 포함된 컴포넌트 정보 (순서 보장).</summary>
        public readonly ComponentInfo[] ComponentInfos;

        /// <summary>컴포넌트별 SoA 배열의 시작 바이트 오프셋.</summary>
        public readonly int[] ComponentOffsets;

        /// <summary>한 Chunk에 저장 가능한 최대 엔티티 수.</summary>
        public readonly int EntityCapacity;

        // componentId → ComponentInfos 배열 인덱스 룩업 (O(1) 조회)
        private readonly int[] _componentIdToIndex;

        // 활성 Chunk 리스트와 빈 슬롯이 있는 Chunk 리스트.
        // Chunk 내부 인덱스와 swap-remove를 사용하여 추가/제거를 O(1)로 유지한다.
        private readonly List<Chunk> _chunks = new();
        private readonly List<Chunk> _nonFullChunks = new();
        private readonly PoolAllocator _pool;

        // Archetype Graph: componentId → (전환 대상 Archetype, 컴포넌트 매핑)
        private readonly Dictionary<int, (Archetype Target, int[] Mapping)> _addEdges = new();
        private readonly Dictionary<int, (Archetype Target, int[] Mapping)> _removeEdges = new();

        public Archetype(BitSet mask, ComponentInfo[] componentInfos, PoolAllocator pool)
        {
            Mask = mask;
            ComponentInfos = componentInfos;
            _pool = pool;

            // SoA 레이아웃 오프셋 계산
            // [Entity 배열 | Component0 배열 | Component1 배열 | ...]

            // 패딩을 제외한 이론상 최대 capacity를 계산한다.
            // 실제 capacity는 각 SoA 배열의 정렬 패딩을 포함해 아래에서 결정한다.
            long perEntitySize = MemoryUtility.SizeOf<Entity>();
            for (int i = 0; i < componentInfos.Length; i++)
            {
                if (componentInfos[i].Alignment <= 0)
                    throw new ArgumentOutOfRangeException(nameof(componentInfos),
                        $"Component alignment must be positive: {componentInfos[i]}");
                if (componentInfos[i].Alignment > pool.Alignment)
                    throw new ArgumentException(
                        $"Pool alignment ({pool.Alignment}) is smaller than component alignment " +
                        $"({componentInfos[i].Alignment}): {componentInfos[i]}",
                        nameof(pool));

                perEntitySize += componentInfos[i].Size;
            }

            int maxCapacity = perEntitySize > 0
                ? (int)(pool.BlockSize / perEntitySize)
                : 0;
            if (maxCapacity < 1 || CalculateLayoutSize(1, componentInfos) > pool.BlockSize)
                throw new ArgumentException(
                    $"Pool block size ({pool.BlockSize}) is too small for this archetype.",
                    nameof(pool));

            // 정렬 패딩은 capacity에 따라 달라지므로 실제로 들어가는 최대값을 찾는다.
            int low = 1;
            int high = maxCapacity;
            while (low < high)
            {
                int candidate = low + (high - low + 1) / 2;
                if (CalculateLayoutSize(candidate, componentInfos) <= pool.BlockSize)
                    low = candidate;
                else
                    high = candidate - 1;
            }
            EntityCapacity = low;

            // 확정된 capacity로 정렬된 배열 오프셋을 계산한다.
            ComponentOffsets = new int[componentInfos.Length];
            CalculateLayoutSize(EntityCapacity, componentInfos, ComponentOffsets);

            // componentId → index 룩업 테이블 구축 (O(1) 조회용)
            if (componentInfos.Length > 0)
            {
                int maxId = 0;
                for (int i = 0; i < componentInfos.Length; i++)
                    if (componentInfos[i].Id > maxId) maxId = componentInfos[i].Id;

                _componentIdToIndex = new int[maxId + 1];
                for (int i = 0; i < _componentIdToIndex.Length; i++)
                    _componentIdToIndex[i] = -1;
                for (int i = 0; i < componentInfos.Length; i++)
                {
                    int id = componentInfos[i].Id;
                    if (_componentIdToIndex[id] == -1) // 첫 번째 매칭 우선 (선형 탐색과 동일)
                        _componentIdToIndex[id] = i;
                }
            }
            else
            {
                _componentIdToIndex = Array.Empty<int>();
            }
        }

        /// <summary>활성 Chunk 수.</summary>
        public int ChunkCount => _chunks.Count;

        /// <summary>전체 엔티티 수 (모든 Chunk 합산).</summary>
        public int EntityCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _chunks.Count; i++)
                    count += _chunks[i].EntityCount;
                return count;
            }
        }

        /// <summary>읽기 전용 Chunk 리스트.</summary>
        public IReadOnlyList<Chunk> Chunks => _chunks;

        /// <summary>인덱스로 Chunk에 직접 접근 (인터페이스 디스패치 없음).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Chunk GetChunk(int index) => _chunks[index];

        /// <summary>
        /// 빈 슬롯이 있는 Chunk를 반환한다. 없으면 새 Chunk를 할당.
        /// </summary>
        public Chunk GetOrCreateChunk()
        {
            if (_nonFullChunks.Count > 0)
                return _nonFullChunks[_nonFullChunks.Count - 1];

            // 새 Chunk 할당
            var chunk = CreateChunk();
            chunk.ActiveIndex = _chunks.Count;
            _chunks.Add(chunk);

            chunk.NonFullIndex = _nonFullChunks.Count;
            _nonFullChunks.Add(chunk);
            return chunk;
        }

        /// <summary>
        /// 비어있는 Chunk를 정리한다 (메모리 풀에 반환).
        /// </summary>
        public void TrimEmptyChunks()
        {
            for (int i = _chunks.Count - 1; i >= 0; i--)
            {
                if (_chunks[i].EntityCount == 0)
                    RemoveChunk(_chunks[i]);
            }
        }

        /// <summary>Chunk에 엔티티가 추가된 뒤 가용 목록 상태를 갱신한다.</summary>
        internal void OnEntityAdded(Chunk chunk)
        {
            if (chunk.IsFull)
                RemoveNonFullChunk(chunk);
        }

        /// <summary>Chunk에서 엔티티가 제거된 뒤 가용/활성 목록 상태를 갱신한다.</summary>
        internal void OnEntityRemoved(Chunk chunk)
        {
            if (chunk.EntityCount == 0)
            {
                RemoveChunk(chunk);
                return;
            }

            if (chunk.NonFullIndex < 0)
            {
                chunk.NonFullIndex = _nonFullChunks.Count;
                _nonFullChunks.Add(chunk);
            }
        }

        /// <summary>
        /// 컴포넌트 ID로 이 Archetype 내 컴포넌트 인덱스를 찾는다.
        /// 없으면 -1 반환.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetComponentIndex(int componentId)
        {
            if ((uint)componentId < (uint)_componentIdToIndex.Length)
                return _componentIdToIndex[componentId];
            return -1;
        }

        #region Archetype Graph

        /// <summary>
        /// src Archetype → this(dst) 로 이동할 때 사용할 컴포넌트 매핑을 계산한다.
        /// 반환 배열: mapping[dstIndex] = srcIndex (-1이면 매칭 없음).
        /// </summary>
        public int[] ComputeComponentMapping(Archetype src)
        {
            var mapping = new int[ComponentInfos.Length];
            for (int d = 0; d < ComponentInfos.Length; d++)
                mapping[d] = src.GetComponentIndex(ComponentInfos[d].Id);
            return mapping;
        }

        /// <summary>AddComponent 전환 대상과 매핑을 캐시한다.</summary>
        public void SetAddEdge(int componentId, Archetype target, int[] mapping)
        {
            _addEdges[componentId] = (target, mapping);
        }

        /// <summary>RemoveComponent 전환 대상과 매핑을 캐시한다.</summary>
        public void SetRemoveEdge(int componentId, Archetype target, int[] mapping)
        {
            _removeEdges[componentId] = (target, mapping);
        }

        /// <summary>AddComponent 전환 대상과 매핑을 조회한다.</summary>
        public bool TryGetAddEdge(int componentId, out Archetype target, out int[] mapping)
        {
            if (_addEdges.TryGetValue(componentId, out var edge))
            {
                target = edge.Target;
                mapping = edge.Mapping;
                return true;
            }
            target = null;
            mapping = null;
            return false;
        }

        /// <summary>RemoveComponent 전환 대상과 매핑을 조회한다.</summary>
        public bool TryGetRemoveEdge(int componentId, out Archetype target, out int[] mapping)
        {
            if (_removeEdges.TryGetValue(componentId, out var edge))
            {
                target = edge.Target;
                mapping = edge.Mapping;
                return true;
            }
            target = null;
            mapping = null;
            return false;
        }

        #endregion

        private unsafe Chunk CreateChunk()
        {
            var buffer = _pool.Rent();
            return new Chunk(buffer, EntityCapacity, ComponentOffsets, ComponentInfos, this);
        }

        private static long CalculateLayoutSize(int capacity, ComponentInfo[] componentInfos,
            int[] componentOffsets = null)
        {
            long offset = (long)MemoryUtility.SizeOf<Entity>() * capacity;
            for (int i = 0; i < componentInfos.Length; i++)
            {
                int alignment = componentInfos[i].Alignment;
                offset = AlignUp(offset, alignment);

                if (componentOffsets != null)
                    componentOffsets[i] = checked((int)offset);

                offset += (long)componentInfos[i].Size * capacity;
            }
            return offset;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long AlignUp(long value, int alignment)
        {
            return checked(((value + alignment - 1) / alignment) * alignment);
        }

        private void RemoveNonFullChunk(Chunk chunk)
        {
            int index = chunk.NonFullIndex;
            if (index < 0) return;

            int lastIndex = _nonFullChunks.Count - 1;
            var last = _nonFullChunks[lastIndex];
            if (index != lastIndex)
            {
                _nonFullChunks[index] = last;
                last.NonFullIndex = index;
            }

            _nonFullChunks.RemoveAt(lastIndex);
            chunk.NonFullIndex = -1;
        }

        private unsafe void RemoveChunk(Chunk chunk)
        {
            RemoveNonFullChunk(chunk);

            int index = chunk.ActiveIndex;
            if (index < 0) return;

            int lastIndex = _chunks.Count - 1;
            var last = _chunks[lastIndex];
            if (index != lastIndex)
            {
                _chunks[index] = last;
                last.ActiveIndex = index;
            }

            _chunks.RemoveAt(lastIndex);
            chunk.ActiveIndex = -1;

            _pool.Return(chunk.Buffer);
            chunk.Dispose();
        }
    }
}
