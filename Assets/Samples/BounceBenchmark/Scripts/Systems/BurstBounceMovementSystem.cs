// BurstBounceMovementSystem.cs — Burst 컴파일 이동 + AABB 벽 반사 (2D)
// Source Generator가 BurstForEach를 [BurstCompile] 커널로 변환

using EndFrame.Core.ECS;
using UnityEngine;

namespace EndFrame.Samples.BounceBenchmark
{
    public sealed partial class BurstBounceMovementSystem : SystemBase
    {
        private QueryBuilder _queryBuilder;
        private float _minX, _maxX, _minY, _maxY;

        public override void OnCreate(World world)
        {
            _queryBuilder = world.CreateQuery()
                .With<BouncePosition>()
                .With<BounceVelocity>();
        }

        public override void OnUpdate(World world)
        {
            // 필드 → 로컬 복사 (SG는 로컬 캡처만 지원, 필드 캡처 불가)
            float dt = Time.deltaTime;
            float minX = _minX, maxX = _maxX;
            float minY = _minY, maxY = _maxY;

            _queryBuilder.BurstForEach((ref BouncePosition pos, ref BounceVelocity vel) =>
                {
                    pos.X += vel.X * dt;
                    pos.Y += vel.Y * dt;

                    if (pos.X < minX)
                    {
                        pos.X = minX + (minX - pos.X);
                        vel.X = -vel.X;
                    }
                    else if (pos.X > maxX)
                    {
                        pos.X = maxX - (pos.X - maxX);
                        vel.X = -vel.X;
                    }

                    if (pos.Y < minY)
                    {
                        pos.Y = minY + (minY - pos.Y);
                        vel.Y = -vel.Y;
                    }
                    else if (pos.Y > maxY)
                    {
                        pos.Y = maxY - (pos.Y - maxY);
                        vel.Y = -vel.Y;
                    }
                });
        }
        
        public void SetBounds(float minX, float maxX, float minY, float maxY)
        {
            _minX = minX;
            _maxX = maxX;
            _minY = minY;
            _maxY = maxY;
        }
    }
}
