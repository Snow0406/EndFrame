// Entity.cs — ECS 엔티티 핸들
// Id + Version 조합으로 재사용 감지

using System;
using System.Runtime.CompilerServices;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// ECS 엔티티의 경량 핸들.
    /// Id는 배열 인덱스로 사용되며, Version은 재사용 후 dangling reference를 감지한다.
    /// </summary>
    public readonly struct Entity : IEquatable<Entity>
    {
        public readonly int Id;
        public readonly int Version;

        /// <summary>
        /// 유효하지 않은 엔티티를 나타내는 상수. Id = -1, Version = 0.
        /// </summary>
        public static readonly Entity Null = new(-1, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entity(int id, int version)
        {
            Id = id;
            Version = version;
        }

        /// <summary>
        /// 이 엔티티가 Null인지 확인한다.
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Id < 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Entity other) => Id == other.Id && Version == other.Version;

        public override bool Equals(object obj) => obj is Entity other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => Id * 397 ^ Version;

        public override string ToString() => $"Entity({Id}:{Version})";

        public static bool operator ==(Entity left, Entity right) => left.Equals(right);
        public static bool operator !=(Entity left, Entity right) => !left.Equals(right);
    }
}
