// Query.cs — Archetype 필터링 + ForEach 순회
// BitSet 기반으로 매칭되는 Archetype을 수집하고, Chunk 단위로 순회

using System;
using System.Collections.Generic;

namespace EndFrame.Core.ECS
{
    // 컴포넌트 ref 접근을 위한 커스텀 델리게이트 (1~8 컴포넌트)
    public delegate void ActionRef<T1>(ref T1 c1);
    public delegate void ActionRef<T1, T2>(ref T1 c1, ref T2 c2);
    public delegate void ActionRef<T1, T2, T3>(ref T1 c1, ref T2 c2, ref T3 c3);
    public delegate void ActionRef<T1, T2, T3, T4>(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4);
    public delegate void ActionRef<T1, T2, T3, T4, T5>(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4, ref T5 c5);
    public delegate void ActionRef<T1, T2, T3, T4, T5, T6>(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4, ref T5 c5, ref T6 c6);
    public delegate void ActionRef<T1, T2, T3, T4, T5, T6, T7>(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4, ref T5 c5, ref T6 c6, ref T7 c7);
    public delegate void ActionRef<T1, T2, T3, T4, T5, T6, T7, T8>(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4, ref T5 c5, ref T6 c6, ref T7 c7, ref T8 c8);

    // Entity도 함께 전달하는 델리게이트
    public delegate void ActionRefEntity<T1>(Entity entity, ref T1 c1);
    public delegate void ActionRefEntity<T1, T2>(Entity entity, ref T1 c1, ref T2 c2);
    public delegate void ActionRefEntity<T1, T2, T3>(Entity entity, ref T1 c1, ref T2 c2, ref T3 c3);

    // Managed hot path용 struct 콜백. Generic constrained call을 통해 delegate 간접 호출 없이 순회한다.
    public interface IQueryAction<T1>
        where T1 : unmanaged
    {
        void Execute(ref T1 c1);
    }

