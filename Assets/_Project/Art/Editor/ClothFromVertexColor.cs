// Put in Assets/Editor/. Select a GameObject with SkinnedMeshRenderer + Cloth (robe / ghost dress).
// Reads the SECOND UV channel (x: 0 = pinned, 1 = free) -> Cloth max distance. (Vertex colors are NOT used: they would tint the model.)
// NOTE: compiles against an API stub only, NOT tested inside Unity. Import the model as .glb (glTFast): the second UV channel survives exactly.
// Model import needs Read/Write enabled. Check in the Cloth Constraints tool that 0 = fixed in your Unity version.
using UnityEngine;
using UnityEditor;
public static class ClothFromVertexColor
{
    [MenuItem("Tools/Cloth/Apply max distance from vertex color")]
    static void Apply()
    {
        var go = Selection.activeGameObject; if (!go) return;
        var smr = go.GetComponent<SkinnedMeshRenderer>(); var cloth = go.GetComponent<Cloth>();
        if (!smr || !cloth) { Debug.LogError("Need SkinnedMeshRenderer + Cloth"); return; }
        if (!smr.sharedMesh.isReadable) { Debug.LogError("Enable Read/Write on the model import settings (mesh is not readable)"); return; }
        var uvs = new System.Collections.Generic.List<Vector2>(); smr.sharedMesh.GetUVs(1, uvs);
        if (uvs.Count == 0) { Debug.LogError("Mesh has no second UV channel"); return; }
        var c = cloth.coefficients; float maxDist = 0.35f;
        if (uvs.Count != c.Length) { Debug.LogError("Vertex count mismatch: uv " + uvs.Count + " vs cloth " + c.Length); return; }
        for (int i = 0; i < c.Length; i++) c[i].maxDistance = uvs[i].x * maxDist;
        cloth.coefficients = c; EditorUtility.SetDirty(cloth);
        Debug.Log("Cloth coefficients applied (" + c.Length + ")");
    }
}
