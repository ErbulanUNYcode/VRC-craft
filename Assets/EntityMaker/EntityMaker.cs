#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public sealed class EntityMaker : MonoBehaviour
{
    // Имитация соседних блоков для теста шейдера: индекс 0..255 на каждую сторону в порядке граней (-X, +X, -Y, +Y, -Z, +Z). 0 = пусто.
    public Vector3 boundsPosition = Vector3.zero; // manual mesh bounds: corner (blocks, object space) and size. The vertex shader moves vertices, so Unity's own bounds would cull wrongly
    public Vector3 boundsSize = Vector3.one;
    public bool noPosition; // test: build the mesh without the POSITION attribute (8 bytes per vertex instead of 20)
    public byte[] neighbors = new byte[7]; // -X, +X, -Y, +Y, -Z, +Z, then [6] = id of the current block itself
    public Mesh mesh; // создаётся автоматически при добавлении компонента: Assets/Meshes/Entities/<имя объекта>.asset
    void Reset() { EntityMeshBuilder.CreateAsset(this); }
    [Serializable] public struct Box { public Vector3 position; public Vector3 size; public Quaternion rotation; public int faceMask; public Vector2Int[] uvOrigin; public int[] faceSlice; public int flipMask; public long vertexFlags; public int rule; }
    public Box[] boxes = new Box[0];
    // Грани: бит f в Box.faceMask = квад существует. Порядок: 0 -X, 1 +X, 2 -Y, 3 +Y, 4 -Z, 5 +Z. По умолчанию (0) квадов нет.
    public static readonly string[] FaceNames = { "-X (left)", "+X (right)", "-Y (down)", "+Y (up)", "-Z (front)", "+Z (back)" };
    // UV: на каждую грань хранится только позиция (в пикселях атласа 32x32, левый нижний угол). Размер не хранится:
    // он равен размеру грани в шагах 1/32 блока, т.е. грань 5x4 занимает в UV область 5x4 пикселя.
    public const int TexSize = 32;
    // Слой общего Texture2DArray для каждой грани (по умолчанию 0).
    public static int GetSlice(Box b, int f) { return b.faceSlice != null && b.faceSlice.Length == 6 ? b.faceSlice[f] : 0; }
    public static void SetSlice(ref Box b, int f, int slice)
    {
        if (b.faceSlice == null || b.faceSlice.Length != 6) b.faceSlice = new int[6];
        b.faceSlice[f] = slice;
    }
    public static bool HasUV(Box b) { return b.uvOrigin != null && b.uvOrigin.Length == 6; }
    public static void EnsureUV(ref Box b) { if (!HasUV(b)) b.uvOrigin = new Vector2Int[6]; }
    public static Vector2Int FaceTexels(Box b, int f)
    {
        int axis = f >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
        return new Vector2Int(Mathf.RoundToInt(b.size[u] * TexSize), Mathf.RoundToInt(b.size[v] * TexSize));
    }
    // Отражения UV грани: по 3 бита на грань (0 = D диагональ, 1 = H по горизонтали, 2 = V по вертикали), как в редакторе текстур блоков.
    public static int GetFlip(Box b, int f) { return (b.flipMask >> (f * 3)) & 7; }
    // Размер области грани в атласе: при диагональном отражении ширина и высота меняются местами.
    public static Vector2Int FaceUVSize(Box b, int f)
    {
        Vector2Int s = FaceTexels(b, f);
        return (GetFlip(b, f) & 1) != 0 ? new Vector2Int(s.y, s.x) : s;
    }
    // Per-vertex flags: 2 bits per vertex, 4 vertices per face, bit index = (face * 4 + vertex) * 2 + flag.
    // flag 0 = random offset of the whole object (X/Z), flag 1 = wind sway. Only these two are set per vertex.
    // Box.rule applies to the whole box (every vertex of it carries the same bits):
    //   bits 0-2 = Y axis, 3-5 = X axis, 6-8 = Z axis. Each axis: bit 0 = check on, bit 1 = side (0 minus, 1 plus), bit 2 = mode (0 hide when closed, 1 show when closed).
    //   bits 9-10 = type: 0 = None (does nothing), 1 = Wall post (reads all four sides and Up), 2 = Neighbors (the axis checks), 3 = Stairs (reserved).
    // GetVertFlags returns the two vertex flags with the box rule shifted left by 2.
    public static int GetVertFlags(Box b, int f, int k)
    {
        int r = b.rule & 4095;
        if (((r >> 9) & 3) == 0 && (r & 511) != 0) r |= 2 << 9; // older data: axis checks without a type mean Neighbors
        return (int)((b.vertexFlags >> ((f * 4 + k) * 2)) & 3L) | (r << 2);
    }
    public static int GetBoxType(Box b) { return (GetVertFlags(b, 0, 0) >> 11) & 3; }
    public static void SetBoxType(ref Box b, int value)
    {
        b.rule = (b.rule & ~(7 << 9)) | ((value & 3) << 9);
        if (value == 0) b.rule &= ~511; // None clears the axis checks
    }
    // Axis state: 0 off, 1 minus hide, 2 minus show, 3 plus hide, 4 plus show. axis 0 = Y, 1 = X, 2 = Z.
    public static int GetAxis(Box b, int axis) { int r = (b.rule >> (axis * 3)) & 7; return (r & 1) == 0 ? 0 : 1 + ((r >> 1) & 1) * 2 + ((r >> 2) & 1); }
    public static void SetAxis(ref Box b, int axis, int state)
    {
        int bits = state == 0 ? 0 : 1 | (((state - 1) / 2) << 1) | (((state - 1) % 2) << 2);
        b.rule = (b.rule & ~(7 << (axis * 3))) | (bits << (axis * 3));
    }
    public static void SetVertFlag(ref Box b, int f, int k, int flag, bool on)
    {
        long mask = 1L << ((f * 4 + k) * 2 + flag);
        b.vertexFlags = on ? b.vertexFlags | mask : b.vertexFlags & ~mask;
    }
    public static bool HasFace(Box b, int f) { return (b.faceMask >> f & 1) != 0; }
}

// Сборка меша из коробок. Каждый квад имеет собственные 4 вершины (общих индексов между гранями нет).
// ТЕСТОВЫЙ формат вершины: POSITION (float3, нужен Unity для границ) + TEXCOORD0 (uint) с упакованной позицией:
//   bits 0-13  = position as one mixed-radix number: X + 17 * (Y + 33 * Z), steps of 1/16 block (X,Z 0..16, Y 0..32 = up to 2 blocks);
//   bits 14-22 = UV as one number: U + 17 * V, steps of 2 atlas pixels (U,V 0..16);
//   bit 23 = random object offset (X/Z), bit 24 = wind sway (X/Z);
//   bits 25-27 free;
//   bits 28-29 = box type (0 none, 1 wall post: reads 4 sides + Up, hidden when the wall runs straight and nothing is above, 2 neighbour checks, 3 reserved for stairs);
//   bit 30 free;
//   bit 31 = 'complex vertex': set when the vertex or its box has anything to do, so the shader can skip all extra logic otherwise.
// TEXCOORD1 (uint): bits 0-9 = Texture2DArray slice (up to 1024), 10-12 = face index, 13-21 = box rule payload (3 bits per axis Y, X, Z: on, side, mode), 22-31 free.
//   Payload bits are shared between types.
//   RESERVED: box type 3 = stairs. Its parameters will live in the payload bits 13-19: two 3-bit variant indices (relative to a stair base id) + 1 mode bit "match one of two ids";
//   the side to read is taken from the same -X/+X/-Z/+Z axis bits as type Neighbors. Do not use these bits for anything else.
public static class EntityMeshBuilder
{
    public const string TestShaderName = "VRC_MINE/Test/EntityPackedTest";
    const string TestMaterialPath = "Assets/NewShaders/Test/EntityPackedTest.mat";

    [StructLayout(LayoutKind.Sequential)]
    struct EntityVertex { public Vector3 pos; public uint packed; public uint slice; }
    [StructLayout(LayoutKind.Sequential)]
    struct EntityVertexPacked { public uint packed; public uint slice; }

