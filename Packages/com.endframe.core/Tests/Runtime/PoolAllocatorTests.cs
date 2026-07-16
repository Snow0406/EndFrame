using System;
using NUnit.Framework;
using EndFrame.Core.Memory;

namespace EndFrame.Core.Tests
{
    [TestFixture]
    public unsafe class PoolAllocatorTests
    {
        [Test]
        public void Rent_ReturnsNonNullPointer()
        {
            using var pool = new PoolAllocator();
            var ptr = pool.Rent();
            Assert.IsTrue(ptr != null);
        }

        [Test]
        public void Rent_ReturnsBlockOfCorrectSize()
        {
            using var pool = new PoolAllocator(blockSize: 1024);
            Assert.AreEqual(1024, pool.BlockSize);
        }

        [Test]
        public void Rent_Return_Rent_ReusesBlock()
        {
            using var pool = new PoolAllocator();
            var ptr1 = pool.Rent();
            pool.Return(ptr1);
            var ptr2 = pool.Rent();
            Assert.IsTrue(ptr1 == ptr2); // 같은 포인터 재사용
        }

        [Test]
        public void Rent_MultipleBlocks_AreDifferent()
        {
            using var pool = new PoolAllocator();
            var ptr1 = pool.Rent();
            var ptr2 = pool.Rent();
            Assert.IsTrue(ptr1 != ptr2);
        }

        [Test]
        public void FreeCount_TracksCorrectly()
        {
            using var pool = new PoolAllocator();
            Assert.AreEqual(0, pool.FreeCount);

            var ptr1 = pool.Rent();
            var ptr2 = pool.Rent();
            Assert.AreEqual(0, pool.FreeCount);

            pool.Return(ptr1);
            Assert.AreEqual(1, pool.FreeCount);

            pool.Return(ptr2);
            Assert.AreEqual(2, pool.FreeCount);

            pool.Rent(); // 재사용
            Assert.AreEqual(1, pool.FreeCount);
        }

        [Test]
        public void TotalAllocated_TracksNewAllocationsOnly()
        {
            using var pool = new PoolAllocator();
            Assert.AreEqual(0, pool.TotalAllocated);

            var ptr = pool.Rent();
            Assert.AreEqual(1, pool.TotalAllocated);

            pool.Return(ptr);
            pool.Rent(); // 재사용, 새 할당 아님
            Assert.AreEqual(1, pool.TotalAllocated);
        }

        [Test]
        public void Dispose_FreesAllMemory()
        {
            var pool = new PoolAllocator();
            pool.Rent();
            pool.Rent();
            pool.Rent();
            pool.Dispose();

            // Dispose 후 접근 시도 → ObjectDisposedException
            Assert.Throws<ObjectDisposedException>(() => pool.Rent());
            Assert.Throws<ObjectDisposedException>(() => pool.Return(null));
        }

        [Test]
        public void Dispose_CanBeCalledMultipleTimes()
        {
            var pool = new PoolAllocator();
            pool.Rent();
            pool.Dispose();
            Assert.DoesNotThrow(() => pool.Dispose()); // 중복 호출 안전
        }

        [Test]
        public void AutoExpand_FreeList()
        {
            using var pool = new PoolAllocator(initialCapacity: 2);
            var ptrs = new void*[10];
            for (int i = 0; i < 10; i++)
                ptrs[i] = pool.Rent();
            for (int i = 0; i < 10; i++)
                pool.Return(ptrs[i]);

            Assert.AreEqual(10, pool.FreeCount);

            // 재사용 확인
            for (int i = 0; i < 10; i++)
                pool.Rent();
            Assert.AreEqual(0, pool.FreeCount);
        }

        [Test]
        public void Rent_ClearsMemory()
        {
            using var pool = new PoolAllocator(blockSize: 256);
            var ptr = (byte*)pool.Rent();

            // 새 할당은 0으로 클리어되어야 한다
            for (int i = 0; i < 256; i++)
                Assert.AreEqual(0, ptr[i]);
        }

        [Test]
        public void Rent_ReusedBlock_ClearsMemory()
        {
            using var pool = new PoolAllocator(blockSize: 256);
            var ptr = (byte*)pool.Rent();
            for (int i = 0; i < 256; i++)
                ptr[i] = 0xFF;

            pool.Return(ptr);
            var reused = (byte*)pool.Rent();

            Assert.AreEqual((System.IntPtr)ptr, (System.IntPtr)reused);
            for (int i = 0; i < 256; i++)
                Assert.AreEqual(0, reused[i]);
        }
    }
}
