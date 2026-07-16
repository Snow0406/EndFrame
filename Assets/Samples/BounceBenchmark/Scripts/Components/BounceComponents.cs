// BounceComponents.cs — Bounce Benchmark ECS 컴포넌트
// 2D 탑뷰이므로 X, Y만 사용 (Z = 0 고정)

namespace EndFrame.Samples.BounceBenchmark
{
    public struct BouncePosition
    {
        public float X, Y;
    }

    public struct BounceVelocity
    {
        public float X, Y;
    }
}
