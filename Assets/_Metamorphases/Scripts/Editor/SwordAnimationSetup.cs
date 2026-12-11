using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// (11/12) Herramienta de editor: menú  Metamorphases → Animaciones → Espada: completar clips + Animator
//
// Qué hace (sin tocar Sword_Slash1 ni Sword_Idle, que son de Jan):
//  1. Sword_Slash2  = el corte de vuelta de tu Slash1: recorre las mismas poses al revés (de su pose final a la
//                     inicial), rápido al principio y frenando al final. Si cambias Slash1, vuelve a ejecutarlo.
//  2. Sword_Slash3  = corte pesado vertical (de arriba abajo) con la muñeca con retraso, basado en el 3er corte
//                     del combo por código (Start/End Euler del Combo[2]).
//  3. Sword_Charge  = la espada pasa a horizontal (Charge Euler de SwordWeapon) y se queda ahí.
//  4. Sword_Dash    = estocada hacia delante (Thrust Distance) durante el dash y vuelta al reposo.
//  5. AC_Sword      = parámetros (Slash1-3, Dash, Charging), transiciones y nombres de estado bien puestos.
//  6. Prefab FirstPerson: SwordWeapon → Animator = el Animator de SwingPivot.
// Todos los clips se pueden retocar luego en la ventana Animation (son clips normales). Si vuelves a ejecutar la
// herramienta, se REHACEN los clips 2-4 (los retoques en ellos se pierden; Slash1 e Idle nunca se tocan).
public static class SwordAnimationSetup
{
    const string Folder = "Assets/_Metamorphases/Animations/Sword/";
    const string ControllerPath = Folder + "AC_Sword.controller";
    const string PrefabPath = "Assets/_Metamorphases/Prefabs/FirstPerson.prefab";
    const float Fps = 20f;

