using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.SceneManagement;
#endif

namespace ForestAnimalSquad
{
    /// <summary>
    /// 몸통 렌더러의 머티리얼 배열 뒤에 털 겹 머티리얼을 붙인다. 머티리얼이 서브메시보다 많으면
    /// Unity 가 마지막 서브메시를 남은 머티리얼로 다시 그리는 동작을 이용한다.
    /// 겹마다 다른 값은 MaterialPropertyBlock 이 아니라 머티리얼에 담으므로 SRP Batcher 호환이 유지되고,
    /// 같은 원본 머티리얼을 쓰는 캐릭터끼리는 겹 머티리얼을 공유한다.
    /// 편집 중에는 이 렌더러를 건드리지 않고, 저장되지 않는 숨은 복제 렌더러로 겹을 미리 보여 준다.
    /// 그래서 임시 머티리얼이 씬이나 프리팹에 저장되지 않는다. 편집 중에는 거리와 관계없이 nearShells 로 보인다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class CharacterFur : MonoBehaviour
    {
        const string ShellShaderName = "Hidden/ForestAnimalSquad/Character Fur Shell";
        const float Hysteresis = 0.1f; // 경계 거리에서 겹 수가 매 프레임 바뀌는 것을 막는다.

        static readonly int ShellTId = Shader.PropertyToID("_FurShellT");
        static readonly Dictionary<(Material source, int count), ShellSet> Cache = new();

        [SerializeField] Shader shellShader; // 직접 참조해야 빌드에 셰이더가 포함된다.
        [SerializeField, Range(1, 32)] int nearShells = 16;
        [SerializeField, Range(1, 32)] int midShells = 8;
        [Tooltip("이 거리(m)부터 midShells 를 쓴다.")]
        [SerializeField, Min(0f)] float midDistance = 8f;
        [Tooltip("이 거리(m)부터 털 겹을 그리지 않는다.")]
        [SerializeField, Min(0f)] float offDistance = 20f;

        Renderer target;
        Material[] bodyMaterials;
        ShellSet nearSet, midSet;
        Material[] nearMaterials, midMaterials;
        int currentLod = -1; // -1 = 아직 적용 안 함, 0 = near, 1 = mid, 2 = off

        void Reset() => shellShader = Shader.Find(ShellShaderName);

        void OnEnable()
        {
            target = GetComponent<Renderer>();
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject))
            {
                // 컴포넌트를 막 붙였을 때는 Reset 이 아직 셰이더를 채우지 않았을 수 있어 첫 틱에서 만든다.
                EditorApplication.update += EditorTick;
                return;
            }
#endif
            bodyMaterials = target.sharedMaterials;
            string problem = FindProblem();
            if (problem != null)
            {
                Debug.LogError(problem, this);
                enabled = false;
                return;
            }

            BuildShells();
            currentLod = -1;
            LateUpdate();
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= EditorTick;
            DestroyPreview();
#endif
            if (nearSet == null)
                return;

            if (currentLod >= 0 && target != null)
                target.sharedMaterials = bodyMaterials;
            ReleaseShells();
        }

        void BuildShells()
        {
            Material source = bodyMaterials[^1];
            nearSet = Acquire(source, nearShells);
            midSet = Acquire(source, midShells);
            nearMaterials = Append(bodyMaterials, nearSet.Materials);
            midMaterials = Append(bodyMaterials, midSet.Materials);
        }

        void ReleaseShells()
        {
            Release(nearSet);
            Release(midSet);
            nearSet = midSet = null;
            currentLod = -1;
        }

        void LateUpdate()
        {
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject))
            {
                SyncPreview();
                return;
            }
            // 플레이 중 원본 머티리얼을 조절하면 겹에도 바로 반영한다.
            nearSet.SyncIfChanged();
            midSet.SyncIfChanged();
#endif
            Camera cam = Camera.main;
            float distance = cam != null ? Vector3.Distance(cam.transform.position, target.bounds.center) : 0f;
            int lod = SelectLod(distance);
            if (lod == currentLod)
                return;

            currentLod = lod;
            target.sharedMaterials = lod == 0 ? nearMaterials : lod == 1 ? midMaterials : bodyMaterials;
        }

        int SelectLod(float distance)
        {
            float mid = currentLod >= 1 ? midDistance * (1f - Hysteresis) : midDistance;
            float off = currentLod == 2 ? offDistance * (1f - Hysteresis) : offDistance;
            return distance >= off ? 2 : distance >= mid ? 1 : 0;
        }

        string FindProblem()
        {
            if (shellShader == null)
                return $"{name}: CharacterFur 에 Shell Shader 가 비어 있습니다.";

            Mesh mesh = GetMesh();
            if (mesh == null || bodyMaterials.Length != mesh.subMeshCount || bodyMaterials[^1] == null)
                return $"{name}: 머티리얼 수와 서브메시 수가 같아야 하고, 털이 나는 부분이 마지막 서브메시여야 합니다.";
            return null;
        }

        Mesh GetMesh()
        {
            if (target is SkinnedMeshRenderer skinned)
                return skinned.sharedMesh;
            return TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        }

        static Material[] Append(Material[] body, Material[] shells)
        {
            var result = new Material[body.Length + shells.Length];
            body.CopyTo(result, 0);
            shells.CopyTo(result, body.Length);
            return result;
        }

        ShellSet Acquire(Material source, int count)
        {
            var key = (source, count);
            if (!Cache.TryGetValue(key, out ShellSet set))
            {
                set = new ShellSet(source, shellShader, count);
                Cache.Add(key, set);
            }
            set.Users++;
            return set;
        }

        static void Release(ShellSet set)
        {
            if (--set.Users > 0)
                return;
            Cache.Remove((set.Source, set.Materials.Length));
            foreach (Material material in set.Materials)
            {
                if (Application.isPlaying)
                    Destroy(material);
                else
                    DestroyImmediate(material);
            }
        }