    // u, v are atlas pixels (the 32x32 texture); they are stored in steps of 2 pixels (1/16 of the texture).
    static uint Pack(Vector3 p, int u, int v, int flags)
    {
        uint x = (uint)Mathf.Clamp(Mathf.RoundToInt(p.x * 16f), 0, 16);
        uint y = (uint)Mathf.Clamp(Mathf.RoundToInt(p.y * 16f), 0, 32);
        uint z = (uint)Mathf.Clamp(Mathf.RoundToInt(p.z * 16f), 0, 16);
        uint pu = (uint)Mathf.Clamp(Mathf.RoundToInt(u * 0.5f), 0, 16), pv = (uint)Mathf.Clamp(Mathf.RoundToInt(v * 0.5f), 0, 16);
        return (x + 17u * (y + 33u * z)) | ((pu + 17u * pv) << 14) | ((uint)(flags & 3) << 23) | ((uint)((flags >> 11) & 3) << 28) | (flags != 0 ? 1u << 31 : 0u);
    }

    // Назначает тестовый материал в MeshRenderer. overwrite=false: только если материала нет или он стандартный по умолчанию.
    public static void EnsureMaterial(EntityMaker m, bool overwrite)
    {
        var mr = m.GetComponent<MeshRenderer>();
        if (mr == null) return;
        var cur = mr.sharedMaterial;
        if (!overwrite && cur != null && !cur.name.StartsWith("Default-")) return;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(TestMaterialPath);
        if (mat == null)
        {
            var shader = Shader.Find(TestShaderName);
            if (shader == null) return; // шейдер ещё не импортирован; материал назначится при следующем обращении
            mat = new Material(shader) { name = "EntityPackedTest" };
            AssetDatabase.CreateAsset(mat, TestMaterialPath);
        }
        mr.sharedMaterial = mat;
        EditorUtility.SetDirty(mr);
    }

    // Bounds are set by hand in the inspector: a corner position and a size, nothing is computed.
    public static void ApplyBounds(EntityMaker m)
    {
        if (m.mesh == null) return;
        var size = Vector3.Max(m.boundsSize, Vector3.one * 0.001f);
        var bounds = new Bounds(m.boundsPosition + size * .5f, size);
        if (m.mesh.bounds != bounds) { m.mesh.bounds = bounds; EditorUtility.SetDirty(m.mesh); }
    }

    static readonly string[] NeighborProps = { "_NbMinX", "_NbPlusX", "_NbMinY", "_NbPlusY", "_NbMinZ", "_NbPlusZ", "_NbSelf" };
    // Writes the simulated neighbour ids (-X, +X, -Y, +Y, -Z, +Z) and the id of the current block into the integer properties of the material,
    // so they are saved with it and travel into a built world. Note: the material is shared by every object that uses it.
    public static void ApplyNeighbors(EntityMaker m)
    {
        var mr = m.GetComponent<MeshRenderer>();
        if (mr == null) return;
        var mat = mr.sharedMaterial;
        if (mat == null) return;
        var n = m.neighbors;
        bool dirty = false;
        for (int i = 0; i < NeighborProps.Length; i++)
        {
            if (!mat.HasProperty(NeighborProps[i])) continue;
            int value = n != null && i < n.Length ? n[i] : 0;
            if (mat.GetInt(NeighborProps[i]) == value) continue;
            mat.SetInt(NeighborProps[i], value);
            dirty = true;
        }
        if (dirty) EditorUtility.SetDirty(mat);
    }

    const string Root = "Assets/Meshes", Sub = "Entities";
    public static Mesh CreateAsset(EntityMaker m)
    {
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "Meshes");
        if (!AssetDatabase.IsValidFolder(Root + "/" + Sub)) AssetDatabase.CreateFolder(Root, Sub);
        string name = m.gameObject.name;
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        var mesh = new Mesh { name = m.gameObject.name };
        AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(Root + "/" + Sub + "/" + name + ".asset"));
        m.mesh = mesh;
        var mf = m.GetComponent<MeshFilter>();
        if (mf != null) mf.sharedMesh = mesh;
        EnsureMaterial(m, true);
        EditorUtility.SetDirty(m);
        Rebuild(m, EntityMaker.TexSize);
        return mesh;
    }

    public static int Signature(EntityMaker m, int texSize)
    {
        unchecked
        {
            int h = 17 * 31 + texSize; h = h * 31 + m.boxes.Length;
            foreach (var b in m.boxes)
            {
                h = h * 31 + b.position.GetHashCode(); h = h * 31 + b.size.GetHashCode(); h = h * 31 + b.rotation.GetHashCode(); h = h * 31 + b.faceMask; h = h * 31 + b.flipMask; h = h * 31 + b.vertexFlags.GetHashCode(); h = h * 31 + b.rule; h = h * 31 + (m.noPosition ? 1 : 0);
                for (int f = 0; f < 6; f++) { h = h * 31 + (EntityMaker.HasUV(b) ? b.uvOrigin[f].GetHashCode() : 0); h = h * 31 + EntityMaker.GetSlice(b, f); }
            }
            return h;
        }
    }

    public static void Rebuild(EntityMaker m, int T)
    {
        if (m.mesh == null) return;
        var verts = new List<EntityVertex>(); var tris = new List<int>();
        for (int i = 0; i < m.boxes.Length; i++)
        {
            var b = m.boxes[i];
            for (int f = 0; f < 6; f++)
            {
                if (!EntityMaker.HasFace(b, f)) continue;
                int axis = f >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
                bool plus = (f & 1) == 1;
                float c = plus ? b.size[axis] : 0f;
                int start = verts.Count;
                Vector2Int sz = EntityMaker.FaceUVSize(b, f);
                int flip = EntityMaker.GetFlip(b, f);
                Vector2Int org = EntityMaker.HasUV(b) ? b.uvOrigin[f] : Vector2Int.zero;
                for (int k = 0; k < 4; k++)
                {
                    int du = (k == 1 || k == 2) ? 1 : 0, dv = (k == 2 || k == 3) ? 1 : 0;
                    Vector3 p = Vector3.zero; p[axis] = c; p[u] = du * b.size[u]; p[v] = dv * b.size[v];
                    Vector3 pos = b.position + b.rotation * p;
                    int vf = EntityMaker.GetVertFlags(b, f, k);
                    int cu = du, cv = dv;
                    if ((flip & 1) != 0) { int t = cu; cu = cv; cv = t; } // D
                    if ((flip & 2) != 0) cu = 1 - cu;                      // H
                    if ((flip & 4) != 0) cv = 1 - cv;                      // V
                    verts.Add(new EntityVertex { pos = pos, packed = Pack(pos, org.x + cu * sz.x, org.y + cv * sz.y, vf), slice = (uint)Mathf.Clamp(EntityMaker.GetSlice(b, f), 0, 1023) | ((uint)f << 10) | ((uint)((vf >> 2) & 511) << 13) });
                }
                // Unity is left-handed: a front face has its cross-product normal pointing at the viewer.
                if (plus) { tris.Add(start); tris.Add(start + 1); tris.Add(start + 2); tris.Add(start); tris.Add(start + 2); tris.Add(start + 3); }
                else { tris.Add(start); tris.Add(start + 2); tris.Add(start + 1); tris.Add(start); tris.Add(start + 3); tris.Add(start + 2); }
                // A flat box (zero thickness along this face's axis) is seen from both sides: add the same quad again with reversed winding, reusing the same 4 vertices.
                // If the opposite face of the flat box is also enabled it already covers the other side.
                if (b.size[axis] < 0.001f && !EntityMaker.HasFace(b, f ^ 1))
                {
                    if (plus) { tris.Add(start); tris.Add(start + 2); tris.Add(start + 1); tris.Add(start); tris.Add(start + 3); tris.Add(start + 2); }
                    else { tris.Add(start); tris.Add(start + 1); tris.Add(start + 2); tris.Add(start); tris.Add(start + 2); tris.Add(start + 3); }
                }
            }
        }
        var mesh = m.mesh;
        mesh.Clear();
        if (verts.Count > 0)
        {
            if (m.noPosition)
            {
                var packedLayout = new[]
                {
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UInt32, 1),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UInt32, 1)
                };
                var packedVerts = new EntityVertexPacked[verts.Count];
                for (int n = 0; n < packedVerts.Length; n++) packedVerts[n] = new EntityVertexPacked { packed = verts[n].packed, slice = verts[n].slice };
                mesh.SetVertexBufferParams(verts.Count, packedLayout);
                mesh.SetVertexBufferData(packedVerts, 0, 0, packedVerts.Length);
            }
            else
            {
                var layout = new[]
                {
                    new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UInt32, 1),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UInt32, 1)
                };
                mesh.SetVertexBufferParams(verts.Count, layout);
                mesh.SetVertexBufferData(verts.ToArray(), 0, 0, verts.Count);
            }
            mesh.SetIndexBufferParams(tris.Count, verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16);
            if (verts.Count > 65000) mesh.SetIndexBufferData(tris.ToArray(), 0, 0, tris.Count, MeshUpdateFlags.DontRecalculateBounds);
            else
            {
                var idx = new ushort[tris.Count];
                for (int n = 0; n < idx.Length; n++) idx[n] = (ushort)tris[n];
                mesh.SetIndexBufferData(idx, 0, 0, idx.Length, MeshUpdateFlags.DontRecalculateBounds);
            }
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, tris.Count), MeshUpdateFlags.DontRecalculateBounds); // bounds are set by hand (ApplyBounds); the mesh may have no position to compute them from
            ApplyBounds(m);
        }
        EditorUtility.SetDirty(mesh);
    }
}

