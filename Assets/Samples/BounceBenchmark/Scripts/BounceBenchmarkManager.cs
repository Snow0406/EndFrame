// BounceBenchmarkManager.cs — OOP vs ECS vs ECS Burst 벤치마크 오케스트레이터
// IMGUI로 모드 전환, 엔티티 수 조절, FPS 표시

using System.Collections.Generic;
using EndFrame.Core.ECS;
using UnityEngine;

namespace EndFrame.Samples.BounceBenchmark
{
    public sealed class BounceBenchmarkManager : MonoBehaviour
    {
        // ── Inspector ──
        [SerializeField] private Mesh _ballMesh;
        [SerializeField] private Material _oopMaterial;
        [SerializeField] private Material _ecsMaterial;
        [SerializeField] private float _ballScale = 0.3f;
        [SerializeField] private float _minSpeed = 5f;
        [SerializeField] private float _maxSpeed = 15f;
        [SerializeField] private Vector2 _boundsSize = new(20f, 15f);

        // ── 모드 관리 ──
        private enum Mode { None, OOP, ECS, ECSBurst }
        private Mode _currentMode = Mode.None;

        // ── OOP ──
        private readonly List<GameObject> _oopBalls = new();
        private readonly List<GameObject> _walls = new();
        private GameObject _ballPrefab;
        private PhysicsMaterial _bounceMaterial;
        private const int BallLayer = 8; // User Layer 8

        // ── ECS ──
        private World _ecsWorld;
        private BounceMovementSystem _movementSystem;
        private ECSInstancedRenderer _renderer;
        private QueryBuilder _renderQuery;

        // ── GUI ──
        private float _logCount = 3f; // log10(1000) = 3
        private int _entityCount = 1000;
        private int _lastAppliedCount;
        private const float LogMin = 2f;   // 10^2 = 100
        private const float LogMax = 5.7f; // 10^5.7 ≈ 500000

        // ── FPS 계측 ──
        private float _fpsTimer;
        private int _fpsFrameCount;
        private float _currentFps;
        private float _currentFrameTime;

        private void Start()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;

            CreateBallPrefab();
            SetupBallLayer();
        }

        private void Update()
        {
            // FPS 계측 (0.5초 평균)
            _fpsTimer += Time.unscaledDeltaTime;
            _fpsFrameCount++;
            if (_fpsTimer >= 0.5f)
            {
                _currentFps = _fpsFrameCount / _fpsTimer;
                _currentFrameTime = _fpsTimer / _fpsFrameCount * 1000f;
                _fpsTimer = 0f;
                _fpsFrameCount = 0;
            }

            // 슬라이더 드래그 종료 시 자동 적용
            if (_currentMode != Mode.None && _entityCount != _lastAppliedCount && !Input.GetMouseButton(0))
            {
                _lastAppliedCount = _entityCount;
                switch (_currentMode)
                {
                    case Mode.OOP: SwitchToOOP(); break;
                    case Mode.ECS: SwitchToECS(); break;
                    case Mode.ECSBurst: SwitchToECSBurst(); break;
                }
            }

            // ECS / ECS Burst 업데이트
            if ((_currentMode == Mode.ECS || _currentMode == Mode.ECSBurst) && _ecsWorld != null)
            {
                _ecsWorld.Update();
                _renderer?.Render(_renderQuery);
            }
        }

        private void OnDestroy()
        {
            CleanupCurrentMode();
            if (_ballPrefab != null) Destroy(_ballPrefab);
            if (_bounceMaterial != null) Destroy(_bounceMaterial);
        }

        #region Prefab & Layer Setup

        private void CreateBallPrefab()
        {
            _bounceMaterial = new PhysicsMaterial("BounceBall")
            {
                bounciness = 1f,
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };

            _ballPrefab = new GameObject("BallPrefab");
            _ballPrefab.SetActive(false);
            _ballPrefab.layer = BallLayer;

            var mf = _ballPrefab.AddComponent<MeshFilter>();
            mf.sharedMesh = _ballMesh;

            var mr = _ballPrefab.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _oopMaterial;

            var sc = _ballPrefab.AddComponent<SphereCollider>();
            sc.sharedMaterial = _bounceMaterial;

            var rb = _ballPrefab.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            _ballPrefab.AddComponent<BounceBall>();
        }

