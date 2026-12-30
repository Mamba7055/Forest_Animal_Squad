using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ForestAnimalSquad.EditorTools
{
    /// <summary>이동과 사격을 시험할 새 씬을 만든다. 이미 있는 에셋은 덮어쓰지 않는다.</summary>
    static class MovementShootingSceneBuilder
    {
        const string Root = "Assets/ForestAnimalSquad/Gameplay";
        const string OutputFolder = Root + "/PrototypeTest";

        [MenuItem("Forest Animal Squad/Create Movement And Shooting Test Scene")]
        static void Create()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
                throw new InvalidOperationException("URP Lit 셰이더가 없습니다. URP 프로젝트에서 실행하세요.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!AssetDatabase.IsValidFolder(OutputFolder))
                AssetDatabase.CreateFolder(Root, Path.GetFileName(OutputFolder));

            // NewScene 은 참조되지 않는 에셋을 메모리에서 내릴 수 있어서, 씬을 먼저 만들고 에셋을 불러온다.
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Material fur = LoadOrCreateMaterial("M_ProtoFur", new Color(0.93f, 0.55f, 0.22f), lit);
            Material cream = LoadOrCreateMaterial("M_ProtoCream", new Color(0.97f, 0.9f, 0.83f), lit);
            Material dark = LoadOrCreateMaterial("M_ProtoGun", new Color(0.18f, 0.18f, 0.2f), lit);
            Material ground = LoadOrCreateMaterial("M_ProtoGround", new Color(0.42f, 0.56f, 0.34f), lit);
            Material block = LoadOrCreateMaterial("M_ProtoBlock", new Color(0.68f, 0.64f, 0.56f), lit);
            Material target = LoadOrCreateMaterial("M_ProtoTarget", new Color(0.86f, 0.3f, 0.3f), lit);

            var tuning = LoadOrCreate<CharacterTuning>("CharacterTuning", null);
            AmmoDefinition[] ammo = CreateAmmo(lit);

            BuildCourse(ground, block);
            TargetDummy[] targets =
            {
                CreateTarget("Target 10m", new Vector3(-3f, 0f, 10f), 0f, target, cream),
                CreateTarget("Target 10m Pair", new Vector3(-1.8f, 0f, 10f), 0f, target, cream),
                CreateTarget("Target 25m", new Vector3(0f, 0f, 25f), 0f, target, cream),
                CreateTarget("Target 25m Moving", new Vector3(6f, 0f, 25f), 3f, target, cream),
                CreateTarget("Target 50m", new Vector3(0f, 0f, 50f), 0f, target, cream),
            };

            ProjectileSystem projectiles = new GameObject("Projectiles").AddComponent<ProjectileSystem>();
            Assign(projectiles, ("sphereMesh", GetSphereMesh()));

            var player = new GameObject("Player");
            var character = player.AddComponent<PlayerCharacter>(); // 필요한 컴포넌트는 RequireComponent 가 붙인다.
            var input = player.AddComponent<PlayerInputReader>();
            Assign(character, ("tuning", tuning));
            var weapon = player.GetComponent<Weapon>();
            Assign(weapon, ("projectiles", projectiles));
            AssignArray(weapon, "ammo", ammo);

            PlaceholderAnimalVisual visual = CreateAnimal(fur, cream, dark);

            Camera camera = Camera.main;
            camera.nearClipPlane = 0.05f; // 1인칭 조준과 벽 근처에서 가까운 면이 잘리지 않게 한다.
            camera.transform.SetPositionAndRotation(new Vector3(0.4f, 1.3f, -2.4f), Quaternion.identity);
            var shoulderCamera = camera.gameObject.AddComponent<ShoulderCamera>();

            var systems = new GameObject("Prototype Simulation");
            var simulation = systems.AddComponent<PrototypeSimulation>();
            Assign(simulation, ("player", character), ("input", input), ("visual", visual),
                ("shoulderCamera", shoulderCamera), ("projectiles", projectiles));
            AssignArray(simulation, "targets", targets);
            Assign(systems.AddComponent<PrototypeHud>(), ("player", character), ("input", input));

            AssetDatabase.SaveAssets();
            string scenePath = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/MovementShootingTest.unity");
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
            Debug.Log($"{scenePath} 을 만들었습니다. Play 를 누르고 Game 뷰를 클릭하세요.");
        }

        static AmmoDefinition[] CreateAmmo(Shader lit)
        {
            Material pebble = LoadOrCreateMaterial("M_ProtoPebble", new Color(0.5f, 0.48f, 0.45f), lit);
            Material water = LoadOrCreateMaterial("M_ProtoWater", new Color(0.35f, 0.7f, 0.95f), lit);
            Material paint = LoadOrCreateMaterial("M_ProtoPaint", new Color(0.95f, 0.3f, 0.65f), lit);

            return new[]
            {
                LoadOrCreate<AmmoDefinition>("Ammo_Pebble", a =>
                {
                    a.displayName = "돌멩이"; a.material = pebble; a.automatic = false; a.shotsPerSecond = 4f; a.magazineSize = 10;
                    a.speed = 70f; a.gravity = 9.8f; a.radius = 0.04f; a.damage = 34f; a.recoilDegrees = 1f; a.markSize = 0.1f;
                }),
                LoadOrCreate<AmmoDefinition>("Ammo_Water", a =>
                {
                    a.displayName = "물"; a.material = water; a.automatic = true; a.shotsPerSecond = 11f; a.magazineSize = 40;
                    a.speed = 45f; a.gravity = 9.8f; a.radius = 0.05f; a.damage = 9f; a.spreadDegrees = 1.2f; a.recoilDegrees = 0.25f; a.markSize = 0.2f;
                }),
                LoadOrCreate<AmmoDefinition>("Ammo_Paint", a =>
                {
                    a.displayName = "페인트"; a.material = paint; a.automatic = false; a.shotsPerSecond = 1.5f; a.magazineSize = 5;
                    a.speed = 35f; a.gravity = 9.8f; a.radius = 0.08f; a.damage = 40f; a.splashRadius = 1.5f; a.recoilDegrees = 1.8f; a.markSize = 0.9f;
                }),
            };
        }

        static void BuildCourse(Material ground, Material block)
        {
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.localScale = Vector3.one * 14f;
            plane.GetComponent<MeshRenderer>().sharedMaterial = ground;

            // 기울이기: 벽 모서리에 붙어 Q/E 로 과녁을 본다.
            Box("Lean Wall", new Vector3(-3f, 1f, 4f), new Vector3(1.5f, 2f, 0.3f), block);
            // 앉아야 지나가는 틈 (0.95m) 과 엎드려야 지나가는 틈 (0.7m).
            Box("Crouch Gap", new Vector3(6f, 1.45f, 4f), new Vector3(2f, 1f, 2f), block);
            Box("Prone Gap", new Vector3(9f, 1.2f, 4f), new Vector3(2f, 1f, 2f), block);
            foreach (float x in new[] { 4.9f, 7.1f, 7.9f, 10.1f })
                Box("Gap Side", new Vector3(x, 0.975f, 4f), new Vector3(0.2f, 1.95f, 2f), block);
            // 점프 높이 확인: 0.5m, 0.8m 는 올라가고 1.3m 는 못 올라가야 한다.
            Box("Jump 0.5m", new Vector3(-7f, 0.25f, 3f), new Vector3(1.5f, 0.5f, 1.5f), block);
            Box("Jump 0.8m", new Vector3(-9f, 0.4f, 3f), new Vector3(1.5f, 0.8f, 1.5f), block);
            Box("Jump 1.3m", new Vector3(-11f, 0.65f, 3f), new Vector3(1.5f, 1.3f, 1.5f), block);
            // 경사 25도(오를 수 있음)와 55도(오를 수 없음), 한 단 0.2m 계단.
            Box("Slope 25", new Vector3(-8f, 0.7f, 12f), new Vector3(3f, 0.3f, 7f), block).transform.rotation = Quaternion.Euler(-25f, 0f, 0f);
            Box("Slope 55", new Vector3(-12f, 1.2f, 12f), new Vector3(3f, 0.3f, 5f), block).transform.rotation = Quaternion.Euler(-55f, 0f, 0f);
            for (int i = 0; i < 6; i++)
                Box("Stair", new Vector3(12f, 0.1f * (i + 1), 10f + i * 0.35f), new Vector3(3f, 0.2f * (i + 1), 0.35f), block);
        }

        static GameObject Box(string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        static TargetDummy CreateTarget(string name, Vector3 position, float moveDistance, Material bodyMaterial, Material headMaterial)
        {
            var root = new GameObject(name);
            root.transform.position = position;
            Transform body = Child("Body", root.transform, Vector3.zero);
            Shape(PrimitiveType.Capsule, body, new Vector3(0f, 0.42f, 0f), new Vector3(0.5f, 0.42f, 0.5f), bodyMaterial, true);
            Shape(PrimitiveType.Sphere, body, new Vector3(0f, 0.95f, 0f), Vector3.one * 0.5f, headMaterial, true);

            root.AddComponent<Health>();
            var dummy = root.AddComponent<TargetDummy>();
            Assign(dummy, ("body", body));
            var serialized = new SerializedObject(dummy);
            serialized.FindProperty("moveDistance").floatValue = moveDistance;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return dummy;
        }

        static PlaceholderAnimalVisual CreateAnimal(Material fur, Material cream, Material dark)
        {
            var root = new GameObject("Player Visual").transform;
            Transform hips = Child("Hips", root, new Vector3(0f, 0.38f, 0f));
            Transform spine = Child("Spine", hips, Vector3.zero);
            Shape(PrimitiveType.Capsule, spine, new Vector3(0f, 0.17f, 0f), new Vector3(0.36f, 0.24f, 0.32f), fur);
            Shape(PrimitiveType.Sphere, spine, new Vector3(0f, 0.02f, -0.22f), new Vector3(0.14f, 0.14f, 0.24f), cream);

            Transform head = Child("Head", spine, new Vector3(0f, 0.4f, 0f));
            Shape(PrimitiveType.Sphere, head, new Vector3(0f, 0.17f, 0f), new Vector3(0.46f, 0.4f, 0.42f), fur);
            Shape(PrimitiveType.Sphere, head, new Vector3(0f, 0.11f, 0.17f), new Vector3(0.22f, 0.16f, 0.18f), cream);
            Shape(PrimitiveType.Sphere, head, new Vector3(0f, 0.15f, 0.26f), Vector3.one * 0.05f, dark);
            foreach (float side in new[] { -1f, 1f })
            {
                Shape(PrimitiveType.Sphere, head, new Vector3(side * 0.09f, 0.22f, 0.185f), Vector3.one * 0.05f, dark);
                Shape(PrimitiveType.Sphere, head, new Vector3(side * 0.14f, 0.36f, 0f), new Vector3(0.13f, 0.2f, 0.08f), fur);
            }

            Transform armLeft = Limb("Arm L", spine, new Vector3(-0.17f, 0.33f, 0f), 0.36f, cream);
            Transform armRight = Limb("Arm R", spine, new Vector3(0.17f, 0.33f, 0f), 0.36f, cream);
            Transform legLeft = Limb("Leg L", hips, new Vector3(-0.1f, 0f, 0f), 0.38f, fur);
            Transform legRight = Limb("Leg R", hips, new Vector3(0.1f, 0f, 0f), 0.38f, fur);

            // 총의 원점은 총구다.
            Transform gun = Child("Gun", root, Vector3.zero);
            Shape(PrimitiveType.Cube, gun, new Vector3(0f, 0f, -0.2f), new Vector3(0.05f, 0.07f, 0.4f), dark);
            Shape(PrimitiveType.Cube, gun, new Vector3(0f, -0.07f, -0.28f), new Vector3(0.04f, 0.1f, 0.05f), dark);

            var visual = root.gameObject.AddComponent<PlaceholderAnimalVisual>();
            Assign(visual, ("hips", hips), ("spine", spine), ("head", head), ("armLeft", armLeft), ("armRight", armRight),
                ("legLeft", legLeft), ("legRight", legRight), ("gun", gun));
            return visual;
        }

        static Transform Limb(string name, Transform parent, Vector3 joint, float length, Material material)
        {
            Transform pivot = Child(name, parent, joint);
            Shape(PrimitiveType.Capsule, pivot, new Vector3(0f, -length * 0.5f, 0f), new Vector3(0.12f, length * 0.5f, 0.12f), material);
            return pivot;
        }

        static Transform Child(string name, Transform parent, Vector3 localPosition)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        static void Shape(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 scale, Material material, bool keepCollider = false)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = localPosition;
            shape.transform.localScale = scale;
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh GetSphereMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(temp);
            return mesh;
        }

        static Material LoadOrCreateMaterial(string name, Color color, Shader shader)
        {
            string path = $"{OutputFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(shader);
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static T LoadOrCreate<T>(string name, Action<T> setup) where T : ScriptableObject
        {
            string path = $"{OutputFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            setup?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Assign(UnityEngine.Object component, params (string field, UnityEngine.Object value)[] references)
        {
            var serialized = new SerializedObject(component);
            foreach ((string field, UnityEngine.Object value) in references)
                serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AssignArray(UnityEngine.Object component, string field, IReadOnlyList<UnityEngine.Object> values)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty array = serialized.FindProperty(field);
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