// Keeps the scene animated while any vertex has the wind flag: ~30 updates per second.
// Also publishes the global shader time _EntityTime, so the animation does not depend on the Scene view 'Always Refresh' option.
[InitializeOnLoad]
public static class EntityMakerAnimator
{
    const long WindMask = 0xAAAAAAAAAAAAL; // flag 1 (wind) of all 24 vertices of a box
    static double lastTick, lastScan;
    static bool anyWind;
    static EntityMakerAnimator() { EditorApplication.update += Tick; }
    public static void RescanSoon() { lastScan = 0; }
    static void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - lastScan > 1.0)
        {
            lastScan = now; anyWind = false;
            foreach (var m in UnityEngine.Object.FindObjectsOfType<EntityMaker>())
            {
                foreach (var b in m.boxes) if ((b.vertexFlags & WindMask) != 0) { anyWind = true; break; }
                if (anyWind) break;
            }
        }
        if (!anyWind || now - lastTick < 1.0 / 30.0) return;
        lastTick = now;
        Shader.SetGlobalFloat("_EntityTime", (float)now);
        SceneView.RepaintAll();
    }
}

[CustomEditor(typeof(EntityMaker))]
public sealed class EntityMakerEditor : Editor
{
    int selectedBox = -1; int selectedFace = -1; int selectedVerts; int lastSelKey = -1; bool drawing; Vector3 start, current;
    // Режима редактирования нет: пока объект с компонентом выбран, редактор всегда активен.
    // The editor's own selection outline and wireframe are computed from the mesh positions, which a packed mesh may not have: hide them while selected.
    void SetSelectionOutline(bool visible)
    {
        if (target == null) return;
        var mr = ((EntityMaker)target).GetComponent<MeshRenderer>();
        if (mr != null) EditorUtility.SetSelectedRenderState(mr, visible ? EditorSelectedRenderState.Highlight | EditorSelectedRenderState.Wireframe : EditorSelectedRenderState.Hidden);
    }
    void OnEnable() { Tools.hidden = true; SetSelectionOutline(false); }
    void OnDisable() { Tools.hidden = false; SetSelectionOutline(true); }
    int meshSig; bool meshSigInit;
    // Пересобирает меш, когда данные коробок изменились (правка, Undo/Redo). При выборе объекта лишний раз не пишет в ассет.
    void SyncMesh(EntityMaker m)
    {
        if (m.mesh == null) { EntityMeshBuilder.CreateAsset(m); meshSigInit = false; }
        EntityMeshBuilder.EnsureMaterial(m, false);
        EntityMeshBuilder.ApplyNeighbors(m);
        EntityMeshBuilder.ApplyBounds(m);
        int cur = EntityMeshBuilder.Signature(m, AtlasSize());
        if (!meshSigInit)
        {
            meshSigInit = true; meshSig = cur;
            bool anyFace = false; foreach (var b in m.boxes) if (b.faceMask != 0) anyFace = true;
            if (anyFace && m.mesh.vertexCount == 0) EntityMeshBuilder.Rebuild(m, AtlasSize());
            return;
        }
        if (cur == meshSig) return;
        meshSig = cur;
        EntityMeshBuilder.Rebuild(m, AtlasSize());
    }
    public override void OnInspectorGUI()
    {
        var m = (EntityMaker)target;
        SyncMesh(m);
        DrawAtlasField(m);
        DrawBlockId(m);
        DrawBounds(m);
        if (selectedBox >= 0 && selectedBox < m.boxes.Length) DrawBoxRule(m);
        if (selectedBox < 0 || selectedBox >= m.boxes.Length) DrawBoxGrid(m);
        if (selectedBox < 0 || selectedBox >= m.boxes.Length || selectedFace < 0) return;
        var b = m.boxes[selectedBox];
        EditorGUILayout.Space();
        bool on = EntityMaker.HasFace(b, selectedFace);
        bool next = EditorGUILayout.ToggleLeft("Quad exists", on);
        if (next != on)
        {
            Undo.RecordObject(m, "Toggle Entity Face");
            b.faceMask = next ? b.faceMask | (1 << selectedFace) : b.faceMask & ~(1 << selectedFace);
            m.boxes[selectedBox] = b;
            EditorUtility.SetDirty(m);
            SceneView.RepaintAll();
        }
        if (!next) return;
        if (selectedVerts != 0) DrawVertexFlags(m);
        DrawFaceTexture(m, b);
        EditorGUILayout.BeginHorizontal();
        showUVEditor = EditorGUILayout.Foldout(showUVEditor, "UV Editor", true);
        if (showUVEditor) DrawFlipToggles(m, ref b);
        EditorGUILayout.EndHorizontal();
        if (showUVEditor) DrawUVEditor(m, b);
    }
    // Общий атлас: выбирается вручную один раз и запоминается в EditorPrefs, как атлас в редакторе структур.
    // Id of the current block itself (simulation; later it will come from the voxel 3D texture). Stored in neighbors[6].
    void DrawBlockId(EntityMaker m)
    {
        if (m.neighbors == null || m.neighbors.Length != 7) return;
        int cur = m.neighbors[6];
        int next = Mathf.Clamp(EditorGUILayout.IntField("block id", cur), 0, 255);
        if (next == cur) return;
        Undo.RecordObject(m, "Entity Block Id");
        m.neighbors[6] = (byte)next;
        EditorUtility.SetDirty(m);
        EntityMeshBuilder.ApplyNeighbors(m);
        SceneView.RepaintAll();
    }

    // Thin cyan frame of the manual mesh bounds, drawn only when no box is selected.
    void DrawBoundsVolume(EntityMaker m)
    {
        if (selectedBox >= 0 && selectedBox < m.boxes.Length) return; // shown only while nothing is selected
        var size = Vector3.Max(m.boundsSize, Vector3.one * 0.001f);
        Handles.matrix = m.transform.localToWorldMatrix;
        Handles.color = new Color(.3f, .85f, 1f, .45f);
        Handles.DrawWireCube(m.boundsPosition + size * .5f, size);
        Handles.matrix = Matrix4x4.identity;
    }

