using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (12/12) Herramienta de editor: menú  Metamorphases → Animaciones → Guantes: carga + Shoryuken
//
// Rellena Gloves_Charge y Gloves_Shoryuken (no toca Gloves_Idle ni el controller AC_Gloves, que ya son de Jan) y
// asigna el Animator de Gloves_Model al campo "Animator" de GlovesWeapon.
//
// Las poses se escriben "en pantalla" (x = derecha, y = arriba, z = hacia delante, en metros y grados) y la
// herramienta las convierte a los ejes de REF_Glove_R, que está girado 180° en X y escalado 1,35.
// Se anima el pivote Elbow (todo el guante derecho) y R_Wrist (solo el puño, pequeños giros de muñeca).
//
//  · Gloves_Charge: el puño cae y se echa atrás rápido (con un pelín de rebote) y después sigue "enroscándose"
//    despacio hasta que la carga está llena (dura lo mismo que la carga). Se queda en la última pose.
//  · Gloves_Shoryuken: sale disparado hacia arriba y un poco hacia el centro, con los nudillos girando hacia el
//    cielo; aguanta arriba un instante y vuelve al reposo.
// Si lo ejecutas otra vez, se rehacen los dos clips (los retoques a mano en ellos se pierden).
public static class GlovesAnimationSetup
{
    const string Folder = "Assets/_Metamorphases/Animations/Gloves/";
    const string ControllerPath = Folder + "AC_Gloves.controller";
    const string PrefabPath = "Assets/_Metamorphases/Prefabs/FirstPerson.prefab";
    const float Fps = 20f;

