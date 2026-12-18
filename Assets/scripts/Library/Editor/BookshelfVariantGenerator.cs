using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds bookshelf prefab variants from the library shelf (models/Library/Bookshelf.blend) and the "shelf's worth
/// of books" rows (BOOK_SHELF_A/B/C.obj). Shelf levels are found by raycasting the shelf mesh, so any shelf model
/// works. Every level gets a random row; books are reshuffled, recolored from the palette, nudged, and some gaps get
/// a book leaning into them. Output: models/Library/Variants/Bookshelf Variant N.prefab (+ palette materials).
/// Re-running overwrites the same files, so prefab references in scenes stay valid.
/// </summary>
public class BookshelfVariantGenerator : EditorWindow
{
    private const string LibraryFolder = "Assets/models/Library";

    [SerializeField] private GameObject shelf;
    [SerializeField] private List<GameObject> bookRows = new List<GameObject>();
    [SerializeField] private int variantCount = 6;
    [SerializeField] private int seed = 1218;
    [SerializeField] private string outputFolder = LibraryFolder + "/Variants";
    [SerializeField] private bool booksOnTop;
    [SerializeField] private bool spinesAtLocalPlusZ = true;
    [SerializeField, Range(0f, 0.4f)] private float gapChance = 0.12f;
    [SerializeField, Range(0f, 1f)] private float leanIntoGapChance = 0.6f;
    [SerializeField, Range(0f, 8f)] private float maxYaw = 3f;
    [SerializeField] private bool tintWood = true;

    [SerializeField] private List<Color> bookPalette = new List<Color>
    {
        new Color(0.55f, 0.12f, 0.12f), //oxblood
        new Color(0.13f, 0.2f, 0.42f),  //navy
        new Color(0.16f, 0.36f, 0.22f), //forest
        new Color(0.85f, 0.65f, 0.18f), //mustard
        new Color(0.12f, 0.45f, 0.47f), //teal
        new Color(0.9f, 0.86f, 0.74f),  //cream
        new Color(0.42f, 0.27f, 0.16f), //leather brown
        new Color(0.12f, 0.12f, 0.13f), //black
        new Color(0.88f, 0.44f, 0.16f), //orange
        new Color(0.5f, 0.3f, 0.5f),    //plum
        new Color(0.62f, 0.66f, 0.7f),  //library grey
        new Color(0.78f, 0.24f, 0.2f),  //red
    };
    [SerializeField] private List<Color> woodTints = new List<Color>
    {
        Color.white,
        new Color(0.78f, 0.66f, 0.55f),
        new Color(0.6f, 0.48f, 0.38f),
    };

    [MenuItem("Lil Windows/Library/Bookshelf Variant Generator")]
    private static void Open()
    {
        var window = GetWindow<BookshelfVariantGenerator>("Bookshelf Variants");
        window.FillDefaults();
    }

