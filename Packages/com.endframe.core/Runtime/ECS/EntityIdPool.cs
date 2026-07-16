// EntityIdPool.cs — 엔티티 ID 재활용 풀
// Free list 방식으로 ID를 재사용하고, Version으로 dangling reference를 방지

using System.Runtime.CompilerServices;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// Free list 기반 엔티티 ID 풀.
    /// Rent()로 ID를 발급하고, Return()으로 반환하면 Version이 증가한다.
    /// 이를 통해 삭제된 엔티티에 대한 참조를 IsAlive()로 감지할 수 있다.
    /// </summary>
    public sealed class EntityIdPool
    {
        // 엔티티별 현재 Version (인덱스 = ID)
        private int[] _versions;
        // free list: 재사용 가능한 ID 스택
        private int[] _freeIds;
        private int _freeCount;
        // 지금까지 발급된 최대 ID + 1
        private int _nextNewId;

        public EntityIdPool(int initialCapacity = 1024)
        {
            _versions = new int[initialCapacity];
            _freeIds = new int[initialCapacity];
            _freeCount = 0;
            _nextNewId = 0;
        }

        /// <summary>
        /// 현재 살아있는 엔티티 수.
        /// </summary>
        public int AliveCount => _nextNewId - _freeCount;

        /// <summary>지금까지 발급한 새 ID의 상한(다음 신규 ID).</summary>
        internal int IssuedCount => _nextNewId;

        /// <summary>
        /// 현재 free list를 우선 재사용해 지정 개수를 Rent한 뒤 필요한 ID 용량을 반환한다.
        /// 반환값은 최대 ID가 아니라 배열의 최소 길이(exclusive upper bound)다.
        /// </summary>
        internal int GetRequiredCapacityAfterRent(int count)
        {
            if (count < 0)
                throw new System.ArgumentOutOfRangeException(nameof(count));

            int newIdCount = count - _freeCount;
            if (newIdCount < 0) newIdCount = 0;
            return checked(_nextNewId + newIdCount);
        }

        /// <summary>
        /// 새 ID를 발급하거나 재활용한다. (id, version) 튜플을 반환.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entity Rent()
        {
            int id;
            if (_freeCount > 0)
            {
                id = _freeIds[--_freeCount];
            }
            else
            {
                id = _nextNewId++;
                EnsureCapacity(id);
            }

            return new Entity(id, _versions[id]);
        }

        /// <summary>
        /// ID를 반환한다. Version이 자동 증가하여 이전 핸들을 무효화.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Return(Entity entity)
        {
            int id = entity.Id;
            // Version 증가 → 이전 핸들 무효화
            _versions[id]++;

            // free list에 push
            if (_freeCount >= _freeIds.Length)
            {
                var newFree = new int[_freeIds.Length * 2];
                System.Array.Copy(_freeIds, newFree, _freeIds.Length);
                _freeIds = newFree;
            }
            _freeIds[_freeCount++] = id;
        }

        /// <summary>
        /// 주어진 엔티티가 아직 유효한지 확인한다.
        /// ID가 범위 내에 있고, Version이 현재 Version과 일치하면 살아있다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsAlive(Entity entity)
        {
            int id = entity.Id;
            return id >= 0 && id < _nextNewId && _versions[id] == entity.Version;
        }

        /// <summary>
        /// 지정 ID의 현재 Version을 반환한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetVersion(int id) => _versions[id];

        private void EnsureCapacity(int id)
        {
            if (id < _versions.Length) return;
            int newSize = _versions.Length * 2;
            while (newSize <= id) newSize *= 2;

            var newVersions = new int[newSize];
            System.Array.Copy(_versions, newVersions, _versions.Length);
            _versions = newVersions;
        }
    }
}