        private void SetupBallLayer()
        {
            Physics.IgnoreLayerCollision(BallLayer, BallLayer, true);
        }

        #endregion

        #region Mode Switching

        private void SwitchToOOP()
        {
            CleanupCurrentMode();
            _currentMode = Mode.OOP;
            _lastAppliedCount = _entityCount;

            CreateWalls();

            float halfW = _boundsSize.x * 0.5f;
            float halfH = _boundsSize.y * 0.5f;

            for (int i = 0; i < _entityCount; i++)
            {
                float x = Random.Range(-halfW + _ballScale, halfW - _ballScale);
                float y = Random.Range(-halfH + _ballScale, halfH - _ballScale);

                var go = Instantiate(_ballPrefab, new Vector3(x, y, 0f), Quaternion.identity);
                go.transform.localScale = Vector3.one * _ballScale;
                go.SetActive(true);

                float speed = Random.Range(_minSpeed, _maxSpeed);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
                go.GetComponent<BounceBall>().Initialize(velocity);

                _oopBalls.Add(go);
            }
        }

        private void SwitchToECS()
        {
            SetupECSWorld(Mode.ECS);
        }

        private void SwitchToECSBurst()
        {
            SetupECSWorld(Mode.ECSBurst);
        }

        private void SetupECSWorld(Mode mode)
        {
            CleanupCurrentMode();
            _currentMode = mode;
            _lastAppliedCount = _entityCount;

            float halfW = _boundsSize.x * 0.5f;
            float halfH = _boundsSize.y * 0.5f;
            float innerHalfW = halfW - _ballScale * 0.5f;
            float innerHalfH = halfH - _ballScale * 0.5f;

            // World 생성 + System 등록
            _ecsWorld = new World(_entityCount);

            if (mode == Mode.ECSBurst)
            {
                var burstSystem = _ecsWorld.AddSystem<BurstBounceMovementSystem>();
                burstSystem.SetBounds(-innerHalfW, innerHalfW, -innerHalfH, innerHalfH);
            }
            else
            {
                _movementSystem = _ecsWorld.AddSystem<BounceMovementSystem>();
                _movementSystem.SetBounds(-innerHalfW, innerHalfW, -innerHalfH, innerHalfH);
            }

            // 엔티티 배치 생성
            var posInfo = ComponentType.Of<BouncePosition>();
            var velInfo = ComponentType.Of<BounceVelocity>();
            var entities = new Entity[_entityCount];
            _ecsWorld.CreateEntities(entities, _entityCount, new[] { posInfo, velInfo });

            // 랜덤 위치 + 속도 설정
            for (int i = 0; i < _entityCount; i++)
            {
                float x = Random.Range(-innerHalfW, innerHalfW);
                float y = Random.Range(-innerHalfH, innerHalfH);
                _ecsWorld.SetComponent(entities[i], new BouncePosition { X = x, Y = y });

                float speed = Random.Range(_minSpeed, _maxSpeed);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                _ecsWorld.SetComponent(entities[i], new BounceVelocity
                {
                    X = Mathf.Cos(angle) * speed,
                    Y = Mathf.Sin(angle) * speed
                });
            }

            // 렌더러 초기화
            _renderer = new ECSInstancedRenderer();
            _renderer.Initialize(_ballMesh, _ecsMaterial, _ballScale);

            // 렌더 쿼리 (System과 별도 인스턴스)
            _renderQuery = _ecsWorld.CreateQuery().With<BouncePosition>();
        }

        private void CleanupCurrentMode()
        {
            switch (_currentMode)
            {
                case Mode.OOP:
                    foreach (var ball in _oopBalls) Destroy(ball);
                    _oopBalls.Clear();
                    foreach (var wall in _walls) Destroy(wall);
                    _walls.Clear();
                    break;

                case Mode.ECS:
                case Mode.ECSBurst:
                    _ecsWorld?.Dispose();
                    _ecsWorld = null;
                    _movementSystem = null;
                    _renderer?.Dispose();
                    _renderer = null;
                    _renderQuery = null;
                    break;
            }

            _currentMode = Mode.None;
        }

        #endregion

        #region Wall Creation (OOP)

