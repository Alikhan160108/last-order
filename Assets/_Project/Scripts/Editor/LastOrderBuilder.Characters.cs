using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LastOrder.EditorTools
{
    /// <summary>
    /// Временные персонажи из примитивов (Саша и Завсегдатай) + их анимации и Animator Controller.
    /// Это ЗАГЛУШКИ: по ТЗ модель и анимации на всё тело нужно сделать самому (Blender/Mixamo),
    /// затем заменить объект Model в префабе и клипы в контроллере. Параметры контроллера
    /// (Speed, Crouch, Attack) менять не нужно — скрипты работают с любой моделью.
    /// </summary>
    public static partial class LastOrderBuilder
    {
        // Пути частей тела относительно объекта с Animator
        const string Hips = "Hips";
        const string Spine = "Hips/Spine";
        const string Head = "Hips/Spine/Head";
        const string ArmL = "Hips/Spine/Arm_L";
        const string ArmR = "Hips/Spine/Arm_R";
        const string LegL = "Hips/Leg_L";
        const string LegR = "Hips/Leg_R";
        static readonly string[] RotatedParts = { Spine, Head, ArmL, ArmR, LegL, LegR };

        struct RigSpec
        {
            public float hip, leg, legW, torso, torsoW, torsoD, arm, armW, head;
            public string legMat, torsoMat, armMat, headMat;
        }

        static readonly RigSpec SashaSpec = new RigSpec
        {
            hip = 0.9f, leg = 0.88f, legW = 0.16f, torso = 0.6f, torsoW = 0.42f, torsoD = 0.24f,
            arm = 0.64f, armW = 0.12f, head = 0.24f,
            legMat = "Pants", torsoMat = "Shirt", armMat = "Shirt", headMat = "Skin"
        };

        static readonly RigSpec MonsterSpec = new RigSpec
        {
            hip = 1.05f, leg = 1.05f, legW = 0.18f, torso = 0.78f, torsoW = 0.5f, torsoD = 0.3f,
            arm = 1.05f, armW = 0.13f, head = 0.26f,
            legMat = "MonsterDark", torsoMat = "GuestCoat", armMat = "MonsterSkin", headMat = "MonsterSkin"
        };

        static GameObject playerPrefab, monsterPrefab, guestPrefab;

        static void CreateCharacters()
        {
            var sashaController = CreateSashaController();
            var monsterController = CreateMonsterController();
            playerPrefab = CreatePlayerPrefab(sashaController);
            monsterPrefab = CreateMonsterPrefab(monsterController);
            guestPrefab = CreateGuestPrefab();
        }

        // ------------------------------------------------------------------ модель из примитивов

        static GameObject BuildRig(string name, RigSpec s, Transform parent)
        {
            var model = Group(parent, name);
            var hips = Group(model.transform, "Hips", new Vector3(0f, s.hip, 0f));
            var spine = Group(hips.transform, "Spine");
            Prim(PrimitiveType.Cube, spine.transform, "TorsoMesh", new Vector3(0f, s.torso / 2f, 0f),
                new Vector3(s.torsoW, s.torso, s.torsoD), M(s.torsoMat), false);
            var head = Group(spine.transform, "Head", new Vector3(0f, s.torso, 0f));
            Prim(PrimitiveType.Cube, head.transform, "HeadMesh", new Vector3(0f, s.head * 0.6f, 0f),
                Vector3.one * s.head, M(s.headMat), false);

            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "_L" : "_R";
                var arm = Group(spine.transform, "Arm" + suffix, new Vector3(side * (s.torsoW / 2f + s.armW / 2f), s.torso * 0.92f, 0f));
                Prim(PrimitiveType.Capsule, arm.transform, "ArmMesh", new Vector3(0f, -s.arm / 2f, 0f),
                    new Vector3(s.armW, s.arm / 2f, s.armW), M(s.armMat), false);
                var leg = Group(hips.transform, "Leg" + suffix, new Vector3(side * s.torsoW * 0.25f, 0f, 0f));
                Prim(PrimitiveType.Capsule, leg.transform, "LegMesh", new Vector3(0f, -s.leg / 2f, 0f),
                    new Vector3(s.legW, s.leg / 2f, s.legW), M(s.legMat), false);
            }
            return model;
        }

        static GameObject BuildSasha(Transform parent)
        {
            var model = BuildRig("Model", SashaSpec, parent);
            var spine = model.transform.Find("Hips/Spine");
            var head = model.transform.Find("Hips/Spine/Head");
            var s = SashaSpec;
            Prim(PrimitiveType.Cube, spine, "Apron", new Vector3(0f, s.torso * 0.4f, s.torsoD / 2f + 0.01f),
                new Vector3(s.torsoW * 0.85f, s.torso * 0.9f, 0.02f), M("Apron"), false);
            Prim(PrimitiveType.Cube, head, "Hair", new Vector3(0f, s.head * 1.05f, -0.02f),
                new Vector3(s.head * 1.08f, s.head * 0.25f, s.head * 1.1f), M("Hair"), false);
            return model;
        }

        static GameObject BuildMonster(Transform parent, bool transformed)
        {
            var s = MonsterSpec;
            if (!transformed) { s.armMat = "GuestCoat"; s.headMat = "Skin"; s.arm = 0.68f; }
            var model = BuildRig("Model", s, parent);
            var head = model.transform.Find("Hips/Spine/Head");
            if (transformed)
            {
                // Слепой: вместо глаз тёмная повязка, рот разорван.
                Prim(PrimitiveType.Cube, head, "Blindfold", new Vector3(0f, s.head * 0.72f, s.head / 2f),
                    new Vector3(s.head * 1.05f, s.head * 0.22f, 0.03f), M("MonsterDark"), false);
                Prim(PrimitiveType.Cube, head, "Mouth", new Vector3(0f, s.head * 0.32f, s.head / 2f),
                    new Vector3(s.head * 0.6f, s.head * 0.18f, 0.03f), M("MonsterDark"), false);
                foreach (string arm in new[] { "Hips/Spine/Arm_L", "Hips/Spine/Arm_R" })
                {
                    var a = model.transform.Find(arm);
                    for (int i = -1; i <= 1; i++)
                        Prim(PrimitiveType.Cube, a, "Claw", new Vector3(i * 0.035f, -s.arm - 0.06f, 0.02f),
                            new Vector3(0.02f, 0.14f, 0.02f), M("MonsterDark"), false);
                }
            }
            return model;
        }

        // ------------------------------------------------------------------ анимации

        /// <summary>Поза в момент phase (0..1): углы Эйлера частей тела и высота таза.</summary>
        delegate void PoseFunction(float phase, Dictionary<string, Vector3> rotations, ref float hipY);

        static AnimationClip MakeClip(string name, float length, bool loop, float restHip, PoseFunction pose, int keys = 16)
        {
            var clip = new AnimationClip { name = name, frameRate = 30 };
            var rotCurves = new Dictionary<string, AnimationCurve[]>();
            foreach (var part in RotatedParts)
                rotCurves[part] = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var hipCurve = new AnimationCurve();
            var rotations = new Dictionary<string, Vector3>();

            for (int k = 0; k <= keys; k++)
            {
                float phase = k / (float)keys;
                float time = phase * length;
                rotations.Clear();
                float hipY = restHip;
                pose(phase, rotations, ref hipY);

                foreach (var part in RotatedParts)
                {
                    rotations.TryGetValue(part, out Vector3 euler);
                    Quaternion q = Quaternion.Euler(euler);
                    var c = rotCurves[part];
                    c[0].AddKey(time, q.x);
                    c[1].AddKey(time, q.y);
                    c[2].AddKey(time, q.z);
                    c[3].AddKey(time, q.w);
                }
                hipCurve.AddKey(time, hipY);
            }

            string[] components = { "x", "y", "z", "w" };
            foreach (var part in RotatedParts)
                for (int i = 0; i < 4; i++)
                    AnimationUtility.SetEditorCurve(clip,
                        EditorCurveBinding.FloatCurve(part, typeof(Transform), "m_LocalRotation." + components[i]),
                        rotCurves[part][i]);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(Hips, typeof(Transform), "m_LocalPosition.y"), hipCurve);
            clip.EnsureQuaternionContinuity();

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = $"{Gen}/Animations/{name}.anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static float Sin(float p) => Mathf.Sin(p * Mathf.PI * 2f);
        static float Cos(float p) => Mathf.Cos(p * Mathf.PI * 2f);

        // Знаки: поворот ноги/руки по X с минусом — вперёд; позвоночник по X с плюсом — наклон вперёд.

        static AnimatorController CreateSashaController()
        {
            float hip = SashaSpec.hip;
            var idle = MakeClip("Sasha_Idle", 3f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[Spine] = new Vector3(2f + 1.5f * Sin(p), 0f, 0f);
                r[Head] = new Vector3(-2f * Sin(p), 0f, 0f);
                r[ArmL] = new Vector3(0f, 0f, -5f + Sin(p));
                r[ArmR] = new Vector3(0f, 0f, 5f - Sin(p));
                y = hip + 0.005f * Sin(p);
            });
            var walk = MakeClip("Sasha_Walk", 1f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[LegL] = new Vector3(-28f * Sin(p), 0f, 0f);
                r[LegR] = new Vector3(28f * Sin(p), 0f, 0f);
                r[ArmL] = new Vector3(22f * Sin(p), 0f, -5f);
                r[ArmR] = new Vector3(-22f * Sin(p), 0f, 5f);
                r[Spine] = new Vector3(4f, 4f * Sin(p), 0f);
                r[Head] = new Vector3(-3f, -4f * Sin(p), 0f);
                y = hip - 0.04f + 0.04f * Mathf.Abs(Cos(p));
            });
            var run = MakeClip("Sasha_Run", 0.62f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[LegL] = new Vector3(-45f * Sin(p), 0f, 0f);
                r[LegR] = new Vector3(45f * Sin(p), 0f, 0f);
                r[ArmL] = new Vector3(-15f + 40f * Sin(p), 0f, -8f);
                r[ArmR] = new Vector3(-15f - 40f * Sin(p), 0f, 8f);
                r[Spine] = new Vector3(14f, 6f * Sin(p), 0f);
                r[Head] = new Vector3(-8f, 0f, 0f);
                y = hip - 0.07f + 0.07f * Mathf.Abs(Cos(p));
            });
            var crouchIdle = MakeClip("Sasha_CrouchIdle", 2f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[LegL] = new Vector3(-75f, 0f, -4f);
                r[LegR] = new Vector3(-75f, 0f, 4f);
                r[Spine] = new Vector3(30f + 2f * Sin(p), 0f, 0f);
                r[Head] = new Vector3(-20f, 0f, 0f);
                r[ArmL] = new Vector3(-35f, 0f, -6f);
                r[ArmR] = new Vector3(-35f, 0f, 6f);
                y = hip * 0.6f + 0.005f * Sin(p);
            });
            var crouchWalk = MakeClip("Sasha_CrouchWalk", 1.2f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[LegL] = new Vector3(-60f - 20f * Sin(p), 0f, -4f);
                r[LegR] = new Vector3(-60f + 20f * Sin(p), 0f, 4f);
                r[Spine] = new Vector3(30f, 5f * Sin(p), 0f);
                r[Head] = new Vector3(-20f, 0f, 0f);
                r[ArmL] = new Vector3(-30f + 10f * Sin(p), 0f, -6f);
                r[ArmR] = new Vector3(-30f - 10f * Sin(p), 0f, 6f);
                y = hip * 0.6f + 0.02f * Mathf.Abs(Cos(p));
            });

            string path = $"{Gen}/Animations/AC_Sasha.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var sm = controller.layers[0].stateMachine;

            var loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
            SetupTree(locoTree, (idle, 0f), (walk, 2.6f), (run, 4.6f));
            var crouch = controller.CreateBlendTreeInController("Crouch", out BlendTree crouchTree, 0);
            SetupTree(crouchTree, (crouchIdle, 0f), (crouchWalk, 1.3f));
            sm.defaultState = loco;

            var toCrouch = loco.AddTransition(crouch);
            toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            toCrouch.hasExitTime = false;
            toCrouch.duration = 0.15f;
            var toStand = crouch.AddTransition(loco);
            toStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            toStand.hasExitTime = false;
            toStand.duration = 0.15f;
            return controller;
        }

        static AnimatorController CreateMonsterController()
        {
            float hip = MonsterSpec.hip;
            var idle = MakeClip("Monster_Idle", 2.4f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[Spine] = new Vector3(30f + 3f * Sin(p), 0f, 3f * Sin(p));
                r[Head] = new Vector3(-10f + 4f * Sin(p * 2f), 10f * Sin(p), 0f);
                r[ArmL] = new Vector3(-15f + 5f * Sin(p), 0f, -8f);
                r[ArmR] = new Vector3(-15f + 5f * Sin(p + 0.3f), 0f, 8f);
                r[LegL] = new Vector3(-8f, 0f, -3f);
                r[LegR] = new Vector3(-8f, 0f, 3f);
                y = hip - 0.05f;
            });
            var walk = MakeClip("Monster_Walk", 1.5f, true, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                r[LegL] = new Vector3(-22f * Sin(p) - 5f, 0f, -3f);
                r[LegR] = new Vector3(22f * Sin(p) - 5f, 0f, 3f);
                r[Spine] = new Vector3(32f, 0f, 6f * Sin(p));
                r[Head] = new Vector3(-12f, 0f, -6f * Sin(p));
                r[ArmL] = new Vector3(-20f + 12f * Sin(p), 0f, -10f);
                r[ArmR] = new Vector3(-20f - 12f * Sin(p), 0f, 10f);
                y = hip - 0.08f + 0.04f * Mathf.Abs(Cos(p));
            });
            var attack = MakeClip("Monster_Attack", 0.9f, false, hip, (float p, Dictionary<string, Vector3> r, ref float y) =>
            {
                float arms, spine;
                if (p < 0.35f) { float t = Mathf.SmoothStep(0f, 1f, p / 0.35f); arms = Mathf.Lerp(-20f, -170f, t); spine = Mathf.Lerp(30f, 5f, t); }
                else if (p < 0.5f) { float t = (p - 0.35f) / 0.15f; arms = Mathf.Lerp(-170f, -30f, t); spine = Mathf.Lerp(5f, 55f, t); }
                else { float t = Mathf.SmoothStep(0f, 1f, (p - 0.5f) / 0.5f); arms = Mathf.Lerp(-30f, -20f, t); spine = Mathf.Lerp(55f, 30f, t); }
                r[Spine] = new Vector3(spine, 0f, 0f);
                r[Head] = new Vector3(-spine * 0.3f, 0f, 0f);
                r[ArmL] = new Vector3(arms, 0f, -10f);
                r[ArmR] = new Vector3(arms, 0f, 10f);
                r[LegL] = new Vector3(-15f, 0f, -4f);
                r[LegR] = new Vector3(10f, 0f, 4f);
                y = hip - 0.1f;
            }, 24);

            string path = $"{Gen}/Animations/AC_Monster.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            var sm = controller.layers[0].stateMachine;

            var loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            SetupTree(tree, (idle, 0f), (walk, 1.5f), (walk, 3.3f));
            var children = tree.children;
            children[2].timeScale = 2f; // погоня = та же ходьба, но вдвое быстрее
            tree.children = children;
            sm.defaultState = loco;

            var attackState = sm.AddState("Attack");
            attackState.motion = attack;
            var toAttack = sm.AddAnyStateTransition(attackState);
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            toAttack.hasExitTime = false;
            toAttack.duration = 0.08f;
            toAttack.canTransitionToSelf = false;
            var back = attackState.AddTransition(loco);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.15f;
            return controller;
        }

        static void SetupTree(BlendTree tree, params (AnimationClip clip, float threshold)[] motions)
        {
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            foreach (var (clip, threshold) in motions) tree.AddChild(clip, threshold);
        }

        // ------------------------------------------------------------------ префабы

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = $"{Gen}/Prefabs/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject CreatePlayerPrefab(AnimatorController controller)
        {
            var root = new GameObject("Player");
            root.layer = LayerPlayer;
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f;

            var pivot = Group(root.transform, "CameraPivot", new Vector3(0f, 1.63f, 0f));
            var camGo = Group(pivot.transform, "PlayerCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~((1 << LayerPlayerBody) | (1 << LayerCCTVOnly)); // ни себя, ни монстра глазами не видно
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<RetroPixelation>();

            var footsteps = Audio2D(root.transform, "Audio_Footsteps");
            var heart = Audio2D(root.transform, "Audio_Heart");
            var voice = Audio2D(root.transform, "Audio_Voice");

            var body = BuildSasha(root.transform);
            SetLayerRecursive(body, LayerPlayerBody);
            var animator = body.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var controllerComp = root.AddComponent<PlayerController>();
            Set(controllerComp, "cameraPivot", pivot.transform);
            Set(controllerComp, "footstepSource", footsteps);
            var health = root.AddComponent<PlayerHealth>();
            Set(health, "voiceSource", voice);
            var caffeine = root.AddComponent<CaffeineSystem>();
            Set(caffeine, "mouthSource", voice);
            var heartbeat = root.AddComponent<Heartbeat>();
            Set(heartbeat, "source", heart);
            var interactor = root.AddComponent<PlayerInteractor>();
            Set(interactor, "playerCamera", cam);
            Set(interactor, "mask", (LayerMask)((1 << 0) | (1 << LayerCCTVOnly) | (1 << LayerPickup)));
            var bodyAnim = root.AddComponent<PlayerBodyAnimator>();
            Set(bodyAnim, "animator", animator);
            Set(bodyAnim, "controller", controllerComp);

            return SavePrefab(root, "Player");
        }

        static GameObject CreateMonsterPrefab(AnimatorController controller)
        {
            var root = new GameObject("Monster_Zavsegdatay");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 2.2f;
            agent.speed = 1.5f;
            agent.angularSpeed = 240f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.3f;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1.1f, 0f);
            capsule.height = 2.2f;
            capsule.radius = 0.35f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var serveZone = root.AddComponent<SphereCollider>(); // широкая зона, чтобы «подать» невидимому монстру
            serveZone.isTrigger = true;
            serveZone.center = new Vector3(0f, 1.2f, 0f);
            serveZone.radius = 0.9f;

            var model = BuildMonster(root.transform, true);
            var animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var steps = Audio3D(root.transform, "Audio_Steps", 22f, 1.5f);
            var voice = Audio3D(root.transform, "Audio_Voice", 25f, 2f);
            var breath = Audio3D(root.transform, "Audio_Breath", 8f, 0.5f);

            var anim = root.AddComponent<MonsterAnimator>();
            Set(anim, "animator", animator);
            Set(anim, "agent", agent);
            var audio = root.AddComponent<MonsterAudio>();
            Set(audio, "agent", agent);
            Set(audio, "stepSource", steps);
            Set(audio, "voiceSource", voice);
            Set(audio, "breathSource", breath);
            var ai = root.AddComponent<MonsterAI>();
            Set(ai, "anim", anim);
            Set(ai, "voice", audio);
            root.AddComponent<ServeTarget>();

            SetLayerRecursive(root, LayerCCTVOnly);
            return SavePrefab(root, "Monster");
        }

        static GameObject CreateGuestPrefab()
        {
            // Завсегдатай до превращения: сидит за столиком, обычный человек.
            var root = new GameObject("RegularGuest");
            var model = BuildMonster(root.transform, false);
            var t = model.transform;
            t.Find("Hips").localPosition = new Vector3(0f, 0.5f, 0f);
            t.Find("Hips/Spine").localRotation = Quaternion.Euler(12f, 0f, 0f);
            t.Find("Hips/Spine/Head").localRotation = Quaternion.Euler(20f, 0f, 0f);
            t.Find("Hips/Spine/Arm_L").localRotation = Quaternion.Euler(-60f, 0f, 10f);
            t.Find("Hips/Spine/Arm_R").localRotation = Quaternion.Euler(-60f, 0f, -10f);
            t.Find("Hips/Leg_L").localRotation = Quaternion.Euler(-90f, 0f, 0f);
            t.Find("Hips/Leg_R").localRotation = Quaternion.Euler(-90f, 0f, 0f);
            return SavePrefab(root, "RegularGuest");
        }

        /// <summary>Камера наблюдения: корпус, красный диод и Camera, которая включается только с планшета.</summary>
        static void SecurityCam(Transform parent, int number, Vector3 position, Vector3 lookAt)
        {
            var go = Group(parent, $"SecurityCam_{number:00}", position);
            go.transform.rotation = Quaternion.LookRotation(lookAt - position);
            Box(go.transform, "Body", new Vector3(0f, 0f, -0.15f), new Vector3(0.14f, 0.12f, 0.24f), "MetalDark", false);
            Box(go.transform, "Led", new Vector3(0.05f, 0.07f, -0.05f), new Vector3(0.025f, 0.025f, 0.025f), "LedRed", false);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 78f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~0;
            cam.enabled = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            var sc = go.AddComponent<SecurityCamera>();
            Set(sc, "number", number);
            Set(sc, "cctvCamera", cam);
        }

        static NavMeshSurface BakeNavMesh(Transform parent, string sceneName)
        {
            var go = Group(parent, "NavMesh");
            var surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << 0; // только Default: ни игрок, ни монстр, ни предметы не мешают
            surface.BuildNavMesh();
            string path = $"{Gen}/NavMesh/NavMesh_{sceneName}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
            return surface;
        }
    }
}