    public interface IQueryAction<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        void Execute(ref T1 c1, ref T2 c2);
    }

    public interface IQueryAction<T1, T2, T3>
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged
    {
        void Execute(ref T1 c1, ref T2 c2, ref T3 c3);
    }

    public interface IQueryAction<T1, T2, T3, T4>
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged
        where T4 : unmanaged
    {
        void Execute(ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4);
    }

    // Entity가 필요한 struct 콜백은 일반 콜백과 overload가 충돌하지 않도록 별도 API를 사용한다.
    public interface IQueryEntityAction<T1>
        where T1 : unmanaged
    {
        void Execute(Entity entity, ref T1 c1);
    }

    public interface IQueryEntityAction<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        void Execute(Entity entity, ref T1 c1, ref T2 c2);
    }

    public interface IQueryEntityAction<T1, T2, T3>
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged
    {
        void Execute(Entity entity, ref T1 c1, ref T2 c2, ref T3 c3);
    }

    /// <summary>
    /// Query 빌더. With/Without 체이닝으로 컴포넌트 조건을 지정하고,
    /// ForEach로 매칭 엔티티를 순회한다.
    /// </summary>
    public sealed partial class QueryBuilder
    {
        private readonly World _world;
        private BitSet _withMask;
        private BitSet _withoutMask;

        // 캐시: 매칭된 Archetype 리스트
        private readonly List<Archetype> _matchedArchetypes = new();
        private int _scannedArchetypeCount;
        private bool _dirty = true;

        internal QueryBuilder(World world)
        {
            _world = world;
        }

        /// <summary>
        /// 반드시 포함해야 하는 컴포넌트를 지정한다.
        /// </summary>
        public QueryBuilder With<T>() where T : unmanaged
        {
            _withMask.Set(ComponentType.Of<T>().Id);
            _dirty = true;
            return this;
        }

        /// <summary>
        /// 포함하지 않아야 하는 컴포넌트를 지정한다.
        /// </summary>
        public QueryBuilder Without<T>() where T : unmanaged
        {
            _withoutMask.Set(ComponentType.Of<T>().Id);
            _dirty = true;
            return this;
        }

        /// <summary>
        /// 매칭되는 전체 엔티티 수를 반환한다.
        /// </summary>
        public int Count()
        {
            Refresh();
            int count = 0;
            for (int i = 0; i < _matchedArchetypes.Count; i++)
                count += _matchedArchetypes[i].EntityCount;
            return count;
        }

        #region Struct ForEach — Managed Hot Path

        /// <summary>
        /// struct 콜백으로 1개 컴포넌트를 순회한다. 콜백은 ref로 전달되어 상태 변경이 호출자에게 유지된다.
        /// </summary>
        public unsafe void ForEach<T1, TAction>(ref TAction action)
            where T1 : unmanaged
            where TAction : struct, IQueryAction<T1>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);

                    for (int e = 0; e < count; e++)
                        action.Execute(ref arr1[e]);
                }
            }
        }

        /// <summary>struct 콜백으로 2개 컴포넌트를 순회한다.</summary>
        public unsafe void ForEach<T1, T2, TAction>(ref TAction action)
            where T1 : unmanaged
            where T2 : unmanaged
            where TAction : struct, IQueryAction<T1, T2>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);

                    for (int e = 0; e < count; e++)
                        action.Execute(ref arr1[e], ref arr2[e]);
                }
            }
        }

        /// <summary>struct 콜백으로 3개 컴포넌트를 순회한다.</summary>
        public unsafe void ForEach<T1, T2, T3, TAction>(ref TAction action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where TAction : struct, IQueryAction<T1, T2, T3>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);

                    for (int e = 0; e < count; e++)
                        action.Execute(ref arr1[e], ref arr2[e], ref arr3[e]);
                }
            }
        }

        /// <summary>struct 콜백으로 4개 컴포넌트를 순회한다.</summary>
        public unsafe void ForEach<T1, T2, T3, T4, TAction>(ref TAction action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where T4 : unmanaged
            where TAction : struct, IQueryAction<T1, T2, T3, T4>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;
            int id4 = ComponentType.Of<T4>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);
                int ci4 = arch.GetComponentIndex(id4);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);
                    var arr4 = (T4*)chunk.GetComponentArray(ci4);

                    for (int e = 0; e < count; e++)
                        action.Execute(ref arr1[e], ref arr2[e], ref arr3[e], ref arr4[e]);
                }
            }
        }

        /// <summary>Entity와 1개 컴포넌트를 struct 콜백으로 순회한다.</summary>
        public unsafe void ForEachEntity<T1, TAction>(ref TAction action)
            where T1 : unmanaged
            where TAction : struct, IQueryEntityAction<T1>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);

                    for (int e = 0; e < count; e++)
                        action.Execute(entities[e], ref arr1[e]);
                }
            }
        }

        /// <summary>Entity와 2개 컴포넌트를 struct 콜백으로 순회한다.</summary>
        public unsafe void ForEachEntity<T1, T2, TAction>(ref TAction action)
            where T1 : unmanaged
            where T2 : unmanaged
            where TAction : struct, IQueryEntityAction<T1, T2>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);

                    for (int e = 0; e < count; e++)
                        action.Execute(entities[e], ref arr1[e], ref arr2[e]);
                }
            }
        }

        /// <summary>Entity와 3개 컴포넌트를 struct 콜백으로 순회한다.</summary>
        public unsafe void ForEachEntity<T1, T2, T3, TAction>(ref TAction action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where TAction : struct, IQueryEntityAction<T1, T2, T3>
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);

                    for (int e = 0; e < count; e++)
                        action.Execute(entities[e], ref arr1[e], ref arr2[e], ref arr3[e]);
                }
            }
        }

        #endregion

        #region ForEach — 1 Component

        public unsafe void ForEach<T1>(ActionRef<T1> action)
            where T1 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);

                    for (int e = 0; e < count; e++)
                        action(ref arr1[e]);
                }
            }
        }

        public unsafe void ForEach<T1>(ActionRefEntity<T1> action)
            where T1 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);

                    for (int e = 0; e < count; e++)
                        action(entities[e], ref arr1[e]);
                }
            }
        }

        #endregion

        #region ForEach — 2 Components

        public unsafe void ForEach<T1, T2>(ActionRef<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);

                    for (int e = 0; e < count; e++)
                        action(ref arr1[e], ref arr2[e]);
                }
            }
        }

        public unsafe void ForEach<T1, T2>(ActionRefEntity<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);

                    for (int e = 0; e < count; e++)
                        action(entities[e], ref arr1[e], ref arr2[e]);
                }
            }
        }

        #endregion

        #region ForEach — 3 Components

        public unsafe void ForEach<T1, T2, T3>(ActionRef<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);

                    for (int e = 0; e < count; e++)
                        action(ref arr1[e], ref arr2[e], ref arr3[e]);
                }
            }
        }

        public unsafe void ForEach<T1, T2, T3>(ActionRefEntity<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var entities = chunk.GetEntityArray();
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);

                    for (int e = 0; e < count; e++)
                        action(entities[e], ref arr1[e], ref arr2[e], ref arr3[e]);
                }
            }
        }

        #endregion

        #region ForEach — 4 Components

        public unsafe void ForEach<T1, T2, T3, T4>(ActionRef<T1, T2, T3, T4> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where T4 : unmanaged
        {
            Refresh();
            int id1 = ComponentType.Of<T1>().Id;
            int id2 = ComponentType.Of<T2>().Id;
            int id3 = ComponentType.Of<T3>().Id;
            int id4 = ComponentType.Of<T4>().Id;

            for (int a = 0; a < _matchedArchetypes.Count; a++)
            {
                var arch = _matchedArchetypes[a];
                int ci1 = arch.GetComponentIndex(id1);
                int ci2 = arch.GetComponentIndex(id2);
                int ci3 = arch.GetComponentIndex(id3);
                int ci4 = arch.GetComponentIndex(id4);

                for (int c = 0; c < arch.ChunkCount; c++)
                {
                    var chunk = arch.GetChunk(c);
                    int count = chunk.EntityCount;
                    var arr1 = (T1*)chunk.GetComponentArray(ci1);
                    var arr2 = (T2*)chunk.GetComponentArray(ci2);
                    var arr3 = (T3*)chunk.GetComponentArray(ci3);
                    var arr4 = (T4*)chunk.GetComponentArray(ci4);

                    for (int e = 0; e < count; e++)
                        action(ref arr1[e], ref arr2[e], ref arr3[e], ref arr4[e]);
                }
            }
        }

        #endregion

        #region BurstForEach — Managed Fallback (Source Generator가 Burst 버전으로 대체)

        // Source Generator 미적용 시 기존 managed ForEach로 fallback.
        // Source Generator가 .BurstForEach( 호출을 감지하여 Burst 컴파일 코드로 리다이렉트한다.

        [BurstForEachMarker]
        public void BurstForEach<T1>(ActionRef<T1> action)
            where T1 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1>(ActionRefEntity<T1> action)
            where T1 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1, T2>(ActionRef<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1, T2>(ActionRefEntity<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1, T2, T3>(ActionRef<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1, T2, T3>(ActionRefEntity<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEach<T1, T2, T3, T4>(ActionRef<T1, T2, T3, T4> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where T4 : unmanaged
        {
            ForEach(action);
        }

        // Source Generator가 적용되면 IJobParallelFor 경로로 대체된다.
        // Generator가 없는 환경에서는 동일한 결과를 보장하기 위해 순차 ForEach로 fallback한다.

        [BurstForEachMarker]
        public void BurstForEachParallel<T1>(ActionRef<T1> action)
            where T1 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1>(ActionRefEntity<T1> action)
            where T1 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1, T2>(ActionRef<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1, T2>(ActionRefEntity<T1, T2> action)
            where T1 : unmanaged
            where T2 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1, T2, T3>(ActionRef<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1, T2, T3>(ActionRefEntity<T1, T2, T3> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
        {
            ForEach(action);
        }

        [BurstForEachMarker]
        public void BurstForEachParallel<T1, T2, T3, T4>(ActionRef<T1, T2, T3, T4> action)
            where T1 : unmanaged
            where T2 : unmanaged
            where T3 : unmanaged
            where T4 : unmanaged
        {
            ForEach(action);
        }

        #endregion

        /// <summary>
        /// 매칭된 Archetype 목록을 반환한다 (Source Generator 전용).
        /// 호출 시 내부적으로 Refresh()를 수행한다.
        /// </summary>
        public IReadOnlyList<Archetype> GetMatchedArchetypes()
        {
            Refresh();
            return _matchedArchetypes;
        }

        private void Refresh()
        {
            if (_dirty)
            {
                _matchedArchetypes.Clear();
                _scannedArchetypeCount = 0;
            }

            int archetypeCount = _world.ArchetypeCount;
            if (_scannedArchetypeCount < archetypeCount)
            {
                _world.AppendMatchingArchetypes(
                    _withMask,
                    _withoutMask,
                    _scannedArchetypeCount,
                    archetypeCount,
                    _matchedArchetypes);

                _scannedArchetypeCount = archetypeCount;
            }

            _dirty = false;
        }
    }
}