    private void FillDefaults()
    {
        if(shelf == null) shelf = AssetDatabase.LoadAssetAtPath<GameObject>(LibraryFolder + "/Bookshelf.blend");
        if(bookRows.Count == 0)
        {
            foreach(string row in new[] { "BOOK_SHELF_A", "BOOK_SHELF_B", "BOOK_SHELF_C" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(LibraryFolder + "/" + row + ".obj");
                if(asset != null) bookRows.Add(asset);
            }
        }
    }

    private void OnGUI()
    {
        var so = new SerializedObject(this);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(shelf)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(bookRows)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(variantCount)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(seed)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(outputFolder)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(booksOnTop)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(spinesAtLocalPlusZ)), new GUIContent("Spines At Row +Z", "Flip if books come out backwards."));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(gapChance)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(leanIntoGapChance)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(maxYaw)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tintWood)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(bookPalette)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(woodTints)), true);
        so.ApplyModifiedProperties();

        EditorGUILayout.Space();
        using(new EditorGUI.DisabledScope(shelf == null || bookRows.All(r => r == null) || variantCount <= 0))
        {
            if(GUILayout.Button("Generate " + variantCount + " Variant(s)", GUILayout.Height(30))) Generate();
        }
    }

    // ---------- generation ----------

    private struct Level
    {
        public float height;     //world y of the shelf surface
        public float clearance;  //free height above it
        public float minWidth, maxWidth; //inner extent along the width axis (world)
    }

    private void Generate()
    {
        var random = new System.Random(seed);
        EnsureFolder(outputFolder);
        EnsureFolder(outputFolder + "/Materials");
        List<Material> bookMats = PaletteMaterials(bookPalette, "Book");
        List<GameObject> rows = bookRows.Where(r => r != null).ToList();

        int made = 0;
        try
        {
            for(int v = 0; v < variantCount; v++)
            {
                EditorUtility.DisplayProgressBar("Bookshelf Variants", "Variant " + (v + 1), (float)v / variantCount);
                GameObject root = BuildVariant(v, rows, bookMats, random);
                if(root == null) continue;
                string path = outputFolder + "/Bookshelf Variant " + (v + 1) + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                DestroyImmediate(root);
                made++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[BookshelfVariantGenerator] Saved " + made + " variant(s) to " + outputFolder + ".");
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(outputFolder));
    }

    private GameObject BuildVariant(int index, List<GameObject> rows, List<Material> bookMats, System.Random random)
    {
        var root = new GameObject("Bookshelf Variant " + (index + 1));
        var shelfInstance = (GameObject)PrefabUtility.InstantiatePrefab(shelf, root.transform);
        shelfInstance.transform.localPosition = Vector3.zero;

        if(tintWood && woodTints.Count > 0) TintWood(shelfInstance, woodTints[index % woodTints.Count]);

        //temporary colliders so the shelf can be measured with raycasts
        var temp = new List<MeshCollider>();
        foreach(MeshFilter mf in shelfInstance.GetComponentsInChildren<MeshFilter>())
        {
            if(mf.sharedMesh == null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            temp.Add(mc);
        }
        Physics.SyncTransforms();

        Bounds bounds = WorldBounds(shelfInstance);
        bool widthIsX = bounds.size.x >= bounds.size.z;
        Vector3 widthAxis = widthIsX ? Vector3.right : Vector3.forward;
        Vector3 depthAxis = widthIsX ? Vector3.forward : Vector3.right;
        float depthSize = widthIsX ? bounds.size.z : bounds.size.x;

        List<Level> levels = FindLevels(temp, bounds, widthAxis);
        int openSign = OpenSide(temp, bounds, levels, depthAxis, depthSize);

        int placed = 0;
        for(int i = 0; i < levels.Count; i++)
        {
            Level level = levels[i];
            GameObject rowModel = rows[random.Next(rows.Count)];
            if(PlaceRow(root.transform, rowModel, level, bounds, widthAxis, depthAxis, depthSize, openSign, bookMats, random, i)) placed++;
        }

        foreach(MeshCollider mc in temp) DestroyImmediate(mc);

        //one simple collider for gameplay
        var box = root.AddComponent<BoxCollider>();
        box.center = bounds.center - root.transform.position;
        box.size = bounds.size;

        if(placed == 0) Debug.LogWarning("[BookshelfVariantGenerator] Found no shelf levels with room for books on " + shelf.name + ".");
        return root;
    }

    private List<Level> FindLevels(List<MeshCollider> colliders, Bounds bounds, Vector3 widthAxis)
    {
        var levels = new List<Level>();
        Vector3 probe = bounds.center;
        float y = bounds.max.y + 0.5f;
        for(int guard = 0; guard < 16; guard++)
        {
            if(!Cast(colliders, new Ray(new Vector3(probe.x, y, probe.z), Vector3.down), bounds.size.y + 1f, out RaycastHit floor)) break;
            float h = floor.point.y;
            bool roofed = Cast(colliders, new Ray(new Vector3(probe.x, h + 0.002f, probe.z), Vector3.up), bounds.size.y, out RaycastHit roof);
            float clearance = roofed ? roof.point.y - h : 0f;
            if(!roofed && booksOnTop) clearance = levels.Count > 0 ? levels.Max(l => l.clearance) : bounds.size.y * 0.25f;

            if(clearance > bounds.size.y * 0.05f)
            {
                Vector3 mid = new Vector3(probe.x, h + clearance * 0.5f, probe.z);
                float half = Vector3.Scale(bounds.extents, widthAxis).magnitude;
                float plus = Cast(colliders, new Ray(mid, widthAxis), half * 1.5f, out RaycastHit r) ? r.distance : half;
                float minus = Cast(colliders, new Ray(mid, -widthAxis), half * 1.5f, out RaycastHit l) ? l.distance : half;
                float c = Vector3.Dot(mid, widthAxis);
                levels.Add(new Level { height = h, clearance = clearance, minWidth = c - minus, maxWidth = c + plus });
            }
            y = h - 0.002f; //continue below this surface (rays from inside a mesh pass through it)
        }
        return levels;
    }

    /// <summary>+1 if the shelf is open toward +depth, -1 toward -depth (the side whose ray doesn't hit a back panel).</summary>
    private static int OpenSide(List<MeshCollider> colliders, Bounds bounds, List<Level> levels, Vector3 depthAxis, float depthSize)
    {
        if(levels.Count == 0) return -1;
        Level level = levels[0];
        Vector3 mid = new Vector3(bounds.center.x, level.height + level.clearance * 0.5f, bounds.center.z);
        bool plusBlocked = Cast(colliders, new Ray(mid, depthAxis), depthSize, out _);
        bool minusBlocked = Cast(colliders, new Ray(mid, -depthAxis), depthSize, out _);
        if(plusBlocked && !minusBlocked) return -1;
        if(minusBlocked && !plusBlocked) return 1;
        return -1;
    }

    private bool PlaceRow(Transform parent, GameObject rowModel, Level level, Bounds shelfBounds, Vector3 widthAxis, Vector3 depthAxis,
        float depthSize, int openSign, List<Material> bookMats, System.Random random, int levelIndex)
    {
        var row = (GameObject)PrefabUtility.InstantiatePrefab(rowModel);
        PrefabUtility.UnpackPrefabInstance(row, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        row.name = "Books " + (levelIndex + 1) + " (" + rowModel.name + ")";
        row.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        row.transform.localScale = Vector3.one;

        List<Transform> books = row.GetComponentsInChildren<MeshRenderer>().Select(r => r.transform).ToList();
        if(books.Count == 0) { DestroyImmediate(row); return false; }

        Bounds rowBounds = LocalBounds(row.transform, books);
        RepackBooks(row.transform, books, rowBounds, bookMats, random);
        rowBounds = LocalBounds(row.transform, row.GetComponentsInChildren<MeshRenderer>().Select(r => r.transform).ToList());

        float innerWidth = (level.maxWidth - level.minWidth) * 0.96f;
        float scale = Mathf.Min(innerWidth / Mathf.Max(0.001f, rowBounds.size.x), level.clearance * 0.9f / Mathf.Max(0.001f, rowBounds.size.y));
        if(scale <= 0f) { DestroyImmediate(row); return false; }

        //row +X along the shelf, spines toward the open side
        Vector3 spineDir = openSign * depthAxis;
        Vector3 rowZ = spinesAtLocalPlusZ ? spineDir : -spineDir;
        row.transform.SetParent(parent, false);
        row.transform.rotation = Quaternion.LookRotation(rowZ, Vector3.up);
        row.transform.localScale = Vector3.one * scale;

        //place: bottom on the shelf, centered along the width, spine edge just inside the open edge
        Vector3 rowCenterWorld = row.transform.TransformPoint(rowBounds.center);
        Vector3 rowBottomWorld = row.transform.TransformPoint(new Vector3(rowBounds.center.x, rowBounds.min.y, rowBounds.center.z));
        float spineLocalZ = spinesAtLocalPlusZ ? rowBounds.max.z : rowBounds.min.z;
        Vector3 spineWorld = row.transform.TransformPoint(new Vector3(rowBounds.center.x, rowBounds.center.y, spineLocalZ));

        float openEdge = Vector3.Dot(shelfBounds.center, depthAxis) + openSign * depthSize * 0.5f;
        float targetSpine = openEdge - openSign * depthSize * 0.06f;
        Vector3 move = Vector3.zero;
        move += widthAxis * ((level.minWidth + level.maxWidth) * 0.5f - Vector3.Dot(rowCenterWorld, widthAxis));
        move += Vector3.up * (level.height - rowBottomWorld.y);
        move += depthAxis * (targetSpine - Vector3.Dot(spineWorld, depthAxis));
        row.transform.position += move;
        return true;
    }

    /// <summary>Shuffles the books along the row, opens random gaps (with a book leaning into some), and recolors.</summary>
    private void RepackBooks(Transform row, List<Transform> books, Bounds rowBounds, List<Material> bookMats, System.Random random)
    {
        var shuffled = books.OrderBy(_ => random.Next()).ToList();
        float cursor = rowBounds.min.x;
        float limit = rowBounds.max.x;

        for(int i = 0; i < shuffled.Count; i++)
        {
            Transform book = shuffled[i];
            Bounds b = LocalBounds(row, new List<Transform> { book });
            float width = b.size.x;
            if(cursor + width > limit)
            {
                DestroyImmediate(book.gameObject);
                continue;
            }

            //wrap in a pivot at the book's bottom-right corner so it can lean and turn in place
            var pivot = new GameObject("Book").transform;
            pivot.SetParent(row, false);
            pivot.localPosition = new Vector3(b.max.x, b.min.y, b.center.z);
            book.SetParent(pivot, true);

            float shiftX = cursor - b.min.x;
            float push = (float)random.NextDouble() * b.size.z * 0.08f; //some spines sit a little deeper
            pivot.localPosition += new Vector3(shiftX, 0f, -push);
            cursor += width + (float)random.NextDouble() * width * 0.05f;

            bool tall = b.size.y > b.size.x;
            bool gap = random.NextDouble() < gapChance && i < shuffled.Count - 1;
            if(gap)
            {
                float gapWidth = Mathf.Lerp(0.6f, 1.6f, (float)random.NextDouble()) * width;
                if(tall && random.NextDouble() < leanIntoGapChance)
                {
                    //tip the top toward the gap: rotate about the bottom corner on the gap side
                    float angle = Mathf.Min(Mathf.Asin(Mathf.Clamp01(gapWidth * 0.85f / b.size.y)) * Mathf.Rad2Deg, 16f);
                    pivot.localRotation = Quaternion.Euler(0f, 0f, -angle);
                }
                cursor += gapWidth;
            }
            else if(tall && maxYaw > 0f)
            {
                pivot.localRotation = Quaternion.Euler(0f, ((float)random.NextDouble() * 2f - 1f) * maxYaw, 0f);
            }

            if(bookMats.Count > 0)
            {
                var renderer = book.GetComponent<MeshRenderer>();
                var mats = new Material[renderer.sharedMaterials.Length];
                Material pick = bookMats[random.Next(bookMats.Count)];
                for(int m = 0; m < mats.Length; m++) mats[m] = pick;
                renderer.sharedMaterials = mats;
            }
        }
    }

    private void TintWood(GameObject shelfInstance, Color tint)
    {
        if(tint == Color.white) return;
        foreach(Renderer r in shelfInstance.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for(int i = 0; i < mats.Length; i++)
            {
                if(mats[i] == null) continue;
                string path = outputFolder + "/Materials/" + Sanitize(mats[i].name) + " Tint " + ColorUtility.ToHtmlStringRGB(tint) + ".mat";
                var tinted = AssetDatabase.LoadAssetAtPath<Material>(path);
                if(tinted == null)
                {
                    tinted = new Material(mats[i]);
                    AssetDatabase.CreateAsset(tinted, path);
                }
                tinted.CopyPropertiesFromMaterial(mats[i]);
                SetColor(tinted, Multiply(BaseColor(mats[i]), tint));
                EditorUtility.SetDirty(tinted);
                mats[i] = tinted;
            }
            r.sharedMaterials = mats;
        }
    }

    // ---------- helpers ----------

    private List<Material> PaletteMaterials(List<Color> colors, string prefix)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var list = new List<Material>();
        for(int i = 0; i < colors.Count; i++)
        {
            string path = outputFolder + "/Materials/" + prefix + " " + (i + 1).ToString("00") + " " + ColorUtility.ToHtmlStringRGB(colors[i]) + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            SetColor(mat, colors[i]);
            if(mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            if(mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.15f);
            EditorUtility.SetDirty(mat);
            list.Add(mat);
        }
        return list;
    }

    private static Color BaseColor(Material m)
    {
        if(m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        return m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
    }

    private static void SetColor(Material m, Color c)
    {
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if(m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private static Color Multiply(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);

    private static bool Cast(List<MeshCollider> colliders, Ray ray, float distance, out RaycastHit best)
    {
        best = default;
        bool any = false;
        foreach(MeshCollider c in colliders)
        {
            if(c.Raycast(ray, out RaycastHit hit, distance) && (!any || hit.distance < best.distance))
            {
                best = hit;
                any = true;
            }
        }
        return any;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if(renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        foreach(Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>Bounds of the given meshes in <paramref name="space"/>'s local coordinates (from mesh vertices' bounds corners).</summary>
    private static Bounds LocalBounds(Transform space, List<Transform> parts)
    {
        bool any = false;
        var result = new Bounds();
        foreach(Transform part in parts)
        {
            var mf = part.GetComponent<MeshFilter>();
            if(mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for(int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = space.InverseTransformPoint(part.TransformPoint(corner));
                if(!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    private static void EnsureFolder(string folder)
    {
        if(AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    private static string Sanitize(string name)
    {
        foreach(char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Replace(" (Instance)", "");
    }
}
