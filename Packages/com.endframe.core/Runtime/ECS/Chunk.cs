// Chunk.cs — 16KB SoA 메모리 블록
// 같은 Archetype의 엔티티들을 연속 메모리에 배치
// 컴포넌트별로 별도 배열(SoA)로 저장하여 캐시 효율을 극대화

using System;
using System.Runtime.CompilerServices;
using EndFrame.Core.Memory;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// 16KB 네이티브 메모리 블록에 엔티티와 컴포넌트를 SoA 레이아웃으로 저장한다.
    ///
    /// 메모리 레이아웃:
    /// [Entity 배열][Component0 배열][Component1 배열]...[ComponentN 배열]
    ///
    /// 각 배열은 EntityCapacity 크기로 사전 계산된 오프셋에 배치된다.
    /// </summary>
    public sealed unsafe class Chunk : IDisposable
    {
        private void* _buffer;
        private readonly int _entityCapacity;
        private int _entityCount;
        private readonly int[] _componentOffsets; // 컴포넌트별 SoA 시작 오프셋
        private readonly ComponentInfo[] _componentInfos;
        private readonly Archetype _owner;
        private int _initializedCount;
        private bool _disposed;

        // Archetype 목록에서의 위치. -1이면 해당 목록에 포함되지 않음.
        internal int ActiveIndex = -1;
        internal int NonFullIndex = -1;

        /// <summary>
        /// 새 Chunk를 생성한다.
        /// </summary>
        /// <param name="buffer">PoolAllocator에서 대여받은 16KB 블록</param>
        /// <param name="entityCapacity">이 Chunk에 저장 가능한 최대 엔티티 수</param>
        /// <param name="componentOffsets">컴포넌트별 SoA 배열의 시작 바이트 오프셋</param>
        /// <param name="componentInfos">컴포넌트 메타데이터</param>
        public Chunk(void* buffer, int entityCapacity, int[] componentOffsets,
            ComponentInfo[] componentInfos, Archetype owner = null)
        {
            _buffer = buffer;
            _entityCapacity = entityCapacity;
            _entityCount = 0;
            _componentOffsets = componentOffsets;
            _componentInfos = componentInfos;
            _owner = owner;
            _initializedCount = 0;
        }

        /// <summary>현재 저장된 엔티티 수.</summary>
        public int EntityCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _entityCount;
        }

        /// <summary>최대 저장 가능한 엔티티 수.</summary>
        public int EntityCapacity => _entityCapacity;

        /// <summary>더 이상 엔티티를 추가할 수 없는지 여부.</summary>
        public bool IsFull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _entityCount >= _entityCapacity;
        }

        /// <summary>내부 네이티브 버퍼 포인터.</summary>
        public void* Buffer => _buffer;

        /// <summary>
        /// Entity 배열의 시작 포인터를 반환한다.
        /// Entity는 항상 버퍼의 맨 앞에 위치한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entity* GetEntityArray()
        {
            return (Entity*)_buffer;
        }

        /// <summary>
        /// 지정된 컴포넌트 타입의 SoA 배열 포인터를 반환한다.
        /// </summary>
        /// <param name="componentIndex">Archetype 내에서의 컴포넌트 인덱스 (ComponentInfos 배열 기준)</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void* GetComponentArray(int componentIndex)
        {
            return (byte*)_buffer + _componentOffsets[componentIndex];
        }

        /// <summary>
        /// 특정 인덱스의 컴포넌트 데이터 포인터를 반환한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void* GetComponentPtr(int componentIndex, int entityIndex)
        {
            return (byte*)_buffer + _componentOffsets[componentIndex]
                   + entityIndex * _componentInfos[componentIndex].Size;
        }

        /// <summary>
        /// 엔티티를 추가하고, Chunk 내 인덱스를 반환한다.
        /// </summary>
        public int AddEntity(Entity entity)
        {
            if (_entityCount >= _entityCapacity)
                throw new InvalidOperationException("Chunk is full");

            int index = _entityCount;

            // 이전에 삭제된 슬롯을 재사용할 때 이전 컴포넌트 값이 노출되지 않도록 초기화한다.
            // 처음 사용하는 슬롯은 PoolAllocator가 이미 블록 전체를 초기화했으므로 건너뛴다.
            if (index < _initializedCount)
            {
                for (int c = 0; c < _componentInfos.Length; c++)
                {
                    int size = _componentInfos[c].Size;
                    var ptr = (byte*)_buffer + _componentOffsets[c] + index * size;
                    MemoryUtility.MemClear(ptr, size);
                }
            }
            else
            {
                _initializedCount = index + 1;
            }

            _entityCount++;
            GetEntityArray()[index] = entity;

            // non-full → full 경계에서만 Archetype 목록을 갱신한다.
            if (_entityCount == _entityCapacity)
                _owner?.OnEntityAdded(this);
            return index;
        }

        /// <summary>
        /// 지정 인덱스의 엔티티를 제거한다.
        /// 마지막 엔티티를 빈 슬롯으로 swap-back하여 배열 밀도를 유지한다.
        /// </summary>
        /// <returns>swap-back된 엔티티 (마지막이었으면 Entity.Null)</returns>
        public Entity RemoveEntity(int index)
        {
            bool wasFull = _entityCount == _entityCapacity;
            int lastIndex = _entityCount - 1;
            Entity movedEntity = Entity.Null;

            if (index < lastIndex)
            {
                // 마지막 엔티티를 빈 슬롯으로 이동 (swap-back)
                var entities = GetEntityArray();
                movedEntity = entities[lastIndex];
                entities[index] = movedEntity;

                // 모든 컴포넌트 데이터도 swap-back
                for (int c = 0; c < _componentInfos.Length; c++)
                {
                    int size = _componentInfos[c].Size;
                    var dst = (byte*)_buffer + _componentOffsets[c] + index * size;
                    var src = (byte*)_buffer + _componentOffsets[c] + lastIndex * size;
                    MemoryUtility.MemCpy(dst, src, size);
                }
            }

            _entityCount--;

            // full → non-full 또는 non-full → empty 경계에서만 목록을 갱신한다.
            if (wasFull || _entityCount == 0)
                _owner?.OnEntityRemoved(this);
            return movedEntity;
        }

        /// <summary>
        /// src Chunk의 entityIndex에 있는 엔티티+컴포넌트 데이터를 이 Chunk로 복사한다.
        /// 두 Chunk 간 공통 컴포넌트만 복사된다.
        /// </summary>
        /// <param name="entity">복사할 엔티티</param>
        /// <param name="srcChunk">원본 Chunk</param>
        /// <param name="srcIndex">원본 인덱스</param>
        /// <param name="srcInfos">원본 Archetype의 ComponentInfo 배열</param>
        /// <param name="srcOffsets">원본 Archetype의 컴포넌트 오프셋</param>
        /// <returns>이 Chunk 내에서의 새 인덱스</returns>
        public int CopyEntityFrom(Entity entity, Chunk srcChunk, int srcIndex,
            ComponentInfo[] srcInfos, int[] srcOffsets)
        {
            int dstIndex = AddEntity(entity);

            // 공통 컴포넌트 복사 — O(N*M) but N, M은 컴포넌트 수(보통 < 10)
            for (int d = 0; d < _componentInfos.Length; d++)
            {
                for (int s = 0; s < srcInfos.Length; s++)
                {
                    if (_componentInfos[d].Id == srcInfos[s].Id)
                    {
                        int size = _componentInfos[d].Size;
                        var dst = (byte*)_buffer + _componentOffsets[d] + dstIndex * size;
                        var src = (byte*)srcChunk._buffer + srcOffsets[s] + srcIndex * size;
                        MemoryUtility.MemCpy(dst, src, size);
                        break;
                    }
                }
            }

            return dstIndex;
        }

        /// <summary>
        /// 사전 계산된 컴포넌트 매핑을 사용하여 엔티티+컴포넌트 데이터를 복사한다.
        /// O(N) 복사 (N = dst 컴포넌트 수).
        /// </summary>
        /// <param name="entity">복사할 엔티티</param>
        /// <param name="srcChunk">원본 Chunk</param>
        /// <param name="srcIndex">원본 인덱스</param>
        /// <param name="srcOffsets">원본 Archetype의 컴포넌트 오프셋</param>
        /// <param name="componentMapping">mapping[dstIndex] = srcIndex (-1이면 매칭 없음)</param>
        /// <returns>이 Chunk 내에서의 새 인덱스</returns>
        public int CopyEntityFrom(Entity entity, Chunk srcChunk, int srcIndex,
            int[] srcOffsets, int[] componentMapping)
        {
            int dstIndex = AddEntity(entity);

            for (int d = 0; d < componentMapping.Length; d++)
            {
                int s = componentMapping[d];
                if (s >= 0)
                {
                    int size = _componentInfos[d].Size;
                    var dst = (byte*)_buffer + _componentOffsets[d] + dstIndex * size;
                    var src = (byte*)srcChunk._buffer + srcOffsets[s] + srcIndex * size;
                    MemoryUtility.MemCpy(dst, src, size);
                }
            }

            return dstIndex;
        }

        public void Dispose()
        {
            // 버퍼는 PoolAllocator가 관리하므로 여기서 해제하지 않음.
            // Archetype이 Chunk를 제거할 때 PoolAllocator.Return()을 호출.
            _buffer = null;
            _disposed = true;
        }
    }
}
