#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// (17/12) · Herramienta del editor: crea y coloca las partículas extra de las armas (guía 02r)
// dentro del prefab FirstPerson y las conecta a WeaponExtraFX. Hecha por Claude (IA).
//
// Menú: Metamorphases > Crear VFX de armas (barra de arriba)
//   1) Crea en VFX/: 2 texturas (cuadrado duro y círculo suave) y 3 materiales URP/Particles/Unlit.
//   2) Abre FirstPerson.prefab y añade (o rehace, si ya existen):
//        Espada  -> VFX_SwordTrail en la punta de la hoja (Trail Renderer, recto y duro)
//        Guantes -> VFX_FistTrail_L / _R en cada puño (Trail Renderer, difuso)
//                   VFX_ShoryukenWind en el Player (líneas que bajan)
//        Cañón   -> VFX_HeatSmoke y VFX_OverheatSparks en la boca (muzzle del CannonWeapon)
//   3) Rellena los campos de WeaponExtraFX de cada arma y guarda el prefab.
// Se puede ejecutar varias veces: borra los VFX_ que creó antes y los vuelve a crear.
// Los colores salen de los ModeData (Blue / Red / Yellow).
public static class WeaponVFXBuilder
{
    const string PrefabPath = "Assets/_Metamorphases/Prefabs/FirstPerson.prefab";
    const string VfxFolder = "Assets/_Metamorphases/VFX";