    static readonly string[] RotProps = { "localEulerAnglesRaw.x", "localEulerAnglesRaw.y", "localEulerAnglesRaw.z" };
    static readonly string[] PosProps = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };

    // Pose en pantalla: desplazamiento (m) y giro (grados) del guante entero + giro extra de la muñeca
    struct Pose
    {
        public Vector3 pos, rot, wrist;
        public Pose(Vector3 pos, Vector3 rot, Vector3 wrist) { this.pos = pos; this.rot = rot; this.wrist = wrist; }
    }

    [MenuItem("Metamorphases/Animaciones/Guantes: carga + Shoryuken")]
    static void Run()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == PrefabPath)
        {
            EditorUtility.DisplayDialog("Metamorphases",
                "Cierra primero el prefab FirstPerson (flecha < arriba a la izquierda de la jerarquía) y vuelve a ejecutar.", "Vale");
            return;
        }

        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Gloves_Idle.anim");
        var charge = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Gloves_Charge.anim");
        var shoryu = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Gloves_Shoryuken.anim");
        if (idle == null || charge == null || shoryu == null)
        {
            EditorUtility.DisplayDialog("Metamorphases", "Faltan Gloves_Idle, Gloves_Charge o Gloves_Shoryuken en " + Folder, "Vale");
            return;
        }

        // Rutas de los pivotes (de tu Gloves_Idle)
        var paths = AnimationUtility.GetCurveBindings(idle).Select(b => b.path).Distinct().ToList();
        string elbowPath = paths.FirstOrDefault(p => p.EndsWith("Elbow")) ?? "REF_Glove_R/Elbow";
        string wristPath = paths.FirstOrDefault(p => p.EndsWith("Wrist")) ?? elbowPath + "/R_Wrist";

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var gloves = root.GetComponentInChildren<GlovesWeapon>(true);
        if (gloves == null || gloves.rightHand == null)
        {
            PrefabUtility.UnloadPrefabContents(root);
            EditorUtility.DisplayDialog("Metamorphases", "No encuentro GlovesWeapon (o su Right Hand) en " + PrefabPath, "Vale");
            return;
        }

        // Ejes reales del guante derecho (para convertir las poses "de pantalla")
        Quaternion q = gloves.rightHand.localRotation;
        float scale = Mathf.Max(gloves.rightHand.localScale.x, 0.0001f);
        float coilTime = Mathf.Max(gloves.chargeTime - gloves.holdThreshold, 0.4f);   // lo que dura la carga visible
        float shoryuTime = Mathf.Max(gloves.shoryukenHitTime + 0.15f, 0.45f);

        // ---------- Gloves_Charge ----------
        Vector3 coiled = new Vector3(-0.035f, -0.17f, -0.15f);
        Vector3 coiledRot = new Vector3(28f, -10f, 26f);
        Begin(charge);
        Write(charge, q, scale, elbowPath, wristPath, new List<(float, Pose)>
        {
            (0f,       new Pose(Vector3.zero, Vector3.zero, Vector3.zero)),
            (0.08f,    new Pose(new Vector3(0f, -0.06f, -0.03f),      new Vector3(8f, 0f, 6f),     new Vector3(0f, 0f, 4f))),
            (0.2f,     new Pose(new Vector3(-0.02f, -0.135f, -0.115f), new Vector3(23f, -6f, 19f), new Vector3(6f, 0f, 10f))),  // se pasa
            (0.3f,     new Pose(new Vector3(-0.02f, -0.12f, -0.10f),   new Vector3(20f, -5f, 16f), new Vector3(4f, 0f, 8f))),   // rebote
            (coilTime, new Pose(coiled,                               coiledRot,                  new Vector3(10f, 0f, 16f))), // se enrosca despacio
        });

        // ---------- Gloves_Shoryuken ----------
        float T(float f) => f * shoryuTime;
        Begin(shoryu);
        Write(shoryu, q, scale, elbowPath, wristPath, new List<(float, Pose)>
        {
            (0f,       new Pose(coiled, coiledRot, new Vector3(10f, 0f, 16f))),                                      // = final de la carga
            (T(0.13f), new Pose(new Vector3(-0.06f, 0.14f, 0.10f),  new Vector3(-38f, 10f, -8f),  new Vector3(-18f, 0f, -6f))),
            (T(0.27f), new Pose(new Vector3(-0.09f, 0.33f, 0.13f),  new Vector3(-68f, 16f, -22f), new Vector3(-8f, 0f, -12f))), // arriba del todo
            (T(0.55f), new Pose(new Vector3(-0.08f, 0.30f, 0.11f),  new Vector3(-62f, 13f, -18f), new Vector3(-4f, 0f, -8f))),  // aguanta
            (T(1f),    new Pose(Vector3.zero, Vector3.zero, Vector3.zero)),
        });

        // ---------- GlovesWeapon → Animator ----------
        string msg;
        var anim = gloves.GetComponentsInChildren<Animator>(true).FirstOrDefault();
        var ac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (anim != null)
        {
            if (anim.runtimeAnimatorController == null && ac != null) anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            gloves.animator = anim;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            msg = "GlovesWeapon → Animator = " + anim.name;
        }
        else msg = "⚠ No hay Animator dentro de Gloves: añádelo a Gloves_Model y vuelve a ejecutar";
        PrefabUtility.UnloadPrefabContents(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Metamorphases · Guantes",
            "Hecho:\n• Gloves_Charge (" + coilTime.ToString("0.00") + " s, se queda en la última pose)\n" +
            "• Gloves_Shoryuken (" + shoryuTime.ToString("0.00") + " s)\n• " + msg +
            "\n\nGloves_Idle y AC_Gloves no se han tocado. Prueba en Play con los guantes: mantener clic izquierdo y soltar.", "Vale");
    }

    static void Begin(AnimationClip clip)
    {
        clip.ClearCurves();
        clip.frameRate = Fps;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    // Convierte las poses "de pantalla" a los ejes del guante y escribe las curvas
    static void Write(AnimationClip clip, Quaternion q, float scale, string elbowPath, string wristPath,
                      List<(float t, Pose p)> keys)
    {
        Quaternion qi = Quaternion.Inverse(q);
        Vector3 ToLocalPos(Vector3 screen) => qi * screen / scale;
        Vector3 ToLocalRot(Vector3 screenEuler) => Signed((qi * Quaternion.Euler(screenEuler) * q).eulerAngles);

        Channel(clip, keys, elbowPath, PosProps, p => ToLocalPos(p.pos));
        Channel(clip, keys, elbowPath, RotProps, p => ToLocalRot(p.rot));
        Channel(clip, keys, wristPath, PosProps, p => Vector3.zero);
        Channel(clip, keys, wristPath, RotProps, p => ToLocalRot(p.wrist));
        EditorUtility.SetDirty(clip);
    }

    static Vector3 Signed(Vector3 e) =>
        new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));

    static void Channel(AnimationClip clip, List<(float t, Pose p)> keys, string path, string[] props, System.Func<Pose, Vector3> get)
    {
        for (int i = 0; i < 3; i++)
        {
            var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.t, get(k.p)[i])).ToArray());
            for (int k = 0; k < curve.length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), props[i]), curve);
        }
    }
}