    void DrawBounds(EntityMaker m)
    {
        EditorGUI.BeginChangeCheck();
        Vector3 pos = EditorGUILayout.Vector3Field("bounds position", m.boundsPosition);
        Vector3 size = EditorGUILayout.Vector3Field("bounds size", m.boundsSize);
        bool noPos = EditorGUILayout.ToggleLeft("no position attribute (test)", m.noPosition);
        if (!EditorGUI.EndChangeCheck()) return;
        Undo.RecordObject(m, "Entity Bounds");
        m.boundsPosition = pos;
        m.boundsSize = size;
        m.noPosition = noPos;
        EditorUtility.SetDirty(m);
        EntityMeshBuilder.ApplyBounds(m);
        SceneView.RepaintAll();
    }

    const string AtlasPref = "EntityMakerAtlas";
    static Texture2DArray atlas;
    static bool atlasLoaded;
    internal static Texture2DArray Atlas()
    {
        if (!atlasLoaded)
        {
            atlasLoaded = true;
            if (EditorPrefs.HasKey(AtlasPref))
            {
                atlas = AssetDatabase.LoadAssetAtPath<Texture2DArray>(AssetDatabase.GUIDToAssetPath(EditorPrefs.GetString(AtlasPref)));
                if (atlas == null) EditorPrefs.DeleteKey(AtlasPref);
            }
        }
        return atlas;
    }
    static int AtlasSize() { var a = Atlas(); return a != null ? Mathf.Max(1, a.width) : EntityMaker.TexSize; }
    void DrawAtlasField(EntityMaker m)
    {
        var current = Atlas();
        var next = (Texture2DArray)EditorGUILayout.ObjectField("atlas", current, typeof(Texture2DArray), false);
        if (next != current)
        {
            atlas = next;
            if (next != null) EditorPrefs.SetString(AtlasPref, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(next)));
            else EditorPrefs.DeleteKey(AtlasPref);
            sliceSrc = null;
        }
        if (atlas == null)
        {
            EditorGUILayout.HelpBox("Select a Texture2DArray: it is shared by all EntityMaker components.", MessageType.Info);
            return;
        }
    }
    static readonly int[,] CubeEdges = { {0,1},{0,2},{0,4},{1,3},{1,5},{2,3},{2,6},{3,7},{4,5},{4,6},{5,7},{6,7} };
    // Сеточный список коробок (когда ни одна не выбрана): в каждой плитке белый единичный куб и зелёная коробка внутри него.
    // Клик по плитке выбирает коробку, это позволяет выбирать и несколько коробок в одной точке.
    void DrawBoxGrid(EntityMaker m)
    {
        if (m.boxes.Length == 0) return;
        const float cell = 64f, gap = 4f;
        float width = EditorGUIUtility.currentViewWidth - 24f;
        int cols = Mathf.Max(1, Mathf.FloorToInt((width + gap) / (cell + gap)));
        int rows = Mathf.CeilToInt(m.boxes.Length / (float)cols);
        Rect area = GUILayoutUtility.GetRect(width, rows * (cell + gap) - gap);
        Event e = Event.current;
        for (int i = 0; i < m.boxes.Length; i++)
        {
            Rect r = new Rect(area.x + (i % cols) * (cell + gap), area.y + (i / cols) * (cell + gap), cell, cell);
            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, new Color(.12f, .12f, .12f, 1f));
                var b = m.boxes[i];
                DrawIsoEdges(r, Vector3.zero, Quaternion.identity, Vector3.one, new Color(1f, 1f, 1f, .6f), 1f);
                DrawIsoEdges(r, b.position, b.rotation, b.size, new Color(.2f, 1f, .35f, 1f), 2f);
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                selectedBox = i; selectedFace = -1;
                e.Use();
                Repaint();
                SceneView.RepaintAll();
                GUIUtility.ExitGUI();
            }
            if (e.type == EventType.Repaint) EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
        }
    }
    // Статичная камера плиток: смотрит на центр единичного куба спереди-справа-сверху, перспектива умеренная.
    static readonly Vector3 GridCenter = new Vector3(.5f, .5f, .5f);
    static readonly Vector3 GridEye = new Vector3(.5f + 1.65f, .5f + 1.5f, .5f - 2.25f);
    static Vector3 gridRight, gridUp, gridFwd;
    static float gridScale; static Vector2 gridOffset; static bool gridReady;
    static Vector2 GridProject(Vector3 w)
    {
        Vector3 d = w - GridEye;
        float z = Vector3.Dot(d, gridFwd);
        return new Vector2(Vector3.Dot(d, gridRight) / z, Vector3.Dot(d, gridUp) / z);
    }
    static void GridInit()
    {
        gridFwd = (GridCenter - GridEye).normalized;
        gridRight = Vector3.Cross(Vector3.up, gridFwd).normalized;
        gridUp = Vector3.Cross(gridFwd, gridRight);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector2 q = GridProject(new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1));
            min = Vector2.Min(min, q); max = Vector2.Max(max, q);
        }
        gridScale = 1f / Mathf.Max(max.x - min.x, max.y - min.y); // единичный куб ровно вписывается в плитку
        gridOffset = -(min + max) * 0.5f;
        gridReady = true;
    }
    // Каркас бокса в плитке r в перспективе статичной камеры.
    static void DrawIsoEdges(Rect r, Vector3 position, Quaternion rotation, Vector3 size, Color color, float width)
    {
        if (!gridReady) GridInit();
        float fit = (r.width - 8f) * gridScale;
        Vector3[] p = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 w = position + rotation * Vector3.Scale(new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1), size);
            Vector2 q = (GridProject(w) + gridOffset) * fit;
            p[i] = new Vector3(r.center.x + q.x, r.center.y - q.y, 0f);
        }
        Handles.color = color;
        for (int i = 0; i < 12; i++) Handles.DrawAAPolyLine(width, p[CubeEdges[i, 0]], p[CubeEdges[i, 1]]);
    }

    // Выбор текстуры грани: сама текстура плиткой 48x48; клик по ней открывает окно выбора. Без подписей и кнопок.
    void DrawFaceTexture(EntityMaker m, EntityMaker.Box b)
    {
        var a = Atlas();
        if (a == null) return;
        int cur = Mathf.Clamp(EntityMaker.GetSlice(b, selectedFace), 0, Mathf.Max(0, a.depth - 1));
        Rect pr = GUILayoutUtility.GetRect(48, 48, GUILayout.Width(48), GUILayout.Height(48));
        EditorGUI.DrawRect(pr, new Color(.12f, .12f, .12f, 1f));
        Texture2D cs = SliceTex(cur);
        if (cs != null) GUI.DrawTexture(pr, cs, ScaleMode.StretchToFill);
        EditorGUIUtility.AddCursorRect(pr, MouseCursor.Link);
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && pr.Contains(e.mousePosition))
        {
            e.Use();
            EntityTexturePicker.Open(m, selectedBox, selectedFace);
            GUIUtility.ExitGUI();
        }
    }
    Texture2D sliceTex; Texture2DArray sliceSrc; int sliceIdx = -1;
    // Слой атласа как обычная текстура для превью; null, если атлас не выбран или нечитаем.
    Texture2D SliceTex(int slice)
    {
        var a = Atlas();
        if (a == null) return null;
        int idx = Mathf.Clamp(slice, 0, Mathf.Max(0, a.depth - 1));
        if (sliceTex != null && sliceSrc == a && sliceIdx == idx) return sliceTex;
        try
        {
            var px = a.GetPixels32(idx);
            if (sliceTex == null || sliceTex.width != a.width || sliceTex.height != a.height)
                sliceTex = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            sliceTex.SetPixels32(px);
            sliceTex.Apply(false);
            sliceSrc = a; sliceIdx = idx;
            return sliceTex;
        }
        catch (System.Exception) { return null; } // массив не Read/Write или неподдерживаемый формат
    }
    // One checkbox for a flag over the selected vertices; mixed state when they disagree. Returns true when changed.
    bool FlagToggle(EntityMaker m, ref EntityMaker.Box b, int flag, string label, bool narrow)
    {
        int total = 0, count = 0;
        for (int k = 0; k < 4; k++)
        {
            if (((selectedVerts >> k) & 1) == 0) continue;
            total++;
            if (((EntityMaker.GetVertFlags(b, selectedFace, k) >> flag) & 1) != 0) count++;
        }
        bool all = count == total;
        EditorGUI.showMixedValue = count > 0 && count < total;
        bool next = narrow ? EditorGUILayout.ToggleLeft(label, all, GUILayout.Width(44)) : EditorGUILayout.ToggleLeft(label, all);
        EditorGUI.showMixedValue = false;
        if (next == all) return false;
        Undo.RecordObject(m, "Vertex flags");
        for (int k = 0; k < 4; k++)
            if (((selectedVerts >> k) & 1) != 0) EntityMaker.SetVertFlag(ref b, selectedFace, k, flag, next);
        return true;
    }

    // Vertex settings: only random offset and wind (the neighbour rules belong to the whole box).
    void DrawVertexFlags(EntityMaker m)
    {
        var b = m.boxes[selectedBox];
        bool changed = false;
        changed |= FlagToggle(m, ref b, 0, "Random offset", false);
        changed |= FlagToggle(m, ref b, 1, "Wind", false);
        if (!changed) return;
        m.boxes[selectedBox] = b;
        EditorUtility.SetDirty(m);
        EntityMakerAnimator.RescanSoon();
        SceneView.RepaintAll();
    }

    // Box rule: type dropdown, then only the settings of that type. Applies to the whole selected box.
    void DrawBoxRule(EntityMaker m)
    {
        var b = m.boxes[selectedBox];
        bool changed = false;
        int type = EntityMaker.GetBoxType(b);
        EditorGUI.BeginChangeCheck();
        int[] typeValue = { 0, 2, 1, 3 }; // dropdown order None, Neighbors, Wall post, Stairs -> stored 0, 2, 1, 3
        int pick = EditorGUILayout.Popup(type == 2 ? 1 : type == 1 ? 2 : type == 3 ? 3 : 0, new[] { "Type: None", "Type: Neighbors", "Type: Wall post", "Type: Stairs (not implemented)" });
        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(m, "Box rule"); EntityMaker.SetBoxType(ref b, typeValue[pick]); type = typeValue[pick]; changed = true; }
        if (type == 2)
        {
            string[][] labels =
            {
                new[] { "Y: off", "Down: hide", "Down: show", "Up: hide", "Up: show" },
                new[] { "X: off", "-X: hide", "-X: show", "+X: hide", "+X: show" },
                new[] { "Z: off", "-Z: hide", "-Z: show", "+Z: hide", "+Z: show" },
            };
            for (int axis = 0; axis < 3; axis++)
            {
                EditorGUI.BeginChangeCheck();
                int state = EditorGUILayout.Popup(EntityMaker.GetAxis(b, axis), labels[axis]);
                if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(m, "Box rule"); EntityMaker.SetAxis(ref b, axis, state); changed = true; }
            }
        }
        if (!changed) return;
        m.boxes[selectedBox] = b;
        EditorUtility.SetDirty(m);
        SceneView.RepaintAll();
    }
    bool showUVEditor = true;
    static Texture2D uvRefTex;
    static Texture2D UVRefTex()
    {
        if (uvRefTex != null) return uvRefTex;
        // Временная зелёно-жёлтая подложка: U даёт переход зелёный -> жёлтый, V делает ярче.
        uvRefTex = new Texture2D(32, 32) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 32; y++)
            {
                float u = x / 31f, v = y / 31f, k = Mathf.Lerp(.55f, 1f, v);
                uvRefTex.SetPixel(x, y, new Color(u * k, k, 0f, 1f));
            }
        uvRefTex.Apply();
        return uvRefTex;
    }
    Vector2 uvGrab;
    // Переключатели отражения UV (стиль редактора текстур блоков): D, H, V; зелёный = включено. Стоят справа в строке "UV Editor".
    void DrawFlipToggles(EntityMaker m, ref EntityMaker.Box b)
    {
        Rect fr = GUILayoutUtility.GetRect(3 * 20, 16, GUILayout.Width(3 * 20));
        string[] flipLabels = { " D", " H", " V" };
        for (int k = 0; k < 3; k++)
        {
            Rect r = new Rect(fr.x + k * 20, fr.y, 16, 16);
            int bit = 1 << (selectedFace * 3 + k);
            EditorGUI.DrawRect(r, (b.flipMask & bit) != 0 ? Color.green : Color.gray);
            if (GUI.Button(r, flipLabels[k], GUIStyle.none))
            {
                Undo.RecordObject(m, "Flip Entity UV");
                b.flipMask ^= bit;
                m.boxes[selectedBox] = b;
                EditorUtility.SetDirty(m);
            }
        }
    }
    void DrawUVEditor(EntityMaker m, EntityMaker.Box b)
    {
        if (!EntityMaker.HasUV(b))
        {
            Undo.RecordObject(m, "Init Entity UV");
            EntityMaker.EnsureUV(ref b);
            m.boxes[selectedBox] = b;
            EditorUtility.SetDirty(m);
        }
        int T = AtlasSize();
        Vector2Int sz = EntityMaker.FaceUVSize(b, selectedFace);
        Vector2Int origin = b.uvOrigin[selectedFace];
        origin.x = Mathf.Clamp(origin.x, 0, Mathf.Max(0, T - sz.x)); origin.y = Mathf.Clamp(origin.y, 0, Mathf.Max(0, T - sz.y));

        GUILayout.Space(5);
        float side = EditorGUIUtility.currentViewWidth - 22;
        Rect rect = GUILayoutUtility.GetRect(side, side);
        GUILayout.Space(5);
        float c = rect.width / T;
        GUI.Box(rect, GUIContent.none);
        Texture2D shown = SliceTex(EntityMaker.GetSlice(b, selectedFace));
        GUI.DrawTexture(rect, shown != null ? shown : UVRefTex(), ScaleMode.StretchToFill);
        Rect view = new Rect(rect.x + origin.x * c, rect.yMax - (origin.y + sz.y) * c, sz.x * c, sz.y * c);
        Color edge = Color.blue; float w = 1f;
        EditorGUI.DrawRect(new Rect(view.x - w, view.y - w, view.width + 2 * w, w), edge);
        EditorGUI.DrawRect(new Rect(view.x - w, view.yMax, view.width + 2 * w, w), edge);
        EditorGUI.DrawRect(new Rect(view.x - w, view.y, w, view.height), edge);
        EditorGUI.DrawRect(new Rect(view.xMax, view.y, w, view.height), edge);

        int id = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (e.button == 0 && new Rect(view.x - 3, view.y - 3, Mathf.Max(view.width, 6) + 6, Mathf.Max(view.height, 6) + 6).Contains(e.mousePosition))
                {
                    GUIUtility.hotControl = id;
                    uvGrab = e.mousePosition - view.position;
                    e.Use();
                }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == id)
                {
                    Vector2 tl = e.mousePosition - uvGrab;
                    origin.x = Mathf.Clamp(Mathf.RoundToInt((tl.x - rect.x) / c / 2f) * 2, 0, Mathf.Max(0, T - sz.x));
                    origin.y = Mathf.Clamp(Mathf.RoundToInt(((rect.yMax - tl.y) / c - sz.y) / 2f) * 2, 0, Mathf.Max(0, T - sz.y));
                    GUI.changed = true;
                    e.Use();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                break;
        }

        if (origin != b.uvOrigin[selectedFace])
        {
            Undo.RecordObject(m, "Edit Entity UV");
            b.uvOrigin[selectedFace] = origin;
            m.boxes[selectedBox] = b;
            EditorUtility.SetDirty(m);
            Repaint();
        }
    }
    void OnSceneGUI()
    {
        if (Event.current.type == EventType.Repaint) { SyncMesh((EntityMaker)target); SetSelectionOutline(false); } // Unity may reset the render state after the mesh changes
        int selKey = selectedBox * 8 + selectedFace; // vertex selection belongs to one face: reset when the face changes
        if (selKey != lastSelKey) { lastSelKey = selKey; selectedVerts = 0; }
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Delete && selectedBox >= 0 && selectedBox < ((EntityMaker)target).boxes.Length)
        {
            var maker = (EntityMaker)target;
            if (selectedFace >= 0)
            {
                // Delete на выбранной грани убирает только её квад.
                Undo.RecordObject(maker, "Remove Entity Face");
                var fb = maker.boxes[selectedBox];
                fb.faceMask &= ~(1 << selectedFace);
                maker.boxes[selectedBox] = fb;
                EditorUtility.SetDirty(maker);
                Event.current.Use();
                Repaint();
                SceneView.RepaintAll();
                return;
            }
            Undo.RecordObject(maker, "Delete Entity Box");
            var list = new List<EntityMaker.Box>(maker.boxes);
            list.RemoveAt(selectedBox);
            maker.boxes = list.ToArray();
            selectedBox = -1; selectedFace = -1;
            EditorUtility.SetDirty(maker);
            Event.current.Use();
            SceneView.RepaintAll();
            return;
        }
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        var m = (EntityMaker)target; DrawVolume(m); DrawBoundsVolume(m); DrawNeighborLabels(m); DrawBoxes(m); DrawVertexHandles(m); if (!drawing) DrawBoxHandles(m); HandleInput(m); if (drawing) DrawPreview(m);
    }
    // Метки имитации соседей в сцене: на расстоянии полблока от граней куба, с числом 0..255. Колесо мыши над меткой меняет число
    // и не двигает камеру сцены (событие колеса гасится).
    GUIStyle neighborStyle;
    void DrawNeighborLabels(EntityMaker m)
    {
        if (m.neighbors == null || m.neighbors.Length != 7)
        {
            Undo.RecordObject(m, "Entity Neighbors");
            var old = m.neighbors;
            m.neighbors = new byte[7];
            if (old != null) System.Array.Copy(old, m.neighbors, Mathf.Min(old.Length, 7));
            EditorUtility.SetDirty(m);
        }
        var sv = SceneView.currentDrawingSceneView;
        if (sv == null || sv.camera == null) return;
        if (neighborStyle == null)
            neighborStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        Event e = Event.current;
        Transform camTr = sv.camera.transform;
        for (int f = 0; f < 6; f++)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Vector3 dir = Vector3.zero; dir[f >> 1] = (f & 1) == 0 ? -1f : 1f;
            Vector3 world = m.transform.TransformPoint(new Vector3(.5f, .5f, .5f) + dir); // центр стороны + 0.5 блока от грани
            float radius = HandleUtility.GetHandleSize(world) * 0.22f;
            // Наведение считаем в экранных координатах, а не через nearestControl: так оно не зависит от порядка id.
            Vector2 sp = HandleUtility.WorldToGUIPoint(world);
            float px = (HandleUtility.WorldToGUIPoint(world + camTr.right * radius) - sp).magnitude;
            bool over = (e.mousePosition - sp).magnitude <= px;
            if (e.type == EventType.Layout) HandleUtility.AddControl(id, over ? 0f : HandleUtility.DistanceToCircle(world, radius));
            else if (e.type == EventType.Repaint)
            {
                bool filled = m.neighbors[f] > 0;
                                Handles.color = over ? new Color(1f, .85f, .1f, .95f) : (filled ? new Color(.1f, .45f, .15f, .9f) : new Color(.15f, .15f, .15f, .85f));
                Handles.DrawSolidDisc(world, camTr.forward, radius);
                Handles.BeginGUI();
                GUI.Label(new Rect(sp.x - 30f, sp.y - 14f, 60f, 28f), m.neighbors[f].ToString(), neighborStyle);
                Handles.EndGUI();
            }
            else if (e.type == EventType.ScrollWheel && over)
            {
                int v = Mathf.Clamp(m.neighbors[f] + (e.delta.y < 0f ? 1 : -1), 0, 255);
                if (v != m.neighbors[f])
                {
                    Undo.RecordObject(m, "Entity Neighbors");
                    m.neighbors[f] = (byte)v;
                    EditorUtility.SetDirty(m);
                    EntityMeshBuilder.ApplyNeighbors(m);
                }
                e.Use(); // колесо над меткой не отдаётся камере сцены
                SceneView.RepaintAll();
            }
        }
    }

    static Vector3 VertexWorld(EntityMaker m, EntityMaker.Box b, int f, int k)
    {
        return m.transform.TransformPoint(b.position + b.rotation * FaceQuad(b.size, f)[k]);
    }
    // Nearest of the 4 face vertices within 12 px of the mouse, or -1.
    int PickVertex(EntityMaker m, Vector2 mouse)
    {
        var b = m.boxes[selectedBox];
        int best = -1; float bestD = 12f;
        for (int k = 0; k < 4; k++)
        {
            float d = (HandleUtility.WorldToGUIPoint(VertexWorld(m, b, selectedFace, k)) - mouse).magnitude;
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }
    // Draws the face vertices: white = normal, yellow = selected; orange ring = random offset, cyan ring = wind.
    void DrawVertexHandles(EntityMaker m)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (selectedBox < 0 || selectedBox >= m.boxes.Length || selectedFace < 0) return;
        var sv = SceneView.currentDrawingSceneView;
        if (sv == null || sv.camera == null) return;
        Vector3 fwd = sv.camera.transform.forward;
        var b = m.boxes[selectedBox];
        for (int k = 0; k < 4; k++)
        {
            Vector3 w = VertexWorld(m, b, selectedFace, k);
            float r = HandleUtility.GetHandleSize(w) * 0.05f;
            int fl = EntityMaker.GetVertFlags(b, selectedFace, k);
            if ((fl & 1) != 0) { Handles.color = new Color(1f, .55f, .1f, 1f); Handles.DrawWireDisc(w, fwd, r * 2.2f); }
            if ((fl & 2) != 0) { Handles.color = new Color(.2f, .85f, 1f, 1f); Handles.DrawWireDisc(w, fwd, r * 3.2f); }
            Handles.color = ((selectedVerts >> k) & 1) != 0 ? new Color(1f, .9f, .1f, 1f) : Color.white;
            Handles.DrawSolidDisc(w, fwd, r);
        }
    }

    void HandleInput(EntityMaker m)
    {
        Event e = Event.current; if (e.button != 0 || e.alt) return;
        if (e.type == EventType.MouseDown && selectedBox >= 0 && selectedBox < m.boxes.Length && selectedFace >= 0)
        {
            // Third selection level: the 4 vertices of the selected face. Ctrl toggles, plain click replaces.
            int vh = PickVertex(m, e.mousePosition);
            if (vh >= 0)
            {
                selectedVerts = (e.control || e.command) ? selectedVerts ^ (1 << vh) : 1 << vh;
                e.Use(); Repaint(); SceneView.RepaintAll();
                return;
            }
        }
        if (e.control) return;
        if (e.type == EventType.MouseDown)
        {
            bool boxSelected = selectedBox >= 0 && selectedBox < m.boxes.Length;
            // Пока коробка выбрана, луч проверяется только по ней: другие коробки выбрать нельзя.
            int volumeHit = PickBoxRay(m, HandleUtility.GUIPointToWorldRay(e.mousePosition), boxSelected ? selectedBox : -1, out int hitFace);
            if (volumeHit >= 0)
            {
                if (boxSelected) { if (hitFace >= 0) selectedFace = hitFace; }
                else { selectedBox = volumeHit; selectedFace = -1; }
                e.Use();
                Repaint();
                SceneView.RepaintAll();
                return;
            }
            if (boxSelected)
            {
                // Клик мимо выбранной коробки: грань -> коробка -> ничего. Новую коробку не выбираем и не рисуем.
                if (selectedVerts != 0) selectedVerts = 0; else if (selectedFace >= 0) selectedFace = -1; else selectedBox = -1;
                drawing = false;
                e.Use();
                Repaint();
                SceneView.RepaintAll();
                return;
            }
        }
        Vector3? hit = Floor(m, e.mousePosition);
        if (!hit.HasValue)
        {
            if (e.type == EventType.MouseDown)
            {
                if (selectedFace >= 0) selectedFace = -1; else selectedBox = -1;
                Repaint();
                drawing = false;
                SceneView.RepaintAll();
                e.Use();
            }
            return;
        }
        if (e.type == EventType.MouseDown)
        {
            if (selectedFace >= 0) { selectedFace = -1; e.Use(); Repaint(); SceneView.RepaintAll(); return; }
            int box = Pick(m, hit.Value);
            if (box >= 0) { selectedBox = box; selectedFace = -1; e.Use(); Repaint(); SceneView.RepaintAll(); return; }
            drawing = true; start = Snap(m, hit.Value); current = start; e.Use(); SceneView.RepaintAll(); return;
        }
        if (!drawing) return;
        current = Snap(m, hit.Value);
        if (e.type == EventType.MouseDrag || e.type == EventType.MouseMove) { e.Use(); SceneView.RepaintAll(); return; }
        if (e.type == EventType.MouseUp)
        {
            if (Mathf.Abs(current.x - start.x) < 0.0001f && Mathf.Abs(current.z - start.z) < 0.0001f)
            {
                drawing = false;
                selectedBox = -1;
                e.Use();
                SceneView.RepaintAll();
                return;
            }
            Undo.RecordObject(m, "Draw Entity Box");
            var b = new EntityMaker.Box { position = new Vector3(Mathf.Min(start.x, current.x), 0f, Mathf.Min(start.z, current.z)), size = new Vector3(Mathf.Abs(current.x - start.x), 0, Mathf.Abs(current.z - start.z)), rotation = Quaternion.identity };
            var list = new List<EntityMaker.Box>(m.boxes) { b }; m.boxes = list.ToArray(); selectedBox = m.boxes.Length - 1; selectedFace = -1; drawing = false; EditorUtility.SetDirty(m); e.Use(); SceneView.RepaintAll();
        }
    }
    static Vector3? Floor(EntityMaker m, Vector2 mouse)
    {
        Ray r = HandleUtility.GUIPointToWorldRay(mouse); Plane p = new Plane(m.transform.up, m.transform.position); if (!p.Raycast(r, out float d)) return null;
        Vector3 v = m.transform.InverseTransformPoint(r.GetPoint(d)); if (v.x < 0 || v.z < 0 || v.x > 1f || v.z > 1f) return null; return v;
    }
    static Vector3 Snap(EntityMaker m, Vector3 v) { float step = 1f / 16f; return new Vector3(Mathf.Round(v.x / step) * step, 0, Mathf.Round(v.z / step) * step); }
    static int Pick(EntityMaker m, Vector3 point)
    {
        for (int i = m.boxes.Length - 1; i >= 0; i--) { var b = m.boxes[i]; if (b.position.y > 0.001f) continue; /* raised boxes are picked by clicking them, not the floor below */ Vector3 p = Quaternion.Inverse(b.rotation) * (point - b.position - b.rotation * (b.size * .5f)); if (Mathf.Abs(p.x) <= b.size.x * .5f && Mathf.Abs(p.z) <= b.size.z * .5f) return i; }
        return -1;
    }

    static int PickBoxRay(EntityMaker m, Ray worldRay, int only, out int face)
    {
        int best = -1; float bestT = float.MaxValue; face = -1;
        for (int i = m.boxes.Length - 1; i >= 0; i--)
        {
            if (only >= 0 && i != only) continue;
            var b = m.boxes[i];
            Matrix4x4 matrix = m.transform.localToWorldMatrix * Matrix4x4.TRS(b.position, b.rotation, Vector3.one);
            Matrix4x4 inv = matrix.inverse;
            Ray ray = new Ray(inv.MultiplyPoint3x4(worldRay.origin), inv.MultiplyVector(worldRay.direction));
            Vector3 bounds = b.size;
            // A flat box (size 0 on any axis) still needs a hit slab; the face the ray enters through is the one on the clicked side.
            bounds = Vector3.Max(bounds, Vector3.one * 0.001f);
            if (RayBounds(ray, Vector3.zero, bounds, out float t, out int f) && t < bestT) { best = i; bestT = t; face = f; }
        }
        return best;
    }

    // face = axis * 2 + (0: вход через min-сторону, 1: через max-сторону); -1, если луч начинается внутри.
    static bool RayBounds(Ray ray, Vector3 min, Vector3 max, out float t, out int face)
    {
        float near = 0f, far = float.MaxValue; face = -1; t = 0f;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Mathf.Abs(ray.direction[axis]) < 0.000001f)
            {
                if (ray.origin[axis] < min[axis] || ray.origin[axis] > max[axis]) return false;
                continue;
            }
            float a = (min[axis] - ray.origin[axis]) / ray.direction[axis];
            float b = (max[axis] - ray.origin[axis]) / ray.direction[axis];
            bool enterMin = ray.direction[axis] > 0f;
            if (a > b) { float tmp = a; a = b; b = tmp; }
            if (a > near) { near = a; face = axis * 2 + (enterMin ? 0 : 1); }
            far = Mathf.Min(far, b);
            if (near > far) return false;
        }
        t = near;
        return far >= 0f;
    }

    static Vector3[] FaceQuad(Vector3 size, int f)
    {
        int axis = f >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
        float c = (f & 1) == 0 ? 0f : size[axis];
        Vector3[] q = new Vector3[4];
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = Vector3.zero; p[axis] = c;
            p[u] = (k == 1 || k == 2) ? size[u] : 0f;
            p[v] = (k == 2 || k == 3) ? size[v] : 0f;
            q[k] = p;
        }
        return q;
    }

    void DrawBoxes(EntityMaker m)
    {
        bool has = selectedBox >= 0 && selectedBox < m.boxes.Length;
        int first = has ? selectedBox : 0, last = has ? selectedBox + 1 : m.boxes.Length;
        for (int i = first; i < last; i++)
        {
            var b = m.boxes[i];
            Handles.matrix = m.transform.localToWorldMatrix * Matrix4x4.TRS(b.position, b.rotation, Vector3.one);
            bool sel = i == selectedBox;
            for (int f = 0; f < 6; f++)
            {
                if (!sel) break; // no face highlight at all unless this box is selected
                bool exists = EntityMaker.HasFace(b, f), isSel = f == selectedFace;
                if (!exists && !isSel) continue;
                Color fill = isSel ? new Color(1f, .85f, .1f, exists ? .45f : .2f) : new Color(.45f, .4f, 1f, .13f); // existing faces: faint blue-violet
                Handles.DrawSolidRectangleWithOutline(FaceQuad(b.size, f), fill, isSel ? new Color(1f, .9f, .2f, 1f) : Color.clear);
            }
            if (sel)
            {
                Handles.color = new Color(0f, .22f, .02f, 1f);
                Handles.DrawWireCube(b.size * .5f, b.size);
                Handles.color = new Color(.15f, 1f, .25f, 1f);
                Handles.DrawWireCube(b.size * .5f, b.size);
            }
            else
            {
                Handles.color = new Color(.2f, 1f, .35f, .9f);
                Handles.DrawWireCube(b.size * .5f, b.size);
            }
        }
        Handles.matrix = Matrix4x4.identity;
    }

    void DrawBoxHandles(EntityMaker m)
    {
        if (selectedBox < 0 || selectedBox >= m.boxes.Length || selectedFace >= 0) return;
        EntityMaker.Box box = m.boxes[selectedBox];
        Transform tr = m.transform;
        Quaternion worldRotation = tr.rotation * box.rotation;
        Vector3 worldCenter = tr.TransformPoint(box.position + box.rotation * (box.size * 0.5f));
        Vector3 worldHeightHandle = tr.TransformPoint(box.position + box.rotation * new Vector3(box.size.x * 0.5f, box.size.y, box.size.z * 0.5f));

        EditorGUI.BeginChangeCheck();
        Vector3 movedCenter = Handles.PositionHandle(worldCenter, worldRotation);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(m, "Move Entity Box");
            Vector3 local = tr.InverseTransformPoint(movedCenter);
            float step = 1f / 16f;
            // Привязывается угол (position), а не центр: так позиция всегда лежит на сетке 1/32, даже при нечётных размерах.
            Vector3 corner = local - box.rotation * (box.size * 0.5f);
            box.position = new Vector3(Mathf.Round(corner.x / step) * step, Mathf.Round(corner.y / step) * step, Mathf.Round(corner.z / step) * step);
            m.boxes[selectedBox] = box;
            EditorUtility.SetDirty(m);
            return;
        }

        EditorGUI.BeginChangeCheck();
        Vector3 movedCorner = Handles.Slider(worldHeightHandle, worldRotation * Vector3.up, HandleUtility.GetHandleSize(worldHeightHandle) * 0.12f, Handles.CubeHandleCap, 0f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(m, "Resize Entity Box");
            Vector3 localPoint = Quaternion.Inverse(box.rotation) * (tr.InverseTransformPoint(movedCorner) - box.position);
            float height = Mathf.Clamp(Mathf.Round(localPoint.y * 16f) / 16f, 0f, Mathf.Max(0f, 2f - box.position.y)); // top is limited to 2 blocks
            box.size = new Vector3(box.size.x, height, box.size.z);
            m.boxes[selectedBox] = box;
            EditorUtility.SetDirty(m);
        }
    }
    void DrawPreview(EntityMaker m) { Handles.matrix = m.transform.localToWorldMatrix; Handles.color = Color.yellow; Vector3 size = new Vector3(Mathf.Abs(current.x - start.x), 0, Mathf.Abs(current.z - start.z)); Handles.DrawWireCube(new Vector3(Mathf.Min(start.x, current.x), 0, Mathf.Min(start.z, current.z)) + size * .5f, size); Handles.matrix = Matrix4x4.identity; }
    static void DrawVolume(EntityMaker m)
    {
        Vector3 s = Vector3.one; Vector3[] p = { Vector3.zero, new Vector3(s.x,0,0), new Vector3(0,s.y,0), new Vector3(s.x,s.y,0), new Vector3(0,0,s.z), new Vector3(s.x,0,s.z), new Vector3(0,s.y,s.z), s }; int[,] e = { {0,1},{0,2},{0,4},{1,3},{1,5},{2,3},{2,6},{3,7},{4,5},{4,6},{5,7},{6,7} };
        Handles.matrix = m.transform.localToWorldMatrix; Handles.color = new Color(1,1,1,.16f); for (int i=1;i<16;i++){float x=s.x*i/16f,z=s.z*i/16f; Handles.DrawAAPolyLine(1,new Vector3(x,0,0),new Vector3(x,0,s.z)); Handles.DrawAAPolyLine(1,new Vector3(0,0,z),new Vector3(s.x,0,z));} Edges(p,e,Color.black,3); Edges(p,e,Color.white,1);
        // Маркер центра основания (y = 0): мини-трансформ, по 1/32 блока в каждую сторону. X красный, Y зелёный, Z синий.
        Vector3 c = new Vector3(.5f, 0f, .5f); float L = 1f / 32f;
        Handles.color = Color.red; Handles.DrawAAPolyLine(3, c - Vector3.right * L, c + Vector3.right * L);
        Handles.color = Color.green; Handles.DrawAAPolyLine(3, c - Vector3.up * L, c + Vector3.up * L);
        Handles.color = Color.blue; Handles.DrawAAPolyLine(3, c - Vector3.forward * L, c + Vector3.forward * L);
        Handles.matrix=Matrix4x4.identity;
    }
    static void Edges(Vector3[] p,int[,] e,Color c,float w){Handles.color=c;for(int i=0;i<e.GetLength(0);i++)Handles.DrawAAPolyLine(w,p[e[i,0]],p[e[i,1]]);}
}

