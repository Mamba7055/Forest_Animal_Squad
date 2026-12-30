using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ForestAnimalSquad.EditorTools
{
    /// <summary>
    /// 시바 모델이 오기 전에 셰이더를 볼 수 있는 새 씬을 만든다. 이미 있는 에셋은 덮어쓰지 않는다.
    /// 구체를 본 하나짜리 SkinnedMeshRenderer 로 만들어 실제 캐릭터와 같은 렌더링 경로를 시험한다.
    /// </summary>
    static class FurTestSceneBuilder
    {
        const string Root = "Assets/ForestAnimalSquad/Characters";
        const string OutputFolder = Root + "/FurTest";
        const string NoisePath = Root + "/Textures/FurStrand_01.png";

        [MenuItem("Forest Animal Squad/Create Fur Test Scene")]
        static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (!AssetDatabase.IsValidFolder(OutputFolder))
                AssetDatabase.CreateFolder(Root, "FurTest");

            Texture2D noise = LoadNoise();
            Material orange = LoadOrCreateMaterial("M_FurTestOrange", new Color(0.93f, 0.55f, 0.22f), noise);
            Material cream = LoadOrCreateMaterial("M_FurTestCream", new Color(0.97f, 0.9f, 0.83f), noise);

            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Mesh sphere = LoadOrCreateSkinnedSphere();

            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0.9f, -2.2f), Quaternion.Euler(8f, 0f, 0f));

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;

            // 앞줄: 털 있음 두 개, 털 없음 한 개. 뒷줄: 8겹(12m)과 0겹(25m) 거리.
            CreateSphere("Fur Orange", sphere, orange, new Vector3(-0.75f, 0.5f, 0f), true);
            CreateSphere("Fur Cream", sphere, cream, new Vector3(0f, 0.5f, 0f), true);
            CreateSphere("No Fur", sphere, orange, new Vector3(0.75f, 0.5f, 0f), false);
            CreateSphere("Fur 12m", sphere, orange, new Vector3(-1.5f, 0.5f, 10f), true);
            CreateSphere("Fur 25m", sphere, orange, new Vector3(1.5f, 0.5f, 23f), true);

            string scenePath = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/FurTest.unity");
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
            Debug.Log($"{scenePath} 을 만들었습니다. 거리별 겹 전환은 Play 중에만 동작합니다.");
        }

        static Texture2D LoadNoise()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
            if (importer == null)
                throw new FileNotFoundException("털 가닥 텍스처가 없습니다.", NoisePath);

            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false; // 색이 아니라 높이 데이터다.
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        }

        static Material LoadOrCreateMaterial(string materialName, Color color, Texture2D noise)
        {
            string path = $"{OutputFolder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            material = new Material(Shader.Find("ForestAnimalSquad/Character Toon"));
            material.SetColor("_BaseColor", color);
            material.SetTexture("_FurNoiseMap", noise);
            material.SetTextureScale("_FurNoiseMap", new Vector2(4f, 2f)); // 구체 UV 는 가로가 세로의 두 배 길이다.
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Mesh LoadOrCreateSkinnedSphere()
        {
            const string path = OutputFolder + "/SM_FurTestSphere_01.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(temp);

            var weights = new BoneWeight[mesh.vertexCount];
            for (int i = 0; i < weights.Length; i++)
                weights[i].weight0 = 1f;
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { Matrix4x4.identity };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void CreateSphere(string objectName, Mesh mesh, Material material, Vector3 position, bool fur)
        {
            var go = new GameObject(objectName);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.6f;

            var bone = new GameObject("Bone").transform;
            bone.SetParent(go.transform, false);

            var skinned = go.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh = mesh;
            skinned.bones = new[] { bone };
            skinned.rootBone = bone;
            skinned.localBounds = mesh.bounds;
            skinned.sharedMaterial = material;

            if (!fur)
                return;
            var component = go.AddComponent<CharacterFur>();
            var serialized = new SerializedObject(component);
            serialized.FindProperty("shellShader").objectReferenceValue = Shader.Find("Hidden/ForestAnimalSquad/Character Fur Shell");
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
