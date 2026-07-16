// ComponentType.cs — 컴포넌트 타입 레지스트리
// Type → int 매핑, SizeOf/AlignOf 캐시

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;

[assembly: InternalsVisibleTo("EndFrame.Core.Tests")]
[assembly: InternalsVisibleTo("EndFrame.Benchmarks")]

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// 컴포넌트 타입의 고유 ID와 메타데이터를 관리하는 정적 레지스트리.
    /// unmanaged 제약을 통해 Burst/네이티브 메모리 호환성을 보장한다.
    /// </summary>
    public static class ComponentType
    {
        // 타입 → 메타데이터 매핑 (auto-increment ID)
        private static readonly Dictionary<Type, ComponentInfo> s_Registry = new();
        private static int s_NextId;

        /// <summary>
        /// 컴포넌트 타입 T의 고유 정보를 조회한다. 최초 호출 시 자동 등록.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ComponentInfo Of<T>() where T : unmanaged
        {
            return Cache<T>.Info;
        }

        /// <summary>
        /// 등록된 전체 컴포넌트 타입 수를 반환한다.
        /// </summary>
        public static int Count => s_NextId;

        /// <summary>
        /// 레지스트리를 초기화한다. 테스트 용도.
        /// </summary>
        internal static void Reset()
        {
            s_Registry.Clear();
            s_NextId = 0;
        }

        /// <summary>
        /// 런타임 Type 객체로 ComponentInfo를 조회한다.
        /// 미등록 타입은 ArgumentException을 발생시킨다.
        /// </summary>
        public static ComponentInfo GetInfo(Type type)
        {
            if (s_Registry.TryGetValue(type, out var info))
                return info;
            throw new ArgumentException($"Unregistered component type: {type.Name}");
        }

        // 제네릭 정적 클래스를 통한 타입별 1회 초기화 (lock-free fast path)
        private static class Cache<T> where T : unmanaged
        {
            // ReSharper disable once StaticMemberInGenericType
            public static readonly ComponentInfo Info;

            static Cache()
            {
                var type = typeof(T);
                lock (s_Registry)
                {
                    if (!s_Registry.TryGetValue(type, out Info))
                    {
                        Info = new ComponentInfo(
                            id: s_NextId++,
                            size: UnsafeUtility.SizeOf<T>(),
                            alignment: UnsafeUtility.AlignOf<T>(),
                            type: type
                        );
                        s_Registry[type] = Info;
                    }
                }
            }
        }
    }

    /// <summary>
    /// 컴포넌트 타입의 메타데이터 (불변).
    /// </summary>
    public readonly struct ComponentInfo : IEquatable<ComponentInfo>
    {
        public readonly int Id;
        public readonly int Size;
        public readonly int Alignment;
        public readonly Type Type;

        public ComponentInfo(int id, int size, int alignment, Type type)
        {
            Id = id;
            Size = size;
            Alignment = alignment;
            Type = type;
        }

        public bool Equals(ComponentInfo other) => Id == other.Id;
        public override bool Equals(object obj) => obj is ComponentInfo other && Equals(other);
        public override int GetHashCode() => Id;
        public override string ToString() => $"ComponentInfo({Type?.Name}, Id={Id}, Size={Size})";

        public static bool operator ==(ComponentInfo left, ComponentInfo right) => left.Id == right.Id;
        public static bool operator !=(ComponentInfo left, ComponentInfo right) => left.Id != right.Id;
    }
}