#if UNITY_EDITOR
        Renderer preview;
        Mesh previewMesh;
        string lastProblem;

        void EditorTick()
        {
            if (target == null)
                return;

            Material[] current = target.sharedMaterials;
            if (preview == null || nearSet == null || PreviewIsStale(current))
            {
                DestroyPreview();
                if (nearSet != null)
                    ReleaseShells();

                bodyMaterials = current;
                string problem = FindProblem();
                if (problem != null)
                {
                    if (problem != lastProblem)
                        Debug.LogWarning(problem, this);
                    lastProblem = problem;
                    return;
                }
                lastProblem = null;
                BuildShells();
                CreatePreview();
                EditorApplication.QueuePlayerLoopUpdate();
            }

            // 원본 머티리얼을 Inspector 에서 조절하면 겹에도 반영하고 화면을 다시 그린다.
            if (nearSet.SyncIfChanged())
                SceneView.RepaintAll();
            SyncPreview();
        }

        bool PreviewIsStale(Material[] current)
        {
            if (nearSet.Materials.Length != nearShells || midSet.Materials.Length != midShells
                || previewMesh != GetMesh() || preview.gameObject.scene != gameObject.scene
                || current.Length != bodyMaterials.Length)
                return true;
            for (int i = 0; i < current.Length; i++)
                if (current[i] != bodyMaterials[i])
                    return true;
            return false;
        }

        void CreatePreview()
        {
            previewMesh = GetMesh();
            // 자식으로 넣으면 프리팹 변경 사항이나 복제에 섞이므로 같은 씬의 루트에 숨겨 둔다.
            var go = new GameObject($"{name} Fur Preview") { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            SceneVisibilityManager.instance.DisablePicking(go, false);

            if (target is SkinnedMeshRenderer source)
            {
                var skinned = go.AddComponent<SkinnedMeshRenderer>();
                skinned.sharedMesh = previewMesh;
                skinned.bones = source.bones;
                skinned.rootBone = source.rootBone;
                skinned.localBounds = source.localBounds;
                skinned.quality = source.quality;
                preview = skinned;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = previewMesh;
                preview = go.AddComponent<MeshRenderer>();
            }

            // 몸통도 한 번 더 그려지지만 깊이와 색이 같아 화면은 달라지지 않는다. 그림자는 원래 몸통만 드리운다.
            preview.sharedMaterials = nearMaterials;
            preview.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            preview.renderingLayerMask = target.renderingLayerMask;
        }

        void SyncPreview()
        {
            if (preview == null || target == null)
                return;

            Transform to = preview.transform;
            to.SetPositionAndRotation(transform.position, transform.rotation);
            if (to.localScale != transform.lossyScale)
                to.localScale = transform.lossyScale;

            bool visible = target.enabled && !SceneVisibilityManager.instance.IsHidden(gameObject);
            if (preview.enabled != visible)
                preview.enabled = visible;

            if (target is SkinnedMeshRenderer source && preview is SkinnedMeshRenderer copy)
                for (int i = 0; i < previewMesh.blendShapeCount; i++)
                    copy.SetBlendShapeWeight(i, source.GetBlendShapeWeight(i));
        }

        void DestroyPreview()
        {
            if (preview != null)
                DestroyImmediate(preview.gameObject);
            preview = null;
        }
#endif

        sealed class ShellSet
        {
            public readonly Material Source;
            public readonly Material[] Materials;
            public int Users;
            int sourceCrc;

            public ShellSet(Material source, Shader shader, int count)
            {
                Source = source;
                Materials = new Material[count];
                for (int i = 0; i < count; i++)
                    Materials[i] = new Material(shader) { name = $"{source.name} Shell {i + 1}/{count}", hideFlags = HideFlags.DontSave };
                Sync();
            }

            public bool SyncIfChanged()
            {
                if (Source == null || Source.ComputeCRC() == sourceCrc)
                    return false;
                Sync();
                return true;
            }

            void Sync()
            {
                sourceCrc = Source.ComputeCRC();
                for (int i = 0; i < Materials.Length; i++)
                {
                    Materials[i].CopyPropertiesFromMaterial(Source);
                    Materials[i].renderQueue = -1; // 몸통의 큐가 아니라 셸 셰이더의 AlphaTest 큐를 쓴다.
                    // 분모가 count + 1 이라 마지막 겹도 1 보다 작다. 1 이면 살아남는 가닥이 없어 빈 겹을 그리게 된다.
                    Materials[i].SetFloat(ShellTId, (i + 1f) / (Materials.Length + 1f));
                }
            }
        }
    }
}