    static readonly string[] RotProps = { "localEulerAnglesRaw.x", "localEulerAnglesRaw.y", "localEulerAnglesRaw.z" };
    static readonly string[] PosProps = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };

    // Pose = rotación (euler) y posición locales de cada pivote
    struct Pose
    {
        public Vector3 animRot, animPos, elbowRot, elbowPos, wristRot, wristPos;
    }

    [MenuItem("Metamorphases/Animaciones/Espada: completar clips + Animator")]
    static void Run()
    {
        // El prefab no puede estar abierto en modo prefab (se guardaría encima una copia vieja)
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == PrefabPath)
        {
            EditorUtility.DisplayDialog("Metamorphases",
                "Cierra primero el prefab FirstPerson (flecha < arriba a la izquierda de la jerarquía) y vuelve a ejecutar.", "Vale");
            return;
        }

        var slash1 = Load(Folder + "Sword_Slash1.anim");
        var idle = Load(Folder + "Sword_Idle.anim");
        if (slash1 == null || idle == null)
        {
            EditorUtility.DisplayDialog("Metamorphases", "No encuentro Sword_Slash1.anim o Sword_Idle.anim en " + Folder, "Vale");
            return;
        }

        // Rutas de los pivotes (se leen de tu Slash1, así da igual cómo se llame el modelo)
        var paths = AnimationUtility.GetCurveBindings(slash1).Select(b => b.path).Distinct().ToList();
        string animPath = paths.FirstOrDefault(p => p.EndsWith("SwordAnim")) ?? "SwordAnim";
        string elbowPath = paths.FirstOrDefault(p => p.EndsWith("Elbow")) ?? "SwordAnim/Sword_Model/Elbow";
        string wristPath = paths.FirstOrDefault(p => p.EndsWith("Wrist")) ?? elbowPath + "/Wrist";

        // Valores del arma (los mismos que usaba la animación por código)
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var sword = root.GetComponentInChildren<SwordWeapon>(true);
        if (sword == null)
        {
            PrefabUtility.UnloadPrefabContents(root);
            EditorUtility.DisplayDialog("Metamorphases", "No encuentro SwordWeapon en " + PrefabPath, "Vale");
            return;
        }
        Vector3 chargeEuler = sword.chargeEuler;
        float thrust = sword.thrustDistance;
        float dashTime = sword.dashDuration;
        float d2 = sword.combo.Length > 1 ? sword.combo[1].duration : 0.35f;
        var heavy = sword.combo.Length > 2 ? sword.combo[2] : null;
        float d3 = heavy != null ? heavy.duration : 0.6f;
        Vector3 heavyStart = heavy != null ? heavy.startEuler : new Vector3(-80f, 0f, 0f);
        Vector3 heavyEnd = heavy != null ? heavy.endEuler : new Vector3(60f, 0f, 0f);

        // ---------- 1. Slash2: Slash1 al revés ----------
        var slash2 = LoadOrCreate(Folder + "Sword_Slash2.anim");
        Begin(slash2);
        float d1 = Mathf.Max(slash1.length, 0.05f);
        int frames2 = Mathf.Max(2, Mathf.RoundToInt(d2 * Fps));
        var keys2 = new List<(float, Pose)>();
        for (int i = 0; i <= frames2; i++)
        {
            float u = i / (float)frames2;
            float ease = 1f - Mathf.Pow(1f - u, 3f);          // rápido al principio, frena al final
            keys2.Add((u * d2, Sample(slash1, d1 * (1f - ease), animPath, elbowPath, wristPath)));
        }
        Write(slash2, keys2, animPath, elbowPath, wristPath);

        // ---------- 2. Slash3: corte pesado vertical ----------
        var slash3 = LoadOrCreate(Folder + "Sword_Slash3.anim");
        Begin(slash3);
        var rest = new Pose();
        Pose P(Vector3 rot, Vector3 wrist) => new Pose { animRot = rot, wristRot = wrist };
        Write(slash3, new List<(float, Pose)>
        {
            (0f,          rest),
            (d3 * 0.20f,  P(heavyStart,                                   new Vector3(-20f, 0f, 0f))), // levanta (anticipación)
            (d3 * 0.35f,  P(heavyStart * 1.08f,                           new Vector3(-28f, 0f, 0f))), // aguanta arriba
            (d3 * 0.47f,  P(Vector3.Lerp(heavyStart, heavyEnd, 0.6f),     new Vector3(5f, 0f, 0f))),   // golpe (Hit Time)
            (d3 * 0.55f,  P(heavyEnd,                                     new Vector3(22f, 0f, 0f))),  // la muñeca se pasa
            (d3 * 0.75f,  P(heavyEnd * 0.9f,                              new Vector3(10f, 0f, 0f))),
            (d3,          rest),
        }, animPath, elbowPath, wristPath);

        // ---------- 3. Charge: a horizontal y quieta ----------
        var charge = LoadOrCreate(Folder + "Sword_Charge.anim");
        Begin(charge);
        Write(charge, new List<(float, Pose)>
        {
            (0f,    rest),
            (0.1f,  P(chargeEuler * 0.6f,  new Vector3(0f, 0f, -12f))),
            (0.25f, P(chargeEuler * 1.05f, new Vector3(0f, 0f, 4f))),   // se pasa un poco
            (0.35f, P(chargeEuler,         Vector3.zero)),
        }, animPath, elbowPath, wristPath);

        // ---------- 4. Dash: estocada ----------
        var dash = LoadOrCreate(Folder + "Sword_Dash.anim");
        Begin(dash);
        Pose T(float z, Vector3 rot) { var p = P(rot, Vector3.zero); p.animPos = new Vector3(0f, 0f, z); return p; }
        Write(dash, new List<(float, Pose)>
        {
            (0f,               T(0f, chargeEuler)),
            (0.05f,            T(thrust * 1.15f, chargeEuler)),          // sale disparada
            (0.1f,             T(thrust, chargeEuler)),
            (dashTime,         T(thrust, chargeEuler)),
            (dashTime + 0.15f, rest),
        }, animPath, elbowPath, wristPath);

        // ---------- 5. Animator ----------
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        SetupController(ac, idle, slash1, slash2, slash3, charge, dash);

        // ---------- 6. Prefab: SwordWeapon → Animator ----------
        string prefabMsg;
        Animator anim = sword.swingPivot != null ? sword.swingPivot.GetComponent<Animator>() : null;
        if (anim == null && sword.swingPivot != null) anim = sword.swingPivot.gameObject.AddComponent<Animator>();
        if (anim != null)
        {
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            sword.animator = anim;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            prefabMsg = "SwordWeapon → Animator = " + anim.name;
        }
        else prefabMsg = "⚠ SwordWeapon no tiene Swing Pivot: asigna el Animator a mano";
        PrefabUtility.UnloadPrefabContents(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Metamorphases · Espada",
            "Hecho:\n• Sword_Slash2 (tu Slash1 al revés)\n• Sword_Slash3 (corte pesado)\n• Sword_Charge\n• Sword_Dash\n" +
            "• AC_Sword: parámetros y transiciones\n• " + prefabMsg +
            "\n\nSlash1 e Idle no se han tocado. Dale a Play y prueba el combo, la carga y el dash.", "Vale");
    }

    // ---------- Clips ----------

    static AnimationClip Load(string path) => AssetDatabase.LoadAssetAtPath<AnimationClip>(path);

    static AnimationClip LoadOrCreate(string path)
    {
        var clip = Load(path);
        if (clip != null) return clip;
        clip = new AnimationClip();
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void Begin(AnimationClip clip)
    {
        clip.ClearCurves();
        clip.frameRate = Fps;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    static Pose Sample(AnimationClip clip, float t, string animPath, string elbowPath, string wristPath)
    {
        return new Pose
        {
            animRot = SampleV(clip, t, animPath, RotProps), animPos = SampleV(clip, t, animPath, PosProps),
            elbowRot = SampleV(clip, t, elbowPath, RotProps), elbowPos = SampleV(clip, t, elbowPath, PosProps),
            wristRot = SampleV(clip, t, wristPath, RotProps), wristPos = SampleV(clip, t, wristPath, PosProps),
        };
    }

    static Vector3 SampleV(AnimationClip clip, float t, string path, string[] props)
    {
        var v = Vector3.zero;
        for (int i = 0; i < 3; i++)
        {
            var curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), props[i]));
            if (curve != null) v[i] = curve.Evaluate(t);
        }
        return v;
    }

    static void Write(AnimationClip clip, List<(float t, Pose p)> keys, string animPath, string elbowPath, string wristPath)
    {
        Channel(clip, keys, animPath, RotProps, p => p.animRot);
        Channel(clip, keys, animPath, PosProps, p => p.animPos);
        Channel(clip, keys, elbowPath, RotProps, p => p.elbowRot);
        Channel(clip, keys, elbowPath, PosProps, p => p.elbowPos);
        Channel(clip, keys, wristPath, RotProps, p => p.wristRot);
        Channel(clip, keys, wristPath, PosProps, p => p.wristPos);
        EditorUtility.SetDirty(clip);
    }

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

    // ---------- Animator ----------

    static void SetupController(AnimatorController ac, AnimationClip idle, AnimationClip s1, AnimationClip s2,
                                AnimationClip s3, AnimationClip charge, AnimationClip dash)
    {
        foreach (var p in ac.parameters.ToArray()) ac.RemoveParameter(p);
        foreach (var n in new[] { "Slash1", "Slash2", "Slash3", "Dash" })
            ac.AddParameter(n, AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Charging", AnimatorControllerParameterType.Bool);

        var sm = ac.layers[0].stateMachine;
        foreach (var t in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(t);
        foreach (var cs in sm.states)
            foreach (var t in cs.state.transitions.ToArray()) cs.state.RemoveTransition(t);

        AnimatorState State(AnimationClip clip, string name, Vector3 pos)
        {
            var s = sm.states.Select(c => c.state).FirstOrDefault(st => st.motion == clip);
            if (s == null) s = sm.AddState(name, pos);
            s.name = name;
            s.motion = clip;
            s.writeDefaultValues = true;
            return s;
        }

        var sIdle = State(idle, "Sword_Idle", new Vector3(300, 0, 0));
        var sS1 = State(s1, "Sword_Slash1", new Vector3(600, -120, 0));
        var sS2 = State(s2, "Sword_Slash2", new Vector3(600, -40, 0));
        var sS3 = State(s3, "Sword_Slash3", new Vector3(600, 40, 0));
        var sCh = State(charge, "Sword_Charge", new Vector3(300, 140, 0));
        var sDa = State(dash, "Sword_Dash", new Vector3(600, 160, 0));
        sm.defaultState = sIdle;

        void Any(AnimatorState to, string trigger)
        {
            var t = sm.AddAnyStateTransition(to);
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            t.hasExitTime = false;
            t.duration = 0.04f;
            t.canTransitionToSelf = false;
        }
        void Back(AnimatorState from, float duration)
        {
            var t = from.AddTransition(sIdle);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = duration;
        }

        Any(sS1, "Slash1"); Any(sS2, "Slash2"); Any(sS3, "Slash3"); Any(sDa, "Dash");
        Back(sS1, 0.08f); Back(sS2, 0.08f); Back(sS3, 0.08f); Back(sDa, 0.05f);

        var toCharge = sIdle.AddTransition(sCh);
        toCharge.AddCondition(AnimatorConditionMode.If, 0f, "Charging");
        toCharge.hasExitTime = false; toCharge.duration = 0.05f;

        var cancel = sCh.AddTransition(sIdle);
        cancel.AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");
        cancel.hasExitTime = false; cancel.duration = 0.1f;

        EditorUtility.SetDirty(ac);
    }
}
