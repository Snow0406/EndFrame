// ECSInstancedRenderer.cs — RenderMeshIndirect로 ECS 엔티티를 1 드로우콜 렌더링
// float2 position만 GPU 업로드, 매트릭스는 셰이더에서 구성

using System;
using EndFrame.Core.ECS;
using UnityEngine;
using UnityEngine.Rendering;

namespace EndFrame.Samples.BounceBenchmark
{
    public sealed class ECSInstancedRenderer : IDisposable
    {
        private Mesh _mesh;
        private Material _material;

        private GraphicsBuffer _argsBuffer;
        private GraphicsBuffer _positionBuffer;
        private Vector2[] _positions;
        private int _bufferCapacity;

        private RenderParams _renderParams;
        private bool _initialized;

        public void Initialize(Mesh mesh, Material material, float scale)
        {
            _mesh = mesh;
            _material = material;

            // Scale은 uniform — 1회 설정
            _material.SetFloat("_Scale", scale);

            // IndirectArgs 버퍼 (5 uint)
            _argsBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.IndirectArguments,
                1,
                GraphicsBuffer.IndirectDrawIndexedArgs.size);

            _renderParams = new RenderParams(material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 1000f),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                renderingLayerMask = 0xFFFFFFFF
            };

            _initialized = true;
        }

        public void Render(QueryBuilder query)
        {
            if (!_initialized) return;

            int count = query.Count();
            if (count == 0) return;

            EnsureBufferCapacity(count);

            // BouncePosition → Vector2 (XY만 복사, 매트릭스 빌드 제거)
            int index = 0;
            var positions = _positions;

            query.ForEach((ref BouncePosition pos) =>
            {
                positions[index++] = new Vector2(pos.X, pos.Y);
            });

            // GPU 업로드 (8B/entity, 기존 64B 대비 8배 감소)
            _positionBuffer.SetData(_positions, 0, 0, count);

            // IndirectArgs 설정
            var args = new GraphicsBuffer.IndirectDrawIndexedArgs
            {
                indexCountPerInstance = _mesh.GetIndexCount(0),
                instanceCount = (uint)count,
                startIndex = 0,
                baseVertexIndex = 0,
                startInstance = 0
            };
            var argsArray = new GraphicsBuffer.IndirectDrawIndexedArgs[] { args };
            _argsBuffer.SetData(argsArray);

            // 셰이더에 포지션 버퍼 바인딩
            _material.SetBuffer("_InstancePositions", _positionBuffer);

            // 1 드로우콜 렌더링
            Graphics.RenderMeshIndirect(_renderParams, _mesh, _argsBuffer);
        }

        private void EnsureBufferCapacity(int count)
        {
            if (count <= _bufferCapacity) return;

            // 기존 버퍼 해제
            _positionBuffer?.Dispose();

            // NextPowerOfTwo로 리사이즈
            _bufferCapacity = NextPowerOfTwo(count);
            _positions = new Vector2[_bufferCapacity];

            _positionBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured,
                _bufferCapacity,
                8); // sizeof(Vector2) = 8 bytes
        }

        private static int NextPowerOfTwo(int v)
        {
            v--;
            v |= v >> 1;
            v |= v >> 2;
            v |= v >> 4;
            v |= v >> 8;
            v |= v >> 16;
            return v + 1;
        }

        public void Dispose()
        {
            _argsBuffer?.Dispose();
            _positionBuffer?.Dispose();
            _argsBuffer = null;
            _positionBuffer = null;
            _positions = null;
            _initialized = false;
        }
    }
}
