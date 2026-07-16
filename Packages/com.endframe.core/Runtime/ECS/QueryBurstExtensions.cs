// QueryBurstExtensions.cs — Burst ForEach를 위한 Chunk 단위 저수준 순회 API
// Source Generator가 생성한 코드에서 호출하는 내부 메서드.
// Chunk 단위로 콜백을 호출하여, 콜백 내에서 Burst FunctionPointer로 엔티티 루프를 실행한다.

using Unity.Collections;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// Burst/Job 실행에 필요한 Chunk 데이터만 담은 네이티브 호환 descriptor.
    /// descriptor가 살아있는 동안 World의 구조 변경을 수행하면 안 된다.
    /// </summary>
    public unsafe struct BurstChunkRange
    {
        public void* EntityArray;
        public void* Component0;
        public void* Component1;
        public void* Component2;
        public void* Component3;
        public int EntityCount;
    }

    // Chunk 단위 콜백 delegate (컴포넌트 수별)
    // 콜백은 Chunk당 1회 호출 — managed delegate 오버헤드 무시 가능
    public unsafe delegate void ChunkAction1(Chunk chunk, int ci0, int count);
    public unsafe delegate void ChunkAction2(Chunk chunk, int ci0, int ci1, int count);
    public unsafe delegate void ChunkAction3(Chunk chunk, int ci0, int ci1, int ci2, int count);
    public unsafe delegate void ChunkAction4(Chunk chunk, int ci0, int ci1, int ci2, int ci3, int count);

    // Entity 배열도 함께 전달하는 Chunk 콜백
    public unsafe delegate void ChunkActionEntity1(Chunk chunk, Entity* entities, int ci0, int count);
    public unsafe delegate void ChunkActionEntity2(Chunk chunk, Entity* entities, int ci0, int ci1, int count);
    public unsafe delegate void ChunkActionEntity3(Chunk chunk, Entity* entities, int ci0, int ci1, int ci2, int count);

    public sealed partial class QueryBuilder
    {
        #region Native Burst Chunk Ranges — Source Generator 전용

        /// <summary>
        /// World가 소유하는 Persistent descriptor를 빌리거나 재사용한다.
        /// 반환 배열을 Dispose하면 안 되며, 구조 변경 후에는 다시 조회해야 한다.
        /// </summary>
        public NativeArray<BurstChunkRange> GetBurstChunkRanges(
            int componentId0, bool includeEntity)
        {
            return GetBurstChunkRangesCore(
                componentId0, -1, -1, -1, 1, includeEntity);
        }

        public NativeArray<BurstChunkRange> GetBurstChunkRanges(
            int componentId0, int componentId1, bool includeEntity)
        {
            return GetBurstChunkRangesCore(
                componentId0, componentId1, -1, -1, 2, includeEntity);
        }

        public NativeArray<BurstChunkRange> GetBurstChunkRanges(
            int componentId0, int componentId1, int componentId2, bool includeEntity)
        {
            return GetBurstChunkRangesCore(
                componentId0, componentId1, componentId2, -1, 3, includeEntity);
        }

        public NativeArray<BurstChunkRange> GetBurstChunkRanges(
            int componentId0, int componentId1, int componentId2, int componentId3,
            bool includeEntity)
        {
            return GetBurstChunkRangesCore(
                componentId0, componentId1, componentId2, componentId3,
                4, includeEntity);
        }

        private NativeArray<BurstChunkRange> GetBurstChunkRangesCore(
            int componentId0, int componentId1, int componentId2, int componentId3,
            int componentCount, bool includeEntity)
        {
            return _world.GetCachedBurstChunkRanges(
                _withMask, _withoutMask,
                componentId0, componentId1, componentId2, componentId3,
                componentCount, includeEntity);
        }

        public NativeArray<BurstChunkRange> CreateBurstChunkRanges(
            int componentId0, bool includeEntity, Allocator allocator)
        {
            return CreateBurstChunkRangesCore(
                componentId0, -1, -1, -1, 1, includeEntity, allocator);
        }

        public NativeArray<BurstChunkRange> CreateBurstChunkRanges(
            int componentId0, int componentId1, bool includeEntity, Allocator allocator)
        {
            return CreateBurstChunkRangesCore(
                componentId0, componentId1, -1, -1, 2, includeEntity, allocator);
        }

        public NativeArray<BurstChunkRange> CreateBurstChunkRanges(
            int componentId0, int componentId1, int componentId2,
            bool includeEntity, Allocator allocator)
        {
            return CreateBurstChunkRangesCore(
                componentId0, componentId1, componentId2, -1, 3, includeEntity, allocator);
        }

        public NativeArray<BurstChunkRange> CreateBurstChunkRanges(
            int componentId0, int componentId1, int componentId2, int componentId3,
            bool includeEntity, Allocator allocator)
        {
            return CreateBurstChunkRangesCore(
                componentId0, componentId1, componentId2, componentId3,
                4, includeEntity, allocator);
        }

        private unsafe NativeArray<BurstChunkRange> CreateBurstChunkRangesCore(
            int componentId0, int componentId1, int componentId2, int componentId3,
            int componentCount, bool includeEntity, Allocator allocator)
        {
            Refresh();

            int chunkCount = 0;
            for (int a = 0; a < _matchedArchetypes.Count; a++)
                chunkCount += _matchedArchetypes[a].ChunkCount;

            var ranges = new NativeArray<BurstChunkRange>(
                chunkCount, allocator, NativeArrayOptions.UninitializedMemory);

            int rangeIndex = 0;
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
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

            return ranges;
        }

        #endregion

        #region ForEachChunkRaw — 1 Component

        /// <summary>
        /// Chunk 단위 저수준 순회 (1 컴포넌트). Source Generator 전용.
        /// 각 Chunk에 대해 컴포넌트 인덱스와 엔티티 수를 콜백으로 전달한다.
        /// 콜백 내에서 Burst FunctionPointer를 호출하여 LLVM 최적화된 엔티티 루프를 실행.
        /// </summary>
        public void ForEachChunkRaw(int componentId0, ChunkAction1 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, ci0, chunk.EntityCount);
                }
            }
        }

        /// <summary>Entity 배열 포함 Chunk 순회 (1 컴포넌트).</summary>
        public unsafe void ForEachChunkRaw(int componentId0, ChunkActionEntity1 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, chunk.GetEntityArray(), ci0, chunk.EntityCount);
                }
            }
        }

        #endregion

        #region ForEachChunkRaw — 2 Components

        /// <summary>Chunk 단위 저수준 순회 (2 컴포넌트).</summary>
        public void ForEachChunkRaw(int componentId0, int componentId1, ChunkAction2 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = arch.GetComponentIndex(componentId1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, ci0, ci1, chunk.EntityCount);
                }
            }
        }

        /// <summary>Entity 배열 포함 Chunk 순회 (2 컴포넌트).</summary>
        public unsafe void ForEachChunkRaw(int componentId0, int componentId1, ChunkActionEntity2 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = arch.GetComponentIndex(componentId1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, chunk.GetEntityArray(), ci0, ci1, chunk.EntityCount);
                }
            }
        }

        #endregion

        #region ForEachChunkRaw — 3 Components

        /// <summary>Chunk 단위 저수준 순회 (3 컴포넌트).</summary>
        public void ForEachChunkRaw(int componentId0, int componentId1, int componentId2, ChunkAction3 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = arch.GetComponentIndex(componentId1);
                int ci2 = arch.GetComponentIndex(componentId2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, ci0, ci1, ci2, chunk.EntityCount);
                }
            }
        }

        /// <summary>Entity 배열 포함 Chunk 순회 (3 컴포넌트).</summary>
        public unsafe void ForEachChunkRaw(int componentId0, int componentId1, int componentId2,
            ChunkActionEntity3 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = arch.GetComponentIndex(componentId1);
                int ci2 = arch.GetComponentIndex(componentId2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, chunk.GetEntityArray(), ci0, ci1, ci2, chunk.EntityCount);
                }
            }
        }

        #endregion

        #region ForEachChunkRaw — 4 Components

        /// <summary>Chunk 단위 저수준 순회 (4 컴포넌트).</summary>
        public void ForEachChunkRaw(int componentId0, int componentId1, int componentId2, int componentId3,
            ChunkAction4 action)
        {
            Refresh();
            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci0 = arch.GetComponentIndex(componentId0);
                int ci1 = arch.GetComponentIndex(componentId1);
                int ci2 = arch.GetComponentIndex(componentId2);
                int ci3 = arch.GetComponentIndex(componentId3);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    action(chunk, ci0, ci1, ci2, ci3, chunk.EntityCount);
                }
            }
        }

        #endregion
    }
}