    [MenuItem("Metamorphases/Crear VFX de armas")]
    public static void Build()
    {
        if (!File.Exists(PrefabPath))
        {
            EditorUtility.DisplayDialog("Crear VFX", "No encuentro " + PrefabPath, "Vale");
            return;
        }
        if (!EditorUtility.DisplayDialog("Crear VFX de armas",
            "Se van a crear texturas y materiales en VFX/ y se va a modificar FirstPerson.prefab " +
            "(estelas, viento y humo).\n\nSi tienes FirstPerson abierto en modo prefab con cambios sin guardar, " +
            "guárdalo antes.", "Crear", "Cancelar"))
            return;

        // ---------- Colores de los modos ----------
        Color blue = new Color(0.35f, 0.55f, 1f), red = new Color(1f, 0.3f, 0.25f), yellow = new Color(1f, 0.85f, 0.25f);
        foreach (string guid in AssetDatabase.FindAssets("t:ModeData"))
        {
            ModeData d = AssetDatabase.LoadAssetAtPath<ModeData>(AssetDatabase.GUIDToAssetPath(guid));
            if (d == null) continue;
            if (d.mode == ColorMode.Blue) blue = d.worldColor;
            else if (d.mode == ColorMode.Red) red = d.worldColor;
            else if (d.mode == ColorMode.Yellow) yellow = d.worldColor;
        }

        // ---------- Texturas y materiales ----------
        EnsureFolder(VfxFolder);
        EnsureFolder(VfxFolder + "/Textures");
        Texture2D texSquare = MakeTexture(VfxFolder + "/Textures/T_VFX_Square.png", 4, false);
        Texture2D texSoft = MakeTexture(VfxFolder + "/Textures/T_VFX_Soft.png", 16, true);

        Material matHard = MakeMaterial(VfxFolder + "/M_VFX_Hard.mat", texSquare, false);       // estela espada, viento
        Material matSoft = MakeMaterial(VfxFolder + "/M_VFX_Soft.mat", texSoft, false);         // estelas guantes, humo
        Material matAdd = MakeMaterial(VfxFolder + "/M_VFX_Additive.mat", texSquare, true);     // chispas

        // ---------- Prefab ----------
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var report = new System.Text.StringBuilder();
        try
        {
            RemoveOld(root.transform);   // primero borrar todo lo de antes (si se ejecuta otra vez)
            foreach (WeaponExtraFX fx in root.GetComponentsInChildren<WeaponExtraFX>(true))
            {
                WeaponBase w = fx.weapon != null ? fx.weapon : fx.GetComponent<WeaponBase>();
                if (w == null) continue;
                int layer = w.model != null ? w.model.layer : fx.gameObject.layer;
                Transform modelRoot = w.model != null ? w.model.transform : w.transform;

                if (w is SwordWeapon)
                {
                    Transform blade = FindDeep(modelRoot, "Weapon_SwordBlade");
                    Transform grip = FindDeep(modelRoot, "Weapon_Sword_Grap");
                    if (blade == null) { report.AppendLine("Espada: no encuentro 'Weapon_SwordBlade' (pon VFX_SwordTrail a mano)."); continue; }
                    Vector3 tip = BladeTip(blade, grip != null ? grip.position : modelRoot.position);
                    TrailRenderer tr = MakeTrail("VFX_SwordTrail", blade, tip, layer, matHard,
                        time: 0.1f, width: 0.03f, taper: false,
                        from: Color.Lerp(blue, Color.white, 0.5f), to: blue);
                    fx.trails = new[] { tr };
                    fx.trailTime = 0.25f;
                    report.AppendLine("Espada: estela en la punta de la hoja.");
                }
                else if (w is GlovesWeapon)
                {
                    Transform l = FindDeep(modelRoot, "L_Globe");
                    Transform r = FindDeep(modelRoot, "R_Globe.001") ?? FindDeep(modelRoot, "R_Globe");
                    var list = new System.Collections.Generic.List<TrailRenderer>();
                    Color y = yellow; y.a = 0.6f;
                    if (l != null) list.Add(MakeTrail("VFX_FistTrail_L", l, Center(l), layer, matSoft, 0.08f, 0.06f, true, y, yellow));
                    if (r != null) list.Add(MakeTrail("VFX_FistTrail_R", r, Center(r), layer, matSoft, 0.08f, 0.06f, true, y, yellow));
                    fx.trails = list.ToArray();
                    fx.trailTime = 0.12f;
                    report.AppendLine("Guantes: " + list.Count + " estelas" + (list.Count < 2 ? " (no encontré algún puño)" : "") + ".");

                    Transform player = FindDeep(root.transform, "Player") ?? root.transform;
                    fx.specialLoop = MakeWind(player, matHard, Color.Lerp(yellow, Color.white, 0.6f));
                    report.AppendLine("Guantes: viento del Shoryuken en '" + player.name + "'.");
                }
                else if (w is CannonWeapon cannon)
                {
                    Transform muzzle = cannon.muzzle != null ? cannon.muzzle : FindDeep(modelRoot, "Ref_Muzzle");
                    if (muzzle == null) { report.AppendLine("Cañón: no tiene Muzzle asignado (pon el humo a mano)."); continue; }
                    fx.heatSmoke = MakeSmoke(muzzle, layer, matSoft);
                    fx.overheatSparks = MakeSparks(muzzle, layer, matAdd, red);
                    report.AppendLine("Cañón: humo y chispas en '" + muzzle.name + "'.");
                }
                EditorUtility.SetDirty(fx);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        string msg = report.Length > 0 ? report.ToString() : "No he encontrado ningún WeaponExtraFX en FirstPerson.";
        Debug.Log("[Crear VFX de armas]\n" + msg);
        EditorUtility.DisplayDialog("Crear VFX de armas", msg, "Vale");
    }

    // ---------------- Estelas ----------------

    static TrailRenderer MakeTrail(string name, Transform parent, Vector3 worldPos, int layer, Material mat,
                                   float time, float width, bool taper, Color from, Color to)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = time;
        tr.widthMultiplier = width;
        tr.widthCurve = taper ? AnimationCurve.Linear(0f, 1f, 1f, 0f) : AnimationCurve.Constant(0f, 1f, 1f);
        tr.minVertexDistance = 0.01f;
        tr.emitting = false;
        tr.alignment = LineAlignment.View;
        tr.textureMode = LineTextureMode.Stretch;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.sharedMaterial = mat;
        to.a = 0f;
        tr.colorGradient = Grad(from, to);
        return tr;
    }

    // ---------------- Partículas ----------------

    static ParticleSystem NewSystem(string name, Transform parent, int layer, Material mat)
    {
        var go = new GameObject(name) { layer = layer };
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.scalingMode = ParticleSystemScalingMode.Local;   // tamaños en metros reales (el brazo tiene escala 0,04)
        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = mat;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    static ParticleSystem MakeWind(Transform player, Material mat, Color color)
    {
        ParticleSystem ps = NewSystem("VFX_ShoryukenWind", player, 0, mat);
        ps.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 0.25f;
        main.startSpeed = 0f;
        main.startSize = 0.03f;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 200;
        var em = ps.emission; em.rateOverTime = 60f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.8f;
        sh.radiusThickness = 0.3f;              // solo el anillo de fuera (que no tape la vista)
        sh.rotation = new Vector3(90f, 0f, 0f); // círculo horizontal alrededor del jugador
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = 0f; vel.y = -12f; vel.z = 0f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Grad(color, Transparent(color));
        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.velocityScale = 0.05f;
        psr.lengthScale = 1f;
        return ps;
    }

    static ParticleSystem MakeSmoke(Transform muzzle, int layer, Material mat)
    {
        ParticleSystem ps = NewSystem("VFX_HeatSmoke", muzzle, layer, mat);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
        main.startSpeed = 0.1f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startColor = new Color(0.85f, 0.85f, 0.85f, 0.4f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // el humo se queda atrás
        main.maxParticles = 100;
        var em = ps.emission; em.rateOverTime = 0f;                    // lo controla WeaponExtraFX
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.03f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0f; vel.y = 0.3f; vel.z = 0f;
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 1.5f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));
        var col = ps.colorOverLifetime; col.enabled = true;
        col.color = Grad(new Color(0.85f, 0.85f, 0.85f, 0.4f), new Color(0.85f, 0.85f, 0.85f, 0f));
        return ps;
    }

    static ParticleSystem MakeSparks(Transform muzzle, int layer, Material mat, Color red)
    {
        ParticleSystem ps = NewSystem("VFX_OverheatSparks", muzzle, layer, mat);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2f);
        main.startSize = 0.01f;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = Color.white;
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.02f;
        var col = ps.colorOverLifetime; col.enabled = true;
        Color orange = Color.Lerp(red, new Color(1f, 0.7f, 0.2f), 0.6f);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(orange, 0.4f), new GradientColorKey(red, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.velocityScale = 0.02f;
        psr.lengthScale = 1f;
        return ps;
    }

    // ---------------- Texturas y materiales ----------------

    static Texture2D MakeTexture(string path, int size, bool soft)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = 1f;
                if (soft)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (c + 0.5f);
                    a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Default;
        imp.filterMode = soft ? FilterMode.Bilinear : FilterMode.Point;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeMaterial(string path, Texture2D tex, bool additive)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;

        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        // Transparente (Surface = Transparent; Blend = Alpha o Additive)
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------- Utilidades ----------------

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // Borra los VFX_ que creó esta herramienta antes (para poder ejecutarla otra vez)
    static void RemoveOld(Transform t)
    {
        string[] names = { "VFX_SwordTrail", "VFX_FistTrail_L", "VFX_FistTrail_R", "VFX_ShoryukenWind", "VFX_HeatSmoke", "VFX_OverheatSparks" };
        foreach (string n in names)
        {
            Transform old;
            while ((old = FindDeep(t, n)) != null) Object.DestroyImmediate(old.gameObject);
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t == null) return null;
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }

    static Vector3 Center(Transform t)
    {
        var mf = t.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null ? t.TransformPoint(mf.sharedMesh.bounds.center) : t.position;
    }

    // Punta de la hoja: el extremo del eje más largo de la malla que está más lejos de la empuñadura
    static Vector3 BladeTip(Transform blade, Vector3 gripPos)
    {
        var mf = blade.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return blade.position;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right
                     : (b.size.y >= b.size.z ? Vector3.up : Vector3.forward);
        float ext = Vector3.Scale(b.extents, axis).magnitude;
        Vector3 a = blade.TransformPoint(b.center + axis * ext);
        Vector3 c = blade.TransformPoint(b.center - axis * ext);
        return (a - gripPos).sqrMagnitude > (c - gripPos).sqrMagnitude ? a : c;
    }

    static Gradient Grad(Color from, Color to)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                  new[] { new GradientAlphaKey(from.a, 0f), new GradientAlphaKey(to.a, 1f) });
        return g;
    }

    static Color Transparent(Color c) { c.a = 0f; return c; }
}
#endif
