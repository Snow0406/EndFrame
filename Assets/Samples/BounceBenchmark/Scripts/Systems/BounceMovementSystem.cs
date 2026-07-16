// BounceMovementSystem.cs — 이동 + AABB 벽 반사 (2D)
// Position += Velocity * dt, 경계 초과 시 반사

using EndFrame.Core.ECS;
using UnityEngine;

namespace EndFrame.Samples.BounceBenchmark
{
    public sealed class BounceMovementSystem : SystemBase
    {
        private QueryBuilder _query;
        private float _minX, _maxX, _minY, _maxY;

        public void SetBounds(float minX, float maxX, float minY, float maxY)
        {
            _minX = minX;
            _maxX = maxX;
            _minY = minY;
            _maxY = maxY;
        }

        public override void OnCreate(World world)
        {
            _query = world.CreateQuery()
                .With<BouncePosition>()
                .With<BounceVelocity>();
        }

        public override void OnUpdate(World world)
        {
            float dt = Time.deltaTime;
            float minX = _minX, maxX = _maxX;
            float minY = _minY, maxY = _maxY;

            _query.ForEach((ref BouncePosition pos, ref BounceVelocity vel) =>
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
                    pos.X = maxX - (maxX - pos.X);
                    vel.X = -vel.X;
                }

                if (pos.Y < minY)
                {
                    pos.Y = minY + (minY - pos.Y);
                    vel.Y = -vel.Y;
                }
                else if (pos.Y > maxY)
                {
                    pos.Y = maxY - (maxY - pos.Y);
                    vel.Y = -vel.Y;
                }
            });
        }
    }
}
