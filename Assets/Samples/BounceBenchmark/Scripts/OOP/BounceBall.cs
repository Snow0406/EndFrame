// BounceBall.cs — OOP 방식 볼 (MonoBehaviour + Rigidbody + PhysX 물리)
// PhysX가 벽 충돌/반사를 전담하므로 Update 로직 없음

using UnityEngine;

namespace EndFrame.Samples.BounceBenchmark
{
    public sealed class BounceBall : MonoBehaviour
    {
        private Rigidbody _rb;

        public void Initialize(Vector2 velocity)
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezePositionZ
                            | RigidbodyConstraints.FreezeRotation;
            _rb.linearVelocity = new Vector3(velocity.x, velocity.y, 0f);
        }
    }
}