// Отдельное окно выбора текстуры: сетка всех слоёв общего атласа. Миниатюры создаются только для видимых строк.
public sealed class EntityTexturePicker : EditorWindow
{
    const int Cell = 64, Pad = 4, Top = 0;
    EntityMaker target; int boxIndex, face;
    Vector2 scroll;
    readonly Dictionary<int, Texture2D> thumbs = new Dictionary<int, Texture2D>();
    Texture2DArray thumbsSrc;

    public static void Open(EntityMaker target, int boxIndex, int face)
    {
        var w = GetWindow<EntityTexturePicker>(true, "Select texture", true);
        w.target = target; w.boxIndex = boxIndex; w.face = face;
        w.minSize = new Vector2(Cell + 2 * Pad + 20, 160);
        w.ShowUtility();
        w.Repaint();
    }
    void OnDisable() { ClearThumbs(); }
    void ClearThumbs() { foreach (var t in thumbs.Values) if (t != null) DestroyImmediate(t); thumbs.Clear(); }
    Texture2D Thumb(Texture2DArray a, int i)
    {
        if (thumbs.TryGetValue(i, out var t) && t != null) return t;
        try
        {
            t = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(a.GetPixels32(i));
            t.Apply(false);
        }
        catch (System.Exception) { if (t != null) DestroyImmediate(t); t = null; }
        thumbs[i] = t;
        return t;
    }
    void OnGUI()
    {
        var a = EntityMakerEditor.Atlas();
        if (target == null || a == null || boxIndex < 0 || boxIndex >= target.boxes.Length) { EditorGUILayout.HelpBox("No EntityMaker or atlas selected.", MessageType.Info); return; }
        if (thumbsSrc != a) { ClearThumbs(); thumbsSrc = a; }

        int cols = Mathf.Max(1, Mathf.FloorToInt((position.width - 16 - Pad) / (Cell + Pad)));
        int rows = Mathf.CeilToInt(a.depth / (float)cols);
        Rect view = new Rect(0, Top, position.width, position.height - Top);
        Rect content = new Rect(0, 0, position.width - 16, rows * (Cell + Pad) + Pad);
        scroll = GUI.BeginScrollView(view, scroll, content);
        int firstRow = Mathf.Max(0, Mathf.FloorToInt(scroll.y / (Cell + Pad)) - 1);
        int lastRow = Mathf.Min(rows, Mathf.CeilToInt((scroll.y + view.height) / (Cell + Pad)) + 1);
        Event e = Event.current;
        for (int r = firstRow; r < lastRow; r++)
            for (int c = 0; c < cols; c++)
            {
                int i = r * cols + c;
                if (i >= a.depth) break;
                Rect cell = new Rect(Pad + c * (Cell + Pad), Pad + r * (Cell + Pad), Cell, Cell);
                if (e.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(cell, new Color(.12f, .12f, .12f, 1f));
                    var t = Thumb(a, i);
                    if (t != null) GUI.DrawTexture(cell, t, ScaleMode.StretchToFill);
                    if (i == EntityMaker.GetSlice(target.boxes[boxIndex], face))
                    {
                        Color sc = new Color(.2f, .6f, 1f, 1f);
                        EditorGUI.DrawRect(new Rect(cell.x - 2, cell.y - 2, cell.width + 4, 2), sc);
                        EditorGUI.DrawRect(new Rect(cell.x - 2, cell.yMax, cell.width + 4, 2), sc);
                        EditorGUI.DrawRect(new Rect(cell.x - 2, cell.y, 2, cell.height), sc);
                        EditorGUI.DrawRect(new Rect(cell.xMax, cell.y, 2, cell.height), sc);
                    }
                    GUI.Label(new Rect(cell.x + 2, cell.yMax - 14, cell.width, 14), i.ToString(), EditorStyles.miniLabel);
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && cell.Contains(e.mousePosition))
                {
                    if (i != EntityMaker.GetSlice(target.boxes[boxIndex], face))
                    {
                        Undo.RecordObject(target, "Entity Face Texture");
                        var bx = target.boxes[boxIndex];
                        EntityMaker.SetSlice(ref bx, face, i);
                        target.boxes[boxIndex] = bx;
                        EditorUtility.SetDirty(target);
                        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                    }
                    e.Use();
                    if (e.clickCount >= 2) { GUI.EndScrollView(); Close(); GUIUtility.ExitGUI(); return; }
                }
            }
        GUI.EndScrollView();
    }
}
#endif
