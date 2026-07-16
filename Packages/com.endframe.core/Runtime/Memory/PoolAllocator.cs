// PoolAllocator.cs — 16KB 블록 풀링 할당기
// MemoryUtility를 경유하여 네이티브 메모리를 관리
// Chunk가 사용하는 메모리 블록을 풀링하여 할당/해제 오버헤드를 최소화

using System;
using System.Runtime.CompilerServices;

namespace EndFrame.Core.Memory
{
    /// <summary>
    /// 고정 크기(기본 16KB) 네이티브 메모리 블록을 풀링하는 할당기.
    /// Chunk 메모리를 효율적으로 재사용하며, IDisposable로 누수를 방지한다.
    /// </summary>
    public sealed unsafe class PoolAllocator : IDisposable
    {
        /// <summary>
        /// 기본 블록 크기: 16KB. CPU L1 캐시 친화적.
        /// </summary>
        public const int DefaultBlockSize = 16 * 1024;

        private readonly int _blockSize;
        private readonly int _alignment;

        // free list: 반환된 블록 포인터 스택
        private void*[] _freeBlocks;
        private int _freeCount;

        // 전체 할당 추적 (Dispose 시 전부 해제)
        private void*[] _allBlocks;
        private int _allCount;

        private bool _disposed;

        public PoolAllocator(int initialCapacity = 64, int blockSize = DefaultBlockSize, int alignment = 16)
        {
            _blockSize = blockSize;
            _alignment = alignment;

            _freeBlocks = new void*[initialCapacity];
            _freeCount = 0;

            _allBlocks = new void*[initialCapacity];
            _allCount = 0;
        }

        /// <summary>
        /// 할당된 블록의 크기 (바이트).
        /// </summary>
        public int BlockSize => _blockSize;

        /// <summary>
        /// 할당된 블록 시작 주소의 정렬 단위.
        /// </summary>
        public int Alignment => _alignment;

        /// <summary>
        /// 현재 풀에서 재사용 가능한 블록 수.
        /// </summary>
        public int FreeCount => _freeCount;

        /// <summary>
        /// 지금까지 할당된 전체 블록 수.
        /// </summary>
        public int TotalAllocated => _allCount;

        /// <summary>
        /// 풀에서 블록을 대여한다. free list에 있으면 재사용, 없으면 새로 할당.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void* Rent()
        {
            ThrowIfDisposed();

            if (_freeCount > 0)
            {
                var reusedBlock = _freeBlocks[--_freeCount];
                MemoryUtility.MemClear(reusedBlock, _blockSize);
                return reusedBlock;
            }

            // 새 블록 할당
            var ptr = MemoryUtility.Alloc(_blockSize, _alignment);
            MemoryUtility.MemClear(ptr, _blockSize);
            TrackBlock(ptr);
            return ptr;
        }

        /// <summary>
        /// 블록을 풀에 반환한다. 메모리를 해제하지 않고 재사용 대기열에 추가.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Return(void* ptr)
        {
            ThrowIfDisposed();

            // free list 확장
            if (_freeCount >= _freeBlocks.Length)
            {
                var newFree = new void*[_freeBlocks.Length * 2];
                Array.Copy(_freeBlocks, newFree, _freeBlocks.Length);
                _freeBlocks = newFree;
            }
            _freeBlocks[_freeCount++] = ptr;
        }

        /// <summary>
        /// 모든 할당된 메모리를 해제한다. 반드시 호출해야 한다.
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < _allCount; i++)
            {
                if (_allBlocks[i] != null)
                {
                    MemoryUtility.Free(_allBlocks[i]);
                    _allBlocks[i] = null;
                }
            }
            _freeCount = 0;
            _allCount = 0;
        }

        private void TrackBlock(void* ptr)
        {
            if (_allCount >= _allBlocks.Length)
            {
                var newAll = new void*[_allBlocks.Length * 2];
                Array.Copy(_allBlocks, newAll, _allBlocks.Length);
                _allBlocks = newAll;
            }
            _allBlocks[_allCount++] = ptr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PoolAllocator));
        }
    }
}
