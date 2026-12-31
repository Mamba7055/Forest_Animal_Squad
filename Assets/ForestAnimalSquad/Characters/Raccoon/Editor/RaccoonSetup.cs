using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Builds the materials, the shell mesh and the prefab from Raccoon.fbx. Run Tools > Raccoon > Build Prefab.
public static class RaccoonSetup
{
    public const int DefaultShells = 16;
    const float BoundsPadding = 0.03f;

    [MenuItem("Tools/Raccoon/Build Prefab (16 shells)")]
    static void Build16() => Build(16);

    [MenuItem("Tools/Raccoon/Build Prefab (8 shells, mobile)")]
    static void Build8() => Build(8);

    public static string Folder()
    {
        string script = AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("RaccoonSetup t:MonoScript")[0]);
        return Path.GetDirectoryName(Path.GetDirectoryName(script)).Replace('\\', '/');
    }

    public static GameObject Build(int shells)
    {
        string dir = Folder();
        ConfigureTexture(dir + "/T_Raccoon_FurStrand.png", false);
        ConfigureTexture(dir + "/T_Raccoon_Fur_BaseColor.png", true);
        ConfigureTexture(dir + "/T_Raccoon_Face_BaseColor.png", true);

        Material fur = LoadOrCreate(dir + "/M_Raccoon_Fur.mat", "Raccoon/Shell Fur");
        fur.SetTexture("_BaseMap", Load<Texture2D>(dir + "/T_Raccoon_Fur_BaseColor.png"));
        fur.SetTexture("_StrandMap", Load<Texture2D>(dir + "/T_Raccoon_FurStrand.png"));

        fur.SetFloat("_StrandVariation", 0.07f);

        Material face = LoadOrCreate(dir + "/M_Raccoon_Face.mat", "Universal Render Pipeline/Lit");
        face.SetTexture("_BaseMap", Load<Texture2D>(dir + "/T_Raccoon_Face_BaseColor.png"));
        face.SetFloat("_Smoothness", 0.6f);
        // Highlights are painted as in the reference. Specular setup with a very dark specular colour keeps the pupils black.
        face.SetFloat("_WorkflowMode", 0f);
        face.EnableKeyword("_SPECULAR_SETUP");
        face.SetColor("_SpecColor", new Color(0.05f, 0.05f, 0.05f));
        face.SetFloat("_EnvironmentReflections", 0f);
        face.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

        GameObject model = Load<GameObject>(dir + "/Raccoon.fbx");
        GameObject instance = Object.Instantiate(model);
        instance.name = "Raccoon";
        try
        {
            foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name != "Raccoon_Fur") { smr.sharedMaterial = face; continue; }
                Bounds bounds = smr.localBounds;
                bounds.Expand(BoundsPadding);
                smr.sharedMesh = SaveMesh(BuildShells(smr.sharedMesh, shells), dir + $"/Raccoon_Fur_{shells}Shells.asset");
                smr.localBounds = bounds;
                smr.sharedMaterial = fur;
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, dir + "/Raccoon.prefab");
            AssetDatabase.SaveAssets();
            return prefab;
        }
        finally { Object.DestroyImmediate(instance); }
    }

    /// Copies the skin once per shell. UV1.x stores the height; the shader does the displacement after skinning.
    public static Mesh BuildShells(Mesh source, int shells)
    {
        int n = source.vertexCount, layers = shells + 1;
        var mesh = new Mesh { name = source.name + "_Shells", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = Repeat(source.vertices, layers);
        mesh.normals = Repeat(source.normals, layers);
        mesh.colors32 = Repeat(source.colors32, layers);
        mesh.uv = Repeat(source.uv, layers);
        mesh.boneWeights = Repeat(source.boneWeights, layers);
        mesh.bindposes = source.bindposes;

        var height = new Vector2[n * layers];
        int[] src = source.triangles;
        var tris = new int[src.Length * layers];
        for (int s = 0; s < layers; s++)
        {
            for (int i = 0; i < n; i++) height[s * n + i] = new Vector2((float)s / shells, 0f);
            // Outermost shell first: drawn strands reject the hidden layers below through the depth test.
            int offset = (layers - 1 - s) * src.Length;
            for (int i = 0; i < src.Length; i++) tris[offset + i] = src[i] + s * n;
        }
        mesh.uv2 = height;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        mesh.UploadMeshData(false);
        return mesh;
    }

    static T[] Repeat<T>(T[] source, int count)
    {
        var result = new List<T>(source.Length * count);
        for (int i = 0; i < count; i++) result.AddRange(source);
        return result.ToArray();
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new FileNotFoundException("Missing asset: " + path);
        return asset;
    }

    static Material LoadOrCreate(string path, string shaderName)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new FileNotFoundException("Missing shader: " + shaderName);
        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static void ConfigureTexture(string path, bool sRGB)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException("Missing texture: " + path);
        if (importer.sRGBTexture == sRGB && importer.anisoLevel == 4) return;
        importer.sRGBTexture = sRGB;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
    }
}
