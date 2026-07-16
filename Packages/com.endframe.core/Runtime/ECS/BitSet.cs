// BitSet.cs — 고정 크기 비트마스크
// Archetype 컴포넌트 조합을 256비트로 표현

using System;
using System.Runtime.CompilerServices;

namespace EndFrame.Core.ECS
{
    /// <summary>
    /// 256비트 고정 크기 비트마스크. 4개의 ulong으로 최대 256개 컴포넌트 타입을 표현한다.
    /// Archetype 매칭의 핵심 구조체로, 비트 연산으로 O(1) 포함 관계를 판별한다.
    /// </summary>
    public struct BitSet : IEquatable<BitSet>
    {
        // 256비트 = 4 × 64비트
        private ulong _b0, _b1, _b2, _b3;

        /// <summary>
        /// 지정한 비트를 1로 설정한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index)
        {
            switch (index >> 6) // index / 64
            {
                case 0: _b0 |= 1UL << (index & 63); break;
                case 1: _b1 |= 1UL << (index & 63); break;
                case 2: _b2 |= 1UL << (index & 63); break;
                case 3: _b3 |= 1UL << (index & 63); break;
                default: throw new ArgumentOutOfRangeException(nameof(index), "BitSet supports 0~255");
            }
        }

        /// <summary>
        /// 지정한 비트를 0으로 클리어한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear(int index)
        {
            switch (index >> 6)
            {
                case 0: _b0 &= ~(1UL << (index & 63)); break;
                case 1: _b1 &= ~(1UL << (index & 63)); break;
                case 2: _b2 &= ~(1UL << (index & 63)); break;
                case 3: _b3 &= ~(1UL << (index & 63)); break;
                default: throw new ArgumentOutOfRangeException(nameof(index), "BitSet supports 0~255");
            }
        }

        /// <summary>
        /// 지정한 비트가 설정되어 있는지 확인한다.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool Has(int index)
        {
            return (index >> 6) switch
            {
                0 => (_b0 & (1UL << (index & 63))) != 0,
                1 => (_b1 & (1UL << (index & 63))) != 0,
                2 => (_b2 & (1UL << (index & 63))) != 0,
                3 => (_b3 & (1UL << (index & 63))) != 0,
                _ => throw new ArgumentOutOfRangeException(nameof(index), "BitSet supports 0~255")
            };
        }

        /// <summary>
        /// other의 모든 비트가 this에 포함되어 있는지 확인한다 (부분 집합 판별).
        /// Archetype 매칭에서 Query 조건이 Archetype에 포함되는지 검사할 때 사용.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool ContainsAll(in BitSet other)
        {
            return (_b0 & other._b0) == other._b0
                && (_b1 & other._b1) == other._b1
                && (_b2 & other._b2) == other._b2
                && (_b3 & other._b3) == other._b3;
        }

        /// <summary>
        /// other와 하나라도 겹치는 비트가 있는지 확인한다.
        /// Without 필터링에 사용: 하나라도 겹치면 제외.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool ContainsAny(in BitSet other)
        {
            return (_b0 & other._b0) != 0
                || (_b1 & other._b1) != 0
                || (_b2 & other._b2) != 0
                || (_b3 & other._b3) != 0;
        }

        /// <summary>
        /// 모든 비트가 0인지 확인한다.
        /// </summary>
        public bool IsEmpty => _b0 == 0 && _b1 == 0 && _b2 == 0 && _b3 == 0;

        public bool Equals(BitSet other)
        {
            return _b0 == other._b0 && _b1 == other._b1
                && _b2 == other._b2 && _b3 == other._b3;
        }

        public override bool Equals(object obj) => obj is BitSet other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = (int)_b0 ^ (int)(_b0 >> 32);
                hash = hash * 397 ^ (int)_b1 ^ (int)(_b1 >> 32);
                hash = hash * 397 ^ (int)_b2 ^ (int)(_b2 >> 32);
                hash = hash * 397 ^ (int)_b3 ^ (int)(_b3 >> 32);
                return hash;
            }
        }

        public static bool operator ==(BitSet left, BitSet right) => left.Equals(right);
        public static bool operator !=(BitSet left, BitSet right) => !left.Equals(right);
    }
}
