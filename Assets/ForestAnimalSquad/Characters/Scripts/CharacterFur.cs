using System.Collections.Generic;
using UnityEngine;

namespace ForestAnimalSquad
{
    /// <summary>
    /// 몸통 렌더러의 머티리얼 배열 뒤에 털 겹 머티리얼을 붙인다. 머티리얼이 서브메시보다 많으면
    /// Unity 가 마지막 서브메시를 남은 머티리얼로 다시 그리는 동작을 이용한다.
    /// 겹마다 다른 값은 MaterialPropertyBlock 이 아니라 머티리얼에 담으므로 SRP Batcher 호환이 유지되고,
    /// 같은 원본 머티리얼을 쓰는 캐릭터끼리는 겹 머티리얼을 공유한다.
    /// 씬과 프리팹에 임시 머티리얼이 저장되지 않도록 플레이 중에만 동작한다.
    /// </summary>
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
        int currentLod; // 0 = near, 1 = mid, 2 = off

        void Reset() => shellShader = Shader.Find(ShellShaderName);

        void OnEnable()
        {
            target = GetComponent<Renderer>();
            bodyMaterials = target.sharedMaterials;
            if (!Validate())
            {
                enabled = false;
                return;
            }

            Material source = bodyMaterials[^1];
            nearSet = Acquire(source, nearShells);
            midSet = Acquire(source, midShells);
            nearMaterials = Append(bodyMaterials, nearSet.Materials);
            midMaterials = Append(bodyMaterials, midSet.Materials);
            currentLod = -1;
            LateUpdate();
        }

        void OnDisable()
        {
            if (nearSet == null)
                return;

            if (target != null)
                target.sharedMaterials = bodyMaterials;
            Release(nearSet);
            Release(midSet);
            nearSet = midSet = null;
        }

        void LateUpdate()
        {
#if UNITY_EDITOR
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

        bool Validate()
        {
            if (shellShader == null)
            {
                Debug.LogError($"{name}: CharacterFur 에 Shell Shader 가 비어 있습니다.", this);
                return false;
            }

            Mesh mesh = target is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || bodyMaterials.Length != mesh.subMeshCount || bodyMaterials[^1] == null)
            {
                Debug.LogError($"{name}: 머티리얼 수와 서브메시 수가 같아야 하고, 털이 나는 부분이 마지막 서브메시여야 합니다.", this);
                return false;
            }
            return true;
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
                Destroy(material);
        }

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

            public void SyncIfChanged()
            {
                if (Source != null && Source.ComputeCRC() != sourceCrc)
                    Sync();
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
