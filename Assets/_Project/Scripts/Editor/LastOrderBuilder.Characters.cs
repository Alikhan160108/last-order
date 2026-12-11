using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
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
        const float GuestHeight = 1.72f;
        const float MonsterHeight = 2.25f;

        static readonly string[] LoopClips = { "Idle", "Walk", "Walk_Carry" };

        static GameObject playerPrefab, monsterPrefab, guestPrefab, shadowPrefab;
        static GameObject actorSashaPrefab, actorArkadyPrefab, actorRegularPrefab;
        static readonly string[] ActorClips = { "Idle", "Walk", "SitDown", "StandUp", "Defeat", "Victory", "PickUp" };

        static void CreateCharacters()
        {
            foreach (var model in new[] { SashaModel, MonsterModel, GuestModel }) ImportCharacter(model);
            AssetDatabase.SaveAssets();
            foreach (var model in new[] { SashaModel, MonsterModel, GuestModel })
                AssetDatabase.ImportAsset(model, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Resources.UnloadUnusedAssets();
            ResetHumanCaches();
            var sashaController = CreateSashaController();
            var monsterController = CreateMonsterController();
            var guestController = CreateGuestController();
            foreach (var c in new[] { sashaController, monsterController, guestController }) ValidateController(c);
            playerPrefab = CreatePlayerPrefab(sashaController);
            monsterPrefab = CreateMonsterPrefab(monsterController);
            guestPrefab = CreateGuestPrefab(guestController);
            shadowPrefab = CreateShadowPrefab();
            actorSashaPrefab = CreateActorPrefab("Actor_Sasha", SashaModel, SashaHeight, Persona.Sasha, false, "Sasha");
            actorArkadyPrefab = CreateActorPrefab("Actor_Arkady", GuestModel, GuestHeight, Persona.Arkady, false, "Arkady");
            actorRegularPrefab = CreateActorPrefab("Actor_Regular", MonsterModel, 2.1f, Persona.Monster, true, "Regular");
        }

        static AnimatorController CreateActorController(string name, string model, bool monster)
        {
            var controller = NewController("AC_" + name);
            var sm = controller.layers[0].stateMachine;
            foreach (var clip in ActorClips)
            {
                var state = sm.AddState(clip);
                state.motion = RigClip(model, clip, monster);
                if (clip == "Idle") sm.defaultState = state;
            }
            return controller;
        }

        static GameObject CreateActorPrefab(string name, string model, float height, Persona persona, bool monster, string voice)
        {
            var root = new GameObject(name);
            var body = BuildHuman(persona, model, root.transform, height, monster, null, new[] { voice });
            var animator = body.GetComponent<Animator>();
            var actorController = CreateActorController(name, model, monster);
            ValidateController(actorController);
            animator.runtimeAnimatorController = actorController;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            FitSeat(root, model, monster);
            return SavePrefab(root, name);
        }

        static void ImportCharacter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.importCameras = false;
            importer.importLights = false;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
                clip.loopTime = LoopClips.Any(n => clip.name.EndsWith("|" + n));
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static bool LegacyClipId(Object clip) =>
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out string _, out long id) && id >= 110800000 && id < 110900000;

        static AnimationClip ModelClip(string path, string name)
        {
            AnimationClip found = null;
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
            {
                if (!(asset is AnimationClip clip) || !clip.name.EndsWith("|" + name)) continue;
                if (found == null || LegacyClipId(found)) found = clip;
            }
            if (found == null || LegacyClipId(found)) throw new Exception($"В {path} нет актуальной анимации {name}");
            return found;
        }

        static void ValidateController(AnimatorController controller)
        {
            foreach (var layer in controller.layers)
            foreach (var child in layer.stateMachine.states)
            {
                var motion = child.state.motion;
                if (motion is BlendTree tree)
                {
                    foreach (var c in tree.children)
                        if (c.motion == null || LegacyClipId(c.motion))
                            throw new Exception($"{controller.name}: пустой клип в {child.state.name}");
                }
                else if (motion == null || LegacyClipId(motion))
                    throw new Exception($"{controller.name}: состояние {child.state.name} без анимации");
            }
        }

        static Transform Bone(GameObject model, string name) =>
            model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static AnimatorController NewController(string name)
        {
            string path = $"{Gen}/Animations/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        static AnimatorController CreateSashaController()
        {
            var idle = RigClip(SashaModel, "Idle", false);
            var walk = RigClip(SashaModel, "Walk", false);

            var controller = NewController("AC_Sasha");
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
            var crouchChildren = crouchTree.children;
            crouchChildren[1].timeScale = 0.6f;
            crouchTree.children = crouchChildren;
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
            var idle = RigClip(MonsterModel, "Idle", true);
            var walk = RigClip(MonsterModel, "Walk", true);
            var attack = RigClip(MonsterModel, "Punch", true);
            var defeat = RigClip(MonsterModel, "Defeat", true);

            var controller = NewController("AC_Monster");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Served", AnimatorControllerParameterType.Trigger);
            var sm = controller.layers[0].stateMachine;

            var loco = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            SetupTree(tree, (idle, 0f), (walk, 1.5f), (walk, 3.3f));
            var children = tree.children;
            children[1].timeScale = 0.85f;
            children[2].timeScale = 1.9f;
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

            var served = sm.AddState("Served");
            served.motion = defeat;
            var toServed = sm.AddAnyStateTransition(served);
            toServed.AddCondition(AnimatorConditionMode.If, 0f, "Served");
            toServed.hasExitTime = false;
            toServed.duration = 0.3f;
            toServed.canTransitionToSelf = false;
            return controller;
        }

        static AnimatorController CreateGuestController()
        {
            var controller = NewController("AC_Guest");
            var sm = controller.layers[0].stateMachine;
            var sit = sm.AddState("Sit");
            sit.motion = RigClip(GuestModel, "SitDown", false);
            var stand = sm.AddState("StandUp");
            stand.motion = RigClip(GuestModel, "StandUp", false);
            var idle = sm.AddState("Idle");
            idle.motion = RigClip(GuestModel, "Idle", false);
            var toIdle = stand.AddTransition(idle);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 0.95f;
            toIdle.duration = 0.2f;
            sm.defaultState = sit;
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
            cam.farClipPlane = 40f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~((1 << LayerPlayerBody) | (1 << LayerCCTVOnly));
            cam.useOcclusionCulling = true;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            SetupQualityCamera(camData);
            camGo.AddComponent<RetroPixelation>();

            var footsteps = Audio2D(root.transform, "Audio_Footsteps");
            var heart = Audio2D(root.transform, "Audio_Heart");
            var voice = Audio2D(root.transform, "Audio_Voice");

            var body = BuildHuman(Persona.Sasha, SashaModel, root.transform, SashaHeight, false);
            SetLayerRecursive(body, LayerPlayerBody);
            var animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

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
            var feel = camGo.AddComponent<CameraFeel>();
            Set(feel, "controller", controllerComp);
            Set(feel, "health", health);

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

            var model = BuildHuman(Persona.Monster, MonsterModel, root.transform, MonsterHeight, true);
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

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

            var mutation = root.AddComponent<MonsterMutation>();
            Set(mutation, "ai", ai);
            Set(mutation, "animator", animator);
            Set(mutation, "head", Bone(model, "Head"));
            Set(mutation, "neck", Bone(model, "Neck"));
            Set(mutation, "torso", Bone(model, "Torso"));
            Set(mutation, "abdomen", Bone(model, "Abdomen"));
            Set(mutation, "upperArms", new Object[] { Bone(model, "UpperArm.L"), Bone(model, "UpperArm.R") });
            Set(mutation, "lowerArms", new Object[] { Bone(model, "LowerArm.L"), Bone(model, "LowerArm.R") });
            Set(mutation, "fists", new Object[] { Bone(model, "Fist.L"), Bone(model, "Fist.R") });

            var eyes = Group(Bone(model, "Head"), "EyeGlow");
            eyes.transform.localPosition = Vector3.zero;
            var eyeLight = eyes.AddComponent<Light>();
            eyeLight.type = LightType.Point;
            eyeLight.color = new Color(1f, 0.25f, 0.1f);
            eyeLight.intensity = 0.6f;
            eyeLight.range = 1.6f;
            eyeLight.shadows = LightShadows.None;

            SetLayerRecursive(root, LayerCCTVOnly);
            return SavePrefab(root, "Monster");
        }

        static GameObject CreateGuestPrefab(AnimatorController controller)
        {
            var root = new GameObject("RegularGuest");
            var model = BuildHuman(Persona.Arkady, GuestModel, root.transform, GuestHeight, false, null, new[] { "Regular" });
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var actor = root.AddComponent<GuestActor>();
            Set(actor, "animator", animator);
            Set(actor, "head", Bone(model, "Head"));
            FitSeat(root, GuestModel, false);
            return SavePrefab(root, "RegularGuest");
        }

        static GameObject CreateShadowPrefab()
        {
            var root = new GameObject("ShadowFigure");
            var model = BuildHuman(Persona.Monster, MonsterModel, root.transform, 2.2f, true, M("Shadow"));
            var idle = RigClip(MonsterModel, "Idle", true);
            idle.SampleAnimation(model, 0.2f);
            Object.DestroyImmediate(model.GetComponent<Animator>());
            foreach (var mesh in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                mesh.shadowCastingMode = ShadowCastingMode.Off;
            var head = Bone(model, "Head");
            if (head != null)
            {
                var neck = Bone(model, "Neck");
                if (neck != null) neck.localScale = new Vector3(0.8f, 1.7f, 0.8f);
                foreach (var arm in new[] { "UpperArm.L", "UpperArm.R", "LowerArm.L", "LowerArm.R" })
                {
                    var b = Bone(model, arm);
                    if (b != null) b.localScale = new Vector3(0.8f, 1.35f, 0.8f);
                }
            }
            return SavePrefab(root, "ShadowFigure");
        }

        static void SetupQualityCamera(UniversalAdditionalCameraData data)
        {
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
            data.renderShadows = true;
        }

        static void SecurityCam(Transform parent, int number, Vector3 position, Vector3 lookAt)
        {
            var go = Group(parent, $"SecurityCam_{number:00}", position);
            go.transform.rotation = Quaternion.LookRotation(lookAt - position);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(PropAsset("security_camera_02"), go.transform);
            model.transform.localPosition = new Vector3(0f, -0.05f, -0.3f);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            Box(go.transform, "Led", new Vector3(0.05f, 0.07f, 0.1f), new Vector3(0.025f, 0.025f, 0.025f), "LedRed", false);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 78f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = ~(1 << LayerNoCctv);
            cam.enabled = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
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
