// MemoryUtility.cs — EndFrame 전용 네이티브 메모리 추상화 래퍼
// 내부: Unity.Collections.LowLevel.Unsafe.UnsafeUtility
// 외부: EndFrame.Core.Memory.MemoryUtility
// 향후 비Unity 포팅 시 이 파일만 교체 (Marshal.AllocHGlobal 등으로)

using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace EndFrame.Core.Memory
{
    /// <summary>
    /// Unity.UnsafeUtility를 래핑하는 EndFrame 전용 메모리 유틸리티.
    /// 모든 네이티브 메모리 연산은 이 클래스를 경유해야 한다.
    /// Allocator.Persistent를 기본 사용하여 프레임 경계를 넘는 할당을 지원.
    /// </summary>
    public static unsafe class MemoryUtility
    {
        /// <summary>
        /// 네이티브 메모리를 할당한다.
        /// </summary>
        /// <param name="size">바이트 수</param>
        /// <param name="alignment">정렬 (보통 4, 8, 16)</param>
        /// <returns>할당된 메모리 포인터</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void* Alloc(int size, int alignment)
        {
            return UnsafeUtility.Malloc(size, alignment, Allocator.Persistent);
        }

        /// <summary>
        /// 할당된 네이티브 메모리를 해제한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Free(void* ptr)
        {
            UnsafeUtility.Free(ptr, Allocator.Persistent);
        }

        /// <summary>
        /// 메모리를 복사한다 (겹치지 않는 영역).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void MemCpy(void* dst, void* src, int size)
        {
            UnsafeUtility.MemCpy(dst, src, size);
        }

        /// <summary>
        /// 메모리를 이동한다 (겹칠 수 있는 영역).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void MemMove(void* dst, void* src, int size)
        {
            UnsafeUtility.MemMove(dst, src, size);
        }

        /// <summary>
        /// 메모리를 0으로 초기화한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void MemClear(void* ptr, int size)
        {
            UnsafeUtility.MemClear(ptr, size);
        }

        /// <summary>
        /// unmanaged 타입 T의 바이트 크기를 반환한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SizeOf<T>() where T : unmanaged
        {
            return UnsafeUtility.SizeOf<T>();
        }

        /// <summary>
        /// unmanaged 타입 T의 정렬 요구사항을 반환한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int AlignOf<T>() where T : unmanaged
        {
            return UnsafeUtility.AlignOf<T>();
        }

        /// <summary>
        /// 포인터에서 T 값을 읽는다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T ReadElement<T>(void* ptr, int index) where T : unmanaged
        {
            return UnsafeUtility.ReadArrayElement<T>(ptr, index);
        }

        /// <summary>
        /// 포인터에 T 값을 쓴다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WriteElement<T>(void* ptr, int index, T value) where T : unmanaged
        {
            UnsafeUtility.WriteArrayElement(ptr, index, value);
        }
    }
}