        private void CreateWalls()
        {
            float halfW = _boundsSize.x * 0.5f;
            float halfH = _boundsSize.y * 0.5f;
            float wallThickness = 1f;

            // Bottom
            CreateWall(new Vector3(0f, -halfH - wallThickness * 0.5f, 0f),
                       new Vector3(_boundsSize.x + wallThickness * 2f, wallThickness, 1f));
            // Top
            CreateWall(new Vector3(0f, halfH + wallThickness * 0.5f, 0f),
                       new Vector3(_boundsSize.x + wallThickness * 2f, wallThickness, 1f));
            // Left
            CreateWall(new Vector3(-halfW - wallThickness * 0.5f, 0f, 0f),
                       new Vector3(wallThickness, _boundsSize.y, 1f));
            // Right
            CreateWall(new Vector3(halfW + wallThickness * 0.5f, 0f, 0f),
                       new Vector3(wallThickness, _boundsSize.y, 1f));
        }

        private void CreateWall(Vector3 position, Vector3 scale)
        {
            var wall = new GameObject("Wall");
            wall.transform.position = position;
            wall.transform.localScale = scale;

            var col = wall.AddComponent<BoxCollider>();
            col.sharedMaterial = _bounceMaterial;

            _walls.Add(wall);
        }

        #endregion

        #region IMGUI

        private void OnGUI()
        {
            float dpi = Screen.dpi > 0 ? Screen.dpi : 96f;
            float scale = dpi / 96f;
            int fontSize = Mathf.RoundToInt(14 * scale);
            int padding = Mathf.RoundToInt(10 * scale);
            int panelWidth = Mathf.RoundToInt(300 * scale);
            int lineHeight = Mathf.RoundToInt(24 * scale);
            int buttonWidth = Mathf.RoundToInt(80 * scale);
            int buttonHeight = Mathf.RoundToInt(30 * scale);

            var style = new GUIStyle(GUI.skin.label) { fontSize = fontSize };
            var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = fontSize };

            float x = padding;
            float y = padding;

            // 제목
            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                "<b>BOUNCE BENCHMARK (2D)</b>", new GUIStyle(style) { richText = true });
            y += lineHeight + padding;

            // 모드 버튼
            string oopLabel = _currentMode == Mode.OOP ? "[OOP]*" : "[OOP]";
            string ecsLabel = _currentMode == Mode.ECS ? "[ECS]*" : "[ECS]";
            string burstLabel = _currentMode == Mode.ECSBurst ? "[Burst]*" : "[Burst]";

            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), oopLabel, buttonStyle))
                SwitchToOOP();

            if (GUI.Button(new Rect(x + buttonWidth + 5 * scale, y, buttonWidth, buttonHeight),
                ecsLabel, buttonStyle))
                SwitchToECS();

            if (GUI.Button(new Rect(x + (buttonWidth + 5 * scale) * 2, y, buttonWidth, buttonHeight),
                burstLabel, buttonStyle))
                SwitchToECSBurst();

            if (GUI.Button(new Rect(x + (buttonWidth + 5 * scale) * 3, y, buttonWidth, buttonHeight),
                "[Clear]", buttonStyle))
                CleanupCurrentMode();

            y += buttonHeight + padding;

            // 카운트 슬라이더 (log10 스케일)
            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"Count: {_entityCount}", style);
            y += lineHeight;

            _logCount = GUI.HorizontalSlider(
                new Rect(x, y, panelWidth - 2 * padding, lineHeight),
                _logCount, LogMin, LogMax);
            _entityCount = Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(10f, _logCount)), 100, 500000);
            y += lineHeight;

            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"(log10: {_logCount:F1} → {_entityCount})", style);
            y += lineHeight + padding;

            // 퍼포먼스 정보
            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                "<b>--- Performance ---</b>", new GUIStyle(style) { richText = true });
            y += lineHeight;

            string modeStr = _currentMode.ToString();
            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"Mode: {modeStr}", style);
            y += lineHeight;

            int activeCount = 0;
            if (_currentMode == Mode.OOP) activeCount = _oopBalls.Count;
            else if ((_currentMode == Mode.ECS || _currentMode == Mode.ECSBurst) && _renderQuery != null)
                activeCount = _renderQuery.Count();

            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"Entities: {activeCount}", style);
            y += lineHeight;

            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"FPS: {_currentFps:F1}", style);
            y += lineHeight;

            GUI.Label(new Rect(x, y, panelWidth, lineHeight),
                $"Frame Time: {_currentFrameTime:F2} ms", style);
        }

        #endregion
    }
}
