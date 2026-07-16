// BounceBenchmarkSetup.cs — 에디터 메뉴에서 씬 + Material 자동 생성
// EndFrame > Setup Bounce Benchmark Scene

using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EndFrame.Samples.BounceBenchmark.Editor
{
    public static class BounceBenchmarkSetup
    {
        private const string ScenePath = "Assets/Samples/BounceBenchmark/Scenes/BounceBenchmark.unity";
        private const string MaterialDir = "Assets/Samples/BounceBenchmark/Materials";
        private const string OopMatPath = MaterialDir + "/OOP_Ball.mat";
        private const string EcsMatPath = MaterialDir + "/ECS_Ball.mat";

        [MenuItem("EndFrame/Setup Bounce Benchmark Scene")]
        public static void Setup()
        {
            // 디렉토리 확보
            EnsureDirectory("Assets/Samples/BounceBenchmark/Scenes");
            EnsureDirectory(MaterialDir);

            // ── Material 생성 ──
            var oopMat = CreateOrLoadMaterial(OopMatPath, "Universal Render Pipeline/Lit");
            oopMat.SetColor("_BaseColor", new Color(1f, 0.2f, 0.2f, 1f));
            EditorUtility.SetDirty(oopMat);

            var instancedShader = Shader.Find("EndFrame/InstancedBall");
            var ecsMat = CreateOrLoadMaterial(EcsMatPath, null);
            if (instancedShader != null)
            {
                ecsMat.shader = instancedShader;
            }
            else
            {
                Debug.LogWarning("[BounceBenchmarkSetup] 'EndFrame/InstancedBall' 셰이더를 찾을 수 없음. URP/Lit으로 대체.");
                ecsMat.shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            ecsMat.SetColor("_Color", new Color(0.2f, 0.5f, 1f, 1f));
            EditorUtility.SetDirty(ecsMat);
            AssetDatabase.SaveAssets();

            // ── 새 씬 생성 ──
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ── Main Camera (Orthographic, XY 평면 정면) ──
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 12f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.transform.rotation = Quaternion.identity;
            // URP 카메라 추가 데이터 (자동 추가됨)

            // ── Directional Light ──
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            light.color = Color.white;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ── BenchmarkManager ──
            var managerGo = new GameObject("BenchmarkManager");
            var manager = managerGo.AddComponent<BounceBenchmarkManager>();

            // SerializeField에 값 할당 (Reflection — private 필드)
            var sphereMesh = GetBuiltinMesh("Sphere");
            SetPrivateField(manager, "_ballMesh", sphereMesh);
            SetPrivateField(manager, "_oopMaterial", oopMat);
            SetPrivateField(manager, "_ecsMaterial", ecsMat);

            EditorUtility.SetDirty(managerGo);

            // ── 씬 저장 ──
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log($"[BounceBenchmarkSetup] 씬 생성 완료: {ScenePath}");
            Debug.Log($"[BounceBenchmarkSetup] Material: {OopMatPath}, {EcsMatPath}");
        }

        // ── Helpers ──

        private static Material CreateOrLoadMaterial(string path, string shaderName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = shaderName != null ? Shader.Find(shaderName) : Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureDirectory(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                var parent = Path.GetDirectoryName(path).Replace('\\', '/');
                var folder = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, folder);
            }
        }

        /// <summary>
        /// Unity 빌트인 프리미티브 메시 (Sphere, Cube 등)를 가져온다.
        /// Resources.GetBuiltinResource 사용.
        /// </summary>
        private static Mesh GetBuiltinMesh(string name)
        {
            // Unity 빌트인 메시 경로
            return Resources.GetBuiltinResource<Mesh>($"{name}.fbx");
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(target, value);
            }
            else
            {
                Debug.LogWarning($"[BounceBenchmarkSetup] 필드 '{fieldName}'을 찾을 수 없음.");
            }
        }
    }
}
