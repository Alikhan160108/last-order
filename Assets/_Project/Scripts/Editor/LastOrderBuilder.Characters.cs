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
    public static partial class LastOrderBuilder
    {
        const string ModelsDir = Root + "/Models/Quaternius";
        const string SashaModel = ModelsDir + "/Casual_Male.fbx";
        const string MonsterModel = ModelsDir + "/Zombie_Male.fbx";
        const string GuestModel = ModelsDir + "/OldClassy_Male.fbx";
        const float SashaHeight = 1.75f;
        const float MonsterHeight = 2.3f;

        static GameObject playerPrefab, monsterPrefab, guestPrefab;

        static void CreateCharacters()
        {
            foreach (var model in new[] { SashaModel, MonsterModel, GuestModel }) ImportCharacter(model);
            var sashaController = CreateSashaController();
            var monsterController = CreateMonsterController();
            playerPrefab = CreatePlayerPrefab(sashaController);
            monsterPrefab = CreateMonsterPrefab(monsterController);
            guestPrefab = CreateGuestPrefab();
        }

        static void ImportCharacter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips) clip.loopTime = clip.name.EndsWith("|Idle") || clip.name.EndsWith("|Walk");
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static AnimationClip ModelClip(string path, string name)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && clip.name.EndsWith("|" + name)) return clip;
            throw new Exception($"В {path} нет анимации {name}");
        }

        static GameObject BuildCharacter(string path, Transform parent, float height)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            float current = 0f;
            foreach (var mesh in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                mesh.updateWhenOffscreen = true;
                current = Mathf.Max(current, mesh.bounds.size.y);
            }
            Debug.Log($"LAST ORDER: {path} высота {current}, масштаб {model.transform.localScale.y}");
            model.transform.localScale *= height / current;
            return model;
        }

        static void Recolor(GameObject model, params (string from, string to)[] colors)
        {
            foreach (var mesh in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var slots = mesh.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    foreach (var (from, to) in colors)
                        if (slots[i].name.StartsWith(from)) slots[i] = M(to);
                mesh.sharedMaterials = slots;
            }
        }

        static void RecolorHuman(GameObject model) => Recolor(model, ("Skin", "Skin"), ("Face", "MetalDark"));

        static void RecolorMonster(GameObject model) => Recolor(model, ("Skin", "MonsterSkin"), ("Clothes", "GuestCoat"),
            ("DarkClothes", "MonsterDark"), ("Pants", "MonsterDark"), ("Brain", "MonsterDark"));

        static AnimatorController CreateSashaController()
        {
            var idle = ModelClip(SashaModel, "Idle");
            var walk = ModelClip(SashaModel, "Walk");

            string path = $"{Gen}/Animations/AC_Sasha.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var sm = controller.layers[0].stateMachine;

            var loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
            SetupTree(locoTree, (idle, 0f), (walk, 2.6f), (walk, 4.6f));
            var locoChildren = locoTree.children;
            locoChildren[2].timeScale = 1.8f;
            locoTree.children = locoChildren;
            var crouch = controller.CreateBlendTreeInController("Crouch", out BlendTree crouchTree, 0);
            SetupTree(crouchTree, (idle, 0f), (walk, 1.3f));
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
            var idle = ModelClip(MonsterModel, "Idle");
            var walk = ModelClip(MonsterModel, "Walk");
            var attack = ModelClip(MonsterModel, "Punch");

            string path = $"{Gen}/Animations/AC_Monster.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            var sm = controller.layers[0].stateMachine;

            var loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            SetupTree(tree, (idle, 0f), (walk, 1.5f), (walk, 3.3f));
            var children = tree.children;
            children[2].timeScale = 2f;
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
            cam.cullingMask = ~((1 << LayerPlayerBody) | (1 << LayerCCTVOnly));
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<RetroPixelation>();

            var footsteps = Audio2D(root.transform, "Audio_Footsteps");
            var heart = Audio2D(root.transform, "Audio_Heart");
            var voice = Audio2D(root.transform, "Audio_Voice");

            var body = BuildCharacter(SashaModel, root.transform, SashaHeight);
            RecolorHuman(body);
            SetLayerRecursive(body, LayerPlayerBody);
            var animator = body.GetComponent<Animator>();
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
            Set(bodyAnim, "body", body.transform);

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
            var serveZone = root.AddComponent<SphereCollider>();
            serveZone.isTrigger = true;
            serveZone.center = new Vector3(0f, 1.2f, 0f);
            serveZone.radius = 0.9f;

            var model = BuildCharacter(MonsterModel, root.transform, MonsterHeight);
            RecolorMonster(model);
            var animator = model.GetComponent<Animator>();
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
            var root = new GameObject("RegularGuest");
            var model = BuildCharacter(GuestModel, root.transform, SashaHeight);
            RecolorHuman(model);
            var sit = ModelClip(GuestModel, "SitDown");
            sit.SampleAnimation(model, sit.length);
            Object.DestroyImmediate(model.GetComponent<Animator>());
            return SavePrefab(root, "RegularGuest");
        }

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
            surface.layerMask = 1 << 0;
            surface.BuildNavMesh();
            string path = $"{Gen}/NavMesh/NavMesh_{sceneName}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
            return surface;
        }
    }
}
