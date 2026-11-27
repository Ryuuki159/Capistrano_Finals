using System;
using System.IO;
using System.Linq;
using Capistrano;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Capistrano.EditorTools
{
    /// <summary>
    /// One-click project setup (Phase 0/9 of plans.md). Run: menu Capistrano â†’ Build Project (One-Click).
    /// v2: per-phase error isolation (every phase logs and continues), the player camera is created
    /// EARLY, and GameScene is ALWAYS saved (even after partial failures) so Play mode never lacks a camera.
    /// v2: Player body and Sword/Bow/Arrow visuals come from the Standout7 LOWPO_Mercenary pack.
    /// </summary>
    public static class ProjectBootstrap
    {
        const string ScenePath = "Assets/Scenes/GameScene.unity"; // back to GameScene (user request: everything works there)
        const string GenBase = "Assets/CurrentAssets/Generated";
        const string GenPrefabDir = GenBase + "/Prefabs";
        const string GenMatDir = GenBase + "/Materials";
        const string GenAnimDir = GenBase + "/Animators";
        const string GenIconDir = GenBase + "/Resources/Icons"; // runtime UI loads icons via Resources

        const string SkeletonPrefabPath = "Assets/CurrentAssets/Skeleton/Prefabs/Skeleton_110.prefab";
        const string CrosbowFbxPath = "Assets/CurrentAssets/CROSBOW balista.fbx";
        const string CoinPrefabPath = "Assets/CurrentAssets/Coin_Gold_Base.prefab";
        const string QuestionPrefabPath = "Assets/CurrentAssets/Question_Up.prefab";
        const string PotionPrefabPath = "Assets/CurrentAssets/HandlePotion.024.prefab";
        const string EnemyTilePath = "Assets/CurrentAssets/Enemy_Tile.prefab";
        const string WeaponTilePath = "Assets/CurrentAssets/Weapon_Tile.prefab";
        const string DeBuffTilePath = "Assets/CurrentAssets/De_Buff_Tile.prefab";
        const string CoinTilePath = "Assets/CurrentAssets/Coin_Tile.prefab";
        const string HPTilePath = "Assets/CurrentAssets/HP_Tile.prefab";   // user-added white tile (created if missing)
        const string PlayerTilePath = "Assets/CurrentAssets/Player_Tile.prefab"; // user-added white tile
        const string InputAssetPath = "Assets/InputSystem_Actions.inputactions";

        // Standout7 / LOWPO_Mercenary (user directive: use for Player and its weapons)
        const string MercPlayerPath = "Assets/CurrentAssets/Standout7/LOWPO_Mercenary/Prefabs/Characters/Mercenary_Swordsman.prefab";
        const string MercSwordPath = "Assets/CurrentAssets/Standout7/LOWPO_Mercenary/Prefabs/Weapons/Mercenary_Long_Sword.prefab";
        const string MercBowPath = "Assets/CurrentAssets/Standout7/LOWPO_Mercenary/Prefabs/Weapons/Mercenary_Bow.prefab";
        const string MercArrowPath = "Assets/CurrentAssets/Standout7/LOWPO_Mercenary/Prefabs/Weapons/Mercenary_Arrow.prefab";

        const string ArrowPrefabPath = GenPrefabDir + "/Arrow.prefab";
        const string PotionProjectilePrefabPath = GenPrefabDir + "/PotionProjectile.prefab";
        const string SwordPickupPrefabPath = GenPrefabDir + "/SwordPickup.prefab";
        const string BowPickupPrefabPath = GenPrefabDir + "/BowPickup.prefab";
        const string BallistaPrefabPath = GenPrefabDir + "/Ballista.prefab";
        const string HeldSwordPrefabPath = GenPrefabDir + "/HeldSword.prefab";
        const string HeldBowPrefabPath = GenPrefabDir + "/HeldBow.prefab";
        const string HeldPotionPrefabPath = GenPrefabDir + "/HeldPotion.prefab";
        const string SkeletonControllerPath = GenAnimDir + "/SkeletonAI.controller";

        static int phaseFailures;

        struct IconSet
        {
            public Sprite Sword, Bow, Potion;
        }

        static IconSet capturedIcons;

        [MenuItem("Capistrano/Build Project (One-Click)")]
        public static void BuildProjectOneClick()
        {
            phaseFailures = 0;
            Debug.Log("[Capistrano] ===== Build Project (One-Click) started =====");

            Materials mats = default;
            Phase("Tags", EnsureTags);
            Phase("Input Action (SlotSelect 1/2/3)", AddSlotSelectAction);
            Phase("Materials", () => mats = CreateMaterials());
            Phase("Skeleton Animator Controller", CreateSkeletonController);
            Phase("Wire Skeleton Prefab", WireSkeletonPrefab);
            Phase("Generated Prefabs (Ballista/Arrow/Pickups/Held)", () => CreateGeneratedPrefabs(mats));
            Phase("Item Icons (rendered from models)", () => capturedIcons = CaptureAllIcons());
            Phase("Wire Pickup Prefabs (Coin/Question/Potion)", WirePickupPrefabs);
            Phase("Wire Tile Prefabs", WireTiles);
            Phase("GameScene", () => BuildGameScene(mats));

            if (phaseFailures == 0)
                Debug.Log("[Capistrano] âœ… ALL PHASES OK â€” scene ready. Open GameScene and press Play.");
            else
                Debug.LogWarning($"[Capistrano] âš  Build finished with {phaseFailures} failed phase(s) â€” see logs above. A playable scene was still saved with a camera.");
        }

        static void Phase(string name, Action work)
        {
            try
            {
                Debug.Log($"[Capistrano] â–¶ Phase: {name} ...");
                work?.Invoke();
                Debug.Log($"[Capistrano] âœ” Phase done: {name}");
            }
            catch (Exception e)
            {
                phaseFailures++;
                Debug.LogError($"[Capistrano] âœ– Phase FAILED: {name}\n{e}");
            }
        }

        // ---------------------------------------------------------------- folders

        static void EnsureFolders()
        {
            EnsureFolder("Assets/CurrentAssets");
            EnsureFolder(GenBase);
            EnsureFolder(GenPrefabDir);
            EnsureFolder(GenMatDir);
            EnsureFolder(GenAnimDir);
            EnsureFolder(GenIconDir);
        }

        static void EnsureFolder(string path)
        {
            string parent = PathGetParent(path);
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, PathGetFileName(path));
        }

        static string PathGetParent(string path)
        {
            int i = path.LastIndexOf('/');
            return i > 0 ? path.Substring(0, i) : "Assets";
        }

        static string PathGetFileName(string path)
        {
            int i = path.LastIndexOf('/');
            return i >= 0 ? path.Substring(i + 1) : path;
        }

        // ---------------------------------------------------------------- tags

        static void EnsureTags()
        {
            EnsureFolders();
            foreach (string tag in new[] { "Player", "Enemy", "Healthbar", "Pickup", "Tile", "Projectile", "Exit" })
            {
                SerializedObject tagManager = new SerializedObject(
                    AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                SerializedProperty tags = tagManager.FindProperty("tags");
                bool exists = false;
                for (int i = 0; i < tags.arraySize; i++)
                    if (tags.GetArrayElementAtIndex(i).stringValue == tag) { exists = true; break; }
                if (!exists)
                {
                    tags.InsertArrayElementAtIndex(tags.arraySize);
                    tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
                    tagManager.ApplyModifiedProperties();
                }
            }
        }

        // ---------------------------------------------------------------- input

        static void AddSlotSelectAction()
        {
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            if (asset == null) { Debug.LogError("Input asset missing: " + InputAssetPath); return; }

            InputActionMap map = asset.FindActionMap("Player", false);
            if (map == null) { Debug.LogError("Player map missing in input asset"); return; }
            if (map.FindAction("SlotSelect", false) != null) return;

            InputAction action = map.AddAction("SlotSelect", InputActionType.Button);
            action.AddBinding("<Keyboard>/1");
            action.AddBinding("<Keyboard>/2");
            action.AddBinding("<Keyboard>/3");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Capistrano] Added SlotSelect action (keys 1/2/3).");
        }

        // ---------------------------------------------------------------- materials

        struct Materials
        {
            public Material Wall, Floor, Red, EmptyGray, Arrow, DoorLocked, DoorUnlocked, Body;
        }

        static Materials CreateMaterials()
        {
            EnsureFolders();
            Materials m;
            m.Wall = GetOrCreateMaterial("M_Wall_Built", new Color(0.72f, 0.70f, 0.74f));
            m.Floor = GetOrCreateMaterial("M_Floor_Built", new Color(0.34f, 0.33f, 0.36f));
            m.Red = GetOrCreateMaterial("M_HealthRed", new Color(0.85f, 0.12f, 0.12f));
            m.EmptyGray = GetOrCreateMaterial("M_HealthEmpty", new Color(0.85f, 0.85f, 0.88f));
            m.Arrow = GetOrCreateMaterial("M_Arrow", new Color(0.55f, 0.42f, 0.25f));
            m.DoorLocked = GetOrCreateMaterial("M_DoorLocked", new Color(0.75f, 0.2f, 0.2f));
            m.DoorUnlocked = GetOrCreateMaterial("M_DoorUnlocked", new Color(0.2f, 0.8f, 0.35f));
            m.Body = GetOrCreateMaterial("M_PlayerBody", new Color(0.6f, 0.66f, 0.72f));
            return m;
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{GenMatDir}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else mat.color = color;
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        // ---------------------------------------------------------------- skeleton animator

        static void CreateSkeletonController()
        {
            EnsureFolders();

            // REBUILD IN PLACE — never delete + recreate the controller: that churn broke the
            // prefab reference and left every skeleton T-posing with no motions (user report).
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(SkeletonControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(SkeletonControllerPath);

            if (!controller.parameters.Any(p => p.name == "MoveSpeed"))
                controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            if (!controller.parameters.Any(p => p.name == "Attack"))
                controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            if (!controller.parameters.Any(p => p.name == "Hurt"))
                controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            if (!controller.parameters.Any(p => p.name == "Die"))
                controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // clear previous content before re-adding
            for (int i = sm.anyStateTransitions.Length - 1; i >= 0; i--)
                sm.RemoveAnyStateTransition(sm.anyStateTransitions[i]);
            for (int i = sm.states.Length - 1; i >= 0; i--)
                sm.RemoveState(sm.states[i].state);

            // STATES ONLY — SkeletonAI drives everything via Animator.Play(stateName).
            // Float/trigger transitions auto-fired (MoveSpeed was never set anymore) and
            // instantly yanked the skeleton out of Walk back to Idle = "no walking animation".
            AnimatorState idle = AddClipState(sm, "Idle", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_idle.fbx", "idle");
            AnimatorState walk = AddClipState(sm, "Walk", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_walk_forward.fbx", "walk");
            AnimatorState run = AddClipState(sm, "Run", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_run_forward.fbx", "run");
            AnimatorState attack = AddClipState(sm, "Attack", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_stab.fbx", "stab");
            AnimatorState hurt = AddClipState(sm, "Hurt", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_take_damage.fbx", "take_damage");
            AnimatorState die = AddClipState(sm, "Die", "Assets/CurrentAssets/Skeleton/Art/Animations/Skeleton_death.fbx", "death");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        static AnimatorState AddClipState(AnimatorStateMachine sm, string stateName, string fbxPath, string clipHint)
        {
            AnimationClip clip = FindClip(fbxPath, clipHint);
            AnimatorState state = sm.AddState(stateName);
            state.motion = clip;
            return state;
        }

        static AnimationClip FindClip(string fbxPath, string hint)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__"))
                .ToArray();
            AnimationClip match = clips.FirstOrDefault(c => c.name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0);
            return match != null ? match : clips.FirstOrDefault();
        }

        // (LinkFloatTransition / AddAnyStateTrigger removed — the controller now holds states
        // ONLY; SkeletonAI drives playback directly via Animator.Play(stateName).)

        // ---------------------------------------------------------------- wire skeleton

        static void WireSkeletonPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(SkeletonPrefabPath);
            try
            {
                EnsureComponent<NavMeshAgent>(root, agent =>
                {
                    agent.speed = 3.2f;
                    agent.acceleration = 8f;
                    agent.angularSpeed = 240f;
                    agent.stoppingDistance = 0.4f;
                    agent.radius = 0.4f;
                    agent.height = 1.8f;
                    agent.autoBraking = false;
                });
                EnsureComponent<EnemyHealth>(root, _ => { });
                EnsureComponent<EnemyTargeting>(root, _ => { });
                EnsureComponent<SkeletonAI>(root, _ => { });

                CapsuleCollider col = root.GetComponent<CapsuleCollider>();
                if (col == null) col = root.AddComponent<CapsuleCollider>();
                col.radius = 0.35f;
                col.height = 1.8f;
                col.center = new Vector3(0f, 0.9f, 0f);

                Animator animator = root.GetComponentInChildren<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController =
                    AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SkeletonControllerPath);

                // HP readout above the head (user request)
                AddEnemyHpLabel(root, 2.15f);

                root.tag = "Enemy";
                PrefabUtility.SaveAsPrefabAsset(root, SkeletonPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Capistrano] Wired Skeleton_110 (NavMeshAgent, SkeletonAI, EnemyHealth 40, controller).");
        }

        // ---------------------------------------------------------------- generated prefabs

        static void CreateGeneratedPrefabs(Materials mats)
        {
            EnsureFolders();

            // Visual prefabs are regenerated every run so model swaps (e.g., Standout7 weapons)
            // always take effect. Derived references are restored below / by later phases.
            ForceRecreate(ArrowPrefabPath);
            ForceRecreate(SwordPickupPrefabPath);
            ForceRecreate(BowPickupPrefabPath);
            ForceRecreate(HeldSwordPrefabPath);
            ForceRecreate(HeldBowPrefabPath);
            ForceRecreate(BallistaPrefabPath); // recreated to apply the 180° model fix
            ForceRecreate(PotionProjectilePrefabPath); // recreated so lifetime=3 applies
            // NOTE: the Skeleton animator controller is NO LONGER force-recreated — deleting
            // + recreating it T-posed every skeleton (motions lost). It is rebuilt IN PLACE.

            CreateArrowPrefab(mats);           // first â€” the Ballista references it
            CreatePotionProjectilePrefab();
            CreateBallista(mats);
            ReassignBallistaArrow();
            CreateSwordBowPickups();
            CreateHeldVisuals();
        }

        static void ForceRecreate(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null)
                AssetDatabase.DeleteAsset(path);
        }

        /// <summary>The Ballista prefab survives regeneration â€” restore its arrow reference.</summary>
        static void ReassignBallistaArrow()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BallistaPrefabPath) == null) return;

            GameObject root = PrefabUtility.LoadPrefabContents(BallistaPrefabPath);
            try
            {
                BallistaTurret turret = root.GetComponent<BallistaTurret>();
                if (turret != null)
                    SetSerialized(turret, "arrowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, BallistaPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static GameObject CreateTempRoot(string name)
        {
            return new GameObject(name);
        }

        static GameObject LoadModel(string path)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new Exception("Missing model/prefab: " + path);
            return (GameObject)PrefabUtility.InstantiatePrefab(model);
        }

        static Bounds CalcBounds(GameObject root)
        {
            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (!any) bounds.size = Vector3.one * 0.5f;
            return bounds;
        }

        static GameObject SaveAsPrefab(GameObject go, string path)
        {
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return asset;
        }

        static void CreateBallista(Materials mats)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BallistaPrefabPath) != null) return;

            GameObject root = CreateTempRoot("Ballista");
            GameObject model = LoadModel(CrosbowFbxPath);
            model.name = "CROSBOW_model";
            model.transform.SetParent(root.transform, false);

            // normalize size to ~1.6 m
            Bounds b = CalcBounds(model);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float scale = maxDim > 0.0001f ? 1.6f / maxDim : 1f;
            model.transform.localScale *= scale;

            // the CROSBOW model's visual front points backward — rotate 180° so the
            // aiming rotation (transform.forward) leads with its business end (user request)
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            b = CalcBounds(root);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = root.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(b.size.x, b.size.y, b.size.z);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            EnsureComponent<EnemyHealth>(root, h => h.SetMaxHealth(60f));
            EnsureComponent<EnemyTargeting>(root, _ => { });
            BallistaTurret turret = root.AddComponent<BallistaTurret>();
            SetSerialized(turret, "arrowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath));

            // HP readout above the head (user request)
            AddEnemyHpLabel(root, 2.1f);

            root.tag = "Enemy";
            SaveAsPrefab(root, BallistaPrefabPath);
            Debug.Log("[Capistrano] Created Ballista prefab.");
        }

        /// <summary>Arrow = Standout7 Mercenary_Arrow model, length-normalized and oriented along +Z.</summary>
        static void CreateArrowPrefab(Materials mats)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath) != null) return;

            GameObject arrow = CreateTempRoot("Arrow");

            GameObject model = null;
            try { model = LoadModel(MercArrowPath); }
            catch (Exception e) { Debug.LogWarning("[Capistrano] Mercenary_Arrow missing, using capsule visual: " + e.Message); }

            if (model != null)
            {
                model.name = "Arrow_model";
                model.transform.SetParent(arrow.transform, false);

                Bounds b = CalcBounds(model);
                float length = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float scale = length > 0.0001f ? 0.7f / length : 1f;
                model.transform.localScale *= scale;

                // rotate so the long axis points along +Z (the launch direction)
                if (b.size.y >= b.size.x && b.size.y >= b.size.z)
                    model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                else if (b.size.x >= b.size.y && b.size.x >= b.size.z)
                    model.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
            else
            {
                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.name = "Arrow_fallback";
                UnityEngine.Object.DestroyImmediate(visual.GetComponent<CapsuleCollider>());
                visual.transform.SetParent(arrow.transform, false);
                visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                visual.transform.localScale = new Vector3(0.06f, 0.5f, 0.06f);
                visual.GetComponent<Renderer>().sharedMaterial = mats.Arrow;
            }

            SphereCollider col = arrow.AddComponent<SphereCollider>();
            col.radius = 0.08f;

            Rigidbody rb = arrow.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.useGravity = false; // straight flight (user request)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            arrow.AddComponent<Projectile>();
            arrow.tag = "Projectile";

            SaveAsPrefab(arrow, ArrowPrefabPath);
            Debug.Log("[Capistrano] Created Arrow prefab (Mercenary_Arrow visual).");
        }

        static void CreatePotionProjectilePrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PotionProjectilePrefabPath) != null) return;

            GameObject root = CreateTempRoot("PotionProjectile");
            GameObject model = LoadModel(PotionPrefabPath);
            model.name = "Potion_model";
            model.transform.SetParent(root.transform, false);

            // CRITICAL: the potion prefab is a WIRED pickup â€” strip its pickup behaviour,
            // colliders and rigidbody so the projectile can't "pick itself up" mid-flight
            // (this was why the potion never healed: the child Pickup consumed it on spawn)
            foreach (Component comp in model.GetComponentsInChildren<Component>(true))
            {
                if (comp is Pickup || comp is BuffPickup || comp is PickupFloatSpin ||
                    comp is Rigidbody || comp is Collider)
                    UnityEngine.Object.DestroyImmediate(comp);
            }

            Bounds b = CalcBounds(model);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim > 0.001f && (maxDim < 0.2f || maxDim > 1.2f))
                model.transform.localScale *= 0.35f / maxDim;

            SphereCollider col = root.AddComponent<SphereCollider>();
            Bounds rb2 = CalcBounds(root);
            col.center = root.transform.InverseTransformPoint(rb2.center);
            col.radius = Mathf.Max(0.12f, rb2.size.magnitude * 0.25f);

            Rigidbody rigid = root.AddComponent<Rigidbody>();
            rigid.mass = 0.3f;
            rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            root.AddComponent<Projectile>();
            root.tag = "Projectile";

            // despawn quickly so missed potions never linger (user report: they stayed around)
            Projectile potionProj = root.GetComponent<Projectile>();
            SetSerializedFloat(potionProj, "lifetime", 3f);

            SaveAsPrefab(root, PotionProjectilePrefabPath);
        }

        /// <summary>Sword and Bow pickups use the Standout7 Mercenary weapons.</summary>
        static void CreateSwordBowPickups()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SwordPickupPrefabPath) == null)
            {
                GameObject root = CreateTempRoot("SwordPickup");
                GameObject model = LoadModel(MercSwordPath);
                model.name = "Sword_model";
                model.transform.SetParent(root.transform, false);

                Bounds b = CalcBounds(model);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                // +15% bigger on the platform (user tweak)
                float scale = maxDim > 0.001f ? 1.035f / maxDim : 1f;
                model.transform.localScale *= scale;

                AddPickupComponents(root, Pickup.Kind.Sword);
                SaveAsPrefab(root, SwordPickupPrefabPath);
                Debug.Log("[Capistrano] Created SwordPickup (Mercenary_Long_Sword).");
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(BowPickupPrefabPath) == null)
            {
                GameObject root = CreateTempRoot("BowPickup");
                GameObject model = LoadModel(MercBowPath);
                model.name = "Bow_model";
                model.transform.SetParent(root.transform, false);

                Bounds b = CalcBounds(model);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                // +15% bigger on the platform (user tweak)
                float scale = maxDim > 0.001f ? 0.6325f / maxDim : 1f;
                model.transform.localScale *= scale;

                AddPickupComponents(root, Pickup.Kind.Bow);
                SaveAsPrefab(root, BowPickupPrefabPath);
                Debug.Log("[Capistrano] Created BowPickup (Mercenary_Bow).");
            }
        }

        static void AddPickupComponents(GameObject root, Pickup.Kind kind)
        {
            root.tag = "Pickup";

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; // so OnTriggerEnter fires against the player's CharacterController
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll;

            Bounds b = CalcBounds(root);
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = root.transform.InverseTransformPoint(b.center);
            col.radius = Mathf.Max(0.3f, b.size.magnitude * 0.4f);

            Pickup pickup = root.AddComponent<Pickup>();
            pickup.SetKind(kind);
            root.AddComponent<PickupFloatSpin>();
        }

        /// <summary>Held (first-person) visuals: Mercenary_Long_Sword and Mercenary_Bow.</summary>
        static void CreateHeldVisuals()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HeldSwordPrefabPath) == null)
            {
                GameObject root = CreateTempRoot("HeldSword");
                GameObject model = LoadModel(MercSwordPath);
                model.name = "Sword_model";
                model.transform.SetParent(root.transform, false);
                Bounds b = CalcBounds(model);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                model.transform.localScale *= (maxDim > 0.001f ? 1f / maxDim : 1f); // length 1 (user request)
                // rotate 180° so the swing leads with the blade FORWARD (user request)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                SaveAsPrefab(root, HeldSwordPrefabPath);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(HeldBowPrefabPath) == null)
            {
                GameObject root = CreateTempRoot("HeldBow");
                GameObject model = LoadModel(MercBowPath);
                model.name = "Bow_model";
                model.transform.SetParent(root.transform, false);
                Bounds b = CalcBounds(model);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                model.transform.localScale *= (maxDim > 0.001f ? 0.7f / maxDim : 1f);
                // point the bow AWAY from the camera, raised higher and shifted left (user tweaks)
                model.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
                model.transform.localPosition = new Vector3(-0.1f, 0.28f, 0f);
                SaveAsPrefab(root, HeldBowPrefabPath);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(HeldPotionPrefabPath) == null)
            {
                GameObject root = CreateTempRoot("HeldPotion");
                GameObject model = LoadModel(PotionPrefabPath);
                model.name = "Potion_model";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale *= 0.6f;
                SaveAsPrefab(root, HeldPotionPrefabPath);
            }
        }

        // ---------------------------------------------------------------- item icons

        static IconSet CaptureAllIcons()
        {
            EnsureFolders();
            IconSet s;
            s.Sword = ResolveIcon("Sword_Icon", "Icon_Sword", SwordPickupPrefabPath);
            s.Bow = ResolveIcon("Bow_Icon", "Icon_Bow", BowPickupPrefabPath);
            s.Potion = ResolveIcon("Potion_Icon", "Icon_Potion", PotionPrefabPath);
            Debug.Log($"[Capistrano] Icons resolved: sword={(s.Sword != null)} bow={(s.Bow != null)} potion={(s.Potion != null)}");
            return s;
        }

        /// <summary>
        /// Icon resolution order (user request): 1) their own PNG/JPG in Assets/Resources/Icons —
        /// loaded DIRECTLY as a sprite (no re-processing; the previous RT composite produced
        /// blank/white icons), 2) a previously generated icon, 3) auto-capture from the 3D
        /// model as last resort.
        /// </summary>
        static Sprite ResolveIcon(string userBase, string finalName, string fallbackPrefabPath)
        {
            string finalPath = $"{GenIconDir}/{finalName}.png";

            string userPath = FindUserIcon(userBase);
            if (userPath != null)
            {
                // the RUNTIME UI loads "Icons/Icon_*" via Resources — the stale auto file is
                // obsolete once the user file exists (runtime prefers the user file by name)
                Debug.Log($"[Capistrano] Using user-provided icon: {userPath}");
                return FinalizeSpriteAsset(userPath);
            }

            if (File.Exists(finalPath))
                return FinalizeSpriteAsset(finalPath);

            return SafeIcon(fallbackPrefabPath, finalName);
        }

        static string FindUserIcon(string userBase)
        {
            foreach (string ext in new[] { ".png", ".jpg", ".jpeg" })
            {
                string p = $"{GenIconDir}/{userBase}{ext}";
                if (File.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>Resizes a user image into a transparent-padded 256×256 sprite (neat fit).</summary>
        static Sprite FinalizeSpriteAsset(string pngPath)
        {
            AssetDatabase.ImportAsset(pngPath);
            TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        static Sprite SafeIcon(string prefabPath, string iconName)
        {
            try { return CaptureIcon(prefabPath, iconName); }
            catch (Exception e) { Debug.LogWarning($"[Capistrano] Icon '{iconName}' failed: {e.Message}"); return null; }
        }

        /// <summary>Renders a prefab to a transparent PNG sprite (editor preview render).</summary>
        static Sprite CaptureIcon(string prefabPath, string iconName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return null;

            string pngPath = $"{GenIconDir}/{iconName}.png";

            // USER-PROVIDED ICONS: if the PNG already exists, keep it as-is and never overwrite
            // (user request — they drop their own images into Assets/Resources/Icons)
            if (!File.Exists(pngPath))
            {
                GameObject root = CreateTempRoot("IconCapture_" + iconName);
                root.transform.position = new Vector3(0f, -1000f, 0f); // isolate from ALL scene geometry

                // AND hide every other renderer in the scene during the capture — bulletproof
                // against any bleed (previous attempts still picked up stray geometry)
                var hidden = new System.Collections.Generic.List<Renderer>();
                foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.transform.IsChildOf(root.transform)) continue;
                    if (!r.enabled) continue;
                    r.enabled = false;
                    hidden.Add(r);
                }

                try
                {
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    model.transform.SetParent(root.transform, false);

                    Bounds b = CalcBounds(model);
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    float s = maxDim > 0.0001f ? 1f / maxDim : 1f;
                    model.transform.localScale *= s;
                    model.transform.localRotation = Quaternion.Euler(25f, 40f, 0f); // pleasant 3/4 view
                    b = CalcBounds(model);
                    model.transform.position -= b.center; // center on origin

                    GameObject lightGo = new GameObject("IconLight");
                    lightGo.transform.SetParent(root.transform, false);
                    lightGo.transform.rotation = Quaternion.Euler(35f, 40f, 0f);
                    Light light = lightGo.AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = 1.3f;

                    GameObject camGo = new GameObject("IconCamera");
                    camGo.transform.SetParent(root.transform, false);
                    camGo.transform.position = new Vector3(0f, 0f, -2.2f);
                    Camera cam = camGo.AddComponent<Camera>();
                    cam.orthographic = true;
                    cam.orthographicSize = 0.85f; // margin around the model
                    cam.nearClipPlane = 0.05f;
                    cam.farClipPlane = 10f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    cam.aspect = 1f;

                    RenderTexture rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    cam.targetTexture = null;

                    byte[] png = tex.EncodeToPNG();
                    File.WriteAllBytes(pngPath, png);
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Capistrano] Icon capture '{iconName}' failed: {e.Message}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                    foreach (Renderer r in hidden) r.enabled = true; // restore the scene
                }
            }
            else
            {
                Debug.Log($"[Capistrano] Icon '{iconName}': user-provided PNG found — keeping it.");
            }

            AssetDatabase.ImportAsset(pngPath);
            TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        // ---------------------------------------------------------------- wire pickups & tiles

        static void WirePickupPrefabs()
        {
            // Coin
            GameObject coin = PrefabUtility.LoadPrefabContents(CoinPrefabPath);
            try
            {
                if (coin.GetComponent<Pickup>() == null)
                {
                    AddPickupComponents(coin, Pickup.Kind.Coin);
                    PrefabUtility.SaveAsPrefabAsset(coin, CoinPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(coin); }

            // Question (buff)
            GameObject question = PrefabUtility.LoadPrefabContents(QuestionPrefabPath);
            try
            {
                if (question.GetComponent<Pickup>() == null)
                {
                    AddPickupComponents(question, Pickup.Kind.Buff);
                    question.AddComponent<BuffPickup>();
                    PrefabUtility.SaveAsPrefabAsset(question, QuestionPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(question); }

            // Health potion
            GameObject potion = PrefabUtility.LoadPrefabContents(PotionPrefabPath);
            try
            {
                if (potion.GetComponent<Pickup>() == null)
                {
                    AddPickupComponents(potion, Pickup.Kind.Potion);
                    PrefabUtility.SaveAsPrefabAsset(potion, PotionPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(potion); }

            // de/buff pickup 25% smaller (user tweak, revised from 50%) â€” idempotent target size
            NormalizePickupSize(QuestionPrefabPath, 1.2f); // 1.2 m (user request)

            Debug.Log("[Capistrano] Wired pickup prefabs (coin, question, potion).");
        }

        /// <summary>Scales a pickup prefab root so its largest visual dimension matches the target (idempotent).</summary>
        static void NormalizePickupSize(string path, float targetMaxDim)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Bounds b = CalcBounds(root);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim > 0.0001f && Mathf.Abs(maxDim - targetMaxDim) > 0.002f)
                {
                    root.transform.localScale *= targetMaxDim / maxDim;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[Capistrano] Normalized pickup size: {path} â†’ {targetMaxDim} m.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void WireTiles()
        {
            var skeleton = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPrefabPath);
            var ballista = AssetDatabase.LoadAssetAtPath<GameObject>(BallistaPrefabPath);
            var sword = AssetDatabase.LoadAssetAtPath<GameObject>(SwordPickupPrefabPath);
            var bow = AssetDatabase.LoadAssetAtPath<GameObject>(BowPickupPrefabPath);
            var buff = AssetDatabase.LoadAssetAtPath<GameObject>(QuestionPrefabPath);
            var potion = AssetDatabase.LoadAssetAtPath<GameObject>(PotionPrefabPath);
            var coin = AssetDatabase.LoadAssetAtPath<GameObject>(CoinPrefabPath);

            // user-added white tiles — created from the coin tile structure (white material)
            CreateWhiteTile(HPTilePath);
            CreateWhiteTile(PlayerTilePath);

            WireSingleTile<EnemyTile>(EnemyTilePath, t =>
            {
                SetSerialized(t, "skeletonPrefab", skeleton);
                SetSerialized(t, "ballistaPrefab", ballista);
            });

            WireSingleTile<WeaponTile>(WeaponTilePath, t =>
            {
                SetSerialized(t, "swordPrefab", sword);
                SetSerialized(t, "bowPrefab", bow);
            });

            WireSingleTile<DeBuffTile>(DeBuffTilePath, t =>
            {
                SetSerialized(t, "buffPrefab", buff);
                SetSerialized(t, "potionPrefab", potion);
            });

            WireSingleTile<CoinTile>(CoinTilePath, t =>
            {
                SetSerialized(t, "coinPrefab", coin);
            }, ensureFloorCollider: true);

            WireSingleTile<HPTile>(HPTilePath, t =>
            {
                SetSerialized(t, "potionPrefab", potion);
            }, ensureFloorCollider: true);

            WireSingleTile<PlayerTile>(PlayerTilePath, t => { }, ensureFloorCollider: true);
        }

        /// <summary>Creates the user's white HP_Tile / Player_Tile from the coin tile structure
        /// (white material, gameplay script swapped in) — only when missing.</summary>
        static void CreateWhiteTile(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            GameObject tile = PrefabUtility.LoadPrefabContents(CoinTilePath);
            try
            {
                CoinTile coinComponent = tile.GetComponent<CoinTile>();
                if (coinComponent != null) UnityEngine.Object.DestroyImmediate(coinComponent);

                Material white = GetOrCreateMaterial("M_TileWhite", new Color(0.94f, 0.94f, 0.97f));
                foreach (Renderer r in tile.GetComponentsInChildren<Renderer>())
                    r.sharedMaterial = white;

                PrefabUtility.SaveAsPrefabAsset(tile, path);
                Debug.Log("[Capistrano] Created white tile: " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(tile); }
        }

        static void WireSingleTile<T>(string path, Action<T> configure, bool ensureFloorCollider = false)
            where T : MonoBehaviour
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<T>() == null) root.AddComponent<T>();
                configure(root.GetComponent<T>());

                if (ensureFloorCollider && root.GetComponentsInChildren<Collider>().Length == 0)
                {
                    Bounds b = CalcBounds(root);
                    BoxCollider box = root.AddComponent<BoxCollider>();
                    box.center = root.transform.InverseTransformPoint(b.center);
                    box.size = new Vector3(b.size.x, Mathf.Max(0.2f, b.size.y), b.size.z);
                }

                root.tag = "Tile";
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("[Capistrano] Wired tile prefab: " + path);
        }

        // ---------------------------------------------------------------- dungeon stage (ImageRef/9 layout)

        static Material MaterialFromPrefab(string prefabPath, Material fallback)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (p != null)
            {
                Renderer r = p.GetComponentInChildren<Renderer>();
                if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
            return fallback;
        }

        static void FloorSlab(Transform parent, Material mat, string name, Vector3 center, Vector3 size)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            slab.transform.SetParent(parent, false);
            slab.transform.position = center;
            slab.transform.localScale = size;
            slab.GetComponent<Renderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(slab, (StaticEditorFlags)~0);
        }

        static void PlacePillar(Transform parent, string prefabPath, Vector3 position, float targetHeight)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning("[Capistrano] Pillar prefab missing: " + prefabPath); return; }

            GameObject pillar = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            pillar.transform.SetParent(parent, false);
            pillar.transform.position = position;

            Bounds b = CalcBounds(pillar);
            float h = b.size.y > 0.001f ? b.size.y : 1f;
            pillar.transform.localScale *= targetHeight / h;

            b = CalcBounds(pillar);
            pillar.transform.position = new Vector3(position.x, position.y - b.min.y, position.z);

            BoxCollider col = pillar.GetComponent<BoxCollider>();
            if (col == null) col = pillar.AddComponent<BoxCollider>();
            col.center = pillar.transform.InverseTransformPoint(b.center);
            col.size = new Vector3(b.size.x, b.size.y, b.size.z);

            NavMeshObstacle obstacle = pillar.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = col.center;
            obstacle.size = col.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            GameObjectUtility.SetStaticEditorFlags(pillar, (StaticEditorFlags)~0);
        }

        /// <summary>
        /// The multi-room dungeon (user layout, ImageRef/9):
        /// Room A (small, west: Player_Tile + HP_Tile) â†’ arch â†’ main hall (wide, pillars,
        /// 10 coins, scattered combat tiles) â†’ NE staircase (fenced flanks) â†’ long hallway
        /// (elevated, 4 coins + tiles, fenced south edge) â†’ second staircase â†’ small upper
        /// floor (6 coins, fenced) â€” and the EXIT at the end of the long hallway.
        /// </summary>
        static GameObject BuildDungeonStage(Materials mats)
        {
            GameObject stage = CreateGameObject("Stage");

            Material floorMat = MaterialFromPrefab("Assets/CurrentAssets/Tile_B.prefab", mats.Floor);
            Material wallMat = MaterialFromPrefab("Assets/CurrentAssets/Wall_A.prefab", mats.Wall);

            // ---- floors (tops: main level y = 0, long hallway y = 2.5, upper floor y = 5)
            FloorSlab(stage.transform, floorMat, "Floor_RoomA", new Vector3(-13f, -0.25f, 0f), new Vector3(6f, 0.5f, 10f));
            FloorSlab(stage.transform, floorMat, "Floor_MainHall", new Vector3(0f, -0.25f, 0f), new Vector3(20f, 0.5f, 20f));
            FloorSlab(stage.transform, floorMat, "Floor_LongHall", new Vector3(18.5f, 2.25f, 3f), new Vector3(16f, 0.5f, 10f));
            FloorSlab(stage.transform, floorMat, "Floor_Upper", new Vector3(17f, 4.75f, 5.5f), new Vector3(5f, 0.5f, 5f));

            // ---- staircase 1: main hall NE corner, 5 steps climbing +x from 0 to 2.5
            for (int i = 0; i < 5; i++)
            {
                float top = 0.5f * (i + 1);
                GameObject step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = "Stairs1_" + (i + 1);
                step.transform.SetParent(stage.transform, false);
                step.transform.position = new Vector3(7.25f + i * 0.65f, top / 2f, 8f);
                step.transform.localScale = new Vector3(0.65f, top, 4f);
                step.GetComponent<Renderer>().sharedMaterial = floorMat;
                GameObjectUtility.SetStaticEditorFlags(step, (StaticEditorFlags)~0);
            }

            // ---- staircase 2: long hallway, 5 steps climbing +x from 2.5 to 5.0
            for (int i = 0; i < 5; i++)
            {
                float top = 2.5f + 0.5f * (i + 1);
                GameObject step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = "Stairs2_" + (i + 1);
                step.transform.SetParent(stage.transform, false);
                step.transform.position = new Vector3(12.25f + i * 0.6f, (2.5f + top) / 2f, 6.75f);
                step.transform.localScale = new Vector3(0.6f, top - 2.5f, 2.5f);
                step.GetComponent<Renderer>().sharedMaterial = floorMat;
                GameObjectUtility.SetStaticEditorFlags(step, (StaticEditorFlags)~0);
            }

            // ---- walls (BuildWall = BoxCollider + carving NavMeshObstacle)
            // Room A
            BuildWall(stage.transform, wallMat, "Wall_RoomA_W", new Vector3(-16.25f, 2f, 0f), new Vector3(0.5f, 4f, 10.5f));
            BuildWall(stage.transform, wallMat, "Wall_RoomA_N", new Vector3(-13f, 2f, 5.25f), new Vector3(6.5f, 4f, 0.5f));
            BuildWall(stage.transform, wallMat, "Wall_RoomA_S", new Vector3(-13f, 2f, -5.25f), new Vector3(6.5f, 4f, 0.5f));
            // divider with the arch gap (z âˆ’1.5..1.5)
            BuildWall(stage.transform, wallMat, "Wall_Div_N", new Vector3(-10.25f, 2f, 3.375f), new Vector3(0.5f, 4f, 3.75f));
            BuildWall(stage.transform, wallMat, "Wall_Div_S", new Vector3(-10.25f, 2f, -3.375f), new Vector3(0.5f, 4f, 3.75f));
            BuildWall(stage.transform, wallMat, "Arch_Lintel", new Vector3(-10.25f, 4.25f, 0f), new Vector3(0.5f, 0.5f, 3f));
            // main hall
            BuildWall(stage.transform, wallMat, "Wall_Hall_N", new Vector3(0f, 2f, 10.25f), new Vector3(20.5f, 4f, 0.5f));
            BuildWall(stage.transform, wallMat, "Wall_Hall_S", new Vector3(0f, 2f, -10.25f), new Vector3(20.5f, 4f, 0.5f));
            BuildWall(stage.transform, wallMat, "Wall_Hall_E", new Vector3(10.25f, 1f, -2.25f), new Vector3(0.5f, 2f, 16f));
            BuildWall(stage.transform, wallMat, "Wall_Hall_E_Low", new Vector3(10.25f, 0.95f, 8f), new Vector3(0.5f, 1.9f, 4.5f));
            // long hallway (sits on its floor at y = 2.5)
            BuildWall(stage.transform, wallMat, "Wall_Long_N", new Vector3(18.5f, 4.5f, 8.25f), new Vector3(16.5f, 4f, 0.5f));
            BuildWall(stage.transform, wallMat, "Wall_Long_E", new Vector3(26.75f, 4.5f, 3f), new Vector3(0.5f, 4f, 10.5f));

            // ---- fences the player cannot jump (1.2 m; jump apex â‰ˆ 0.94 m)
            BuildWall(stage.transform, wallMat, "Fence_Stair1_S", new Vector3(8.9f, 0.6f, 5.9f), new Vector3(3.4f, 1.2f, 0.15f));
            BuildWall(stage.transform, wallMat, "Fence_Stair2_S", new Vector3(14.5f, 3.1f, 5.2f), new Vector3(5f, 1.2f, 0.15f));
            BuildWall(stage.transform, wallMat, "Fence_Long_S", new Vector3(18.5f, 3.1f, -2f), new Vector3(16.5f, 1.2f, 0.15f));
            BuildWall(stage.transform, wallMat, "Fence_Upper_S", new Vector3(17f, 5.6f, 3f), new Vector3(5f, 1.2f, 0.15f));
            BuildWall(stage.transform, wallMat, "Fence_Upper_W", new Vector3(14.5f, 5.6f, 4.25f), new Vector3(0.15f, 1.2f, 2.5f));
            BuildWall(stage.transform, wallMat, "Fence_Upper_E", new Vector3(19.5f, 5.6f, 5.5f), new Vector3(0.15f, 1.2f, 5f));

            // ---- large pillars (user's Pillar_B, height-normalized to 4.5 m)
            Vector3[] pillarSpots =
            {
                new Vector3(-6f, 0f, -5f), new Vector3(-6f, 0f, 5f),
                new Vector3(0f, 0f, -5f), new Vector3(0f, 0f, 5f),
                new Vector3(6f, 0f, -5f), new Vector3(6f, 0f, 5f)
            };
            foreach (Vector3 spot in pillarSpots)
                PlacePillar(stage.transform, "Assets/CurrentAssets/Pillar_B.prefab", spot, 4.5f);

            return stage;
        }

        /// <summary>Dungeon tile layout (user request): Player + HP in room A; 10 coins in the
        /// main hall; 4 enemy / 2 weapon / 2 debuff scattered in the main hall; 4 coins in the
        /// long hallway; 1 enemy / 1 weapon / 1 debuff there; 6 coins on the small upper floor.</summary>
        static void PlaceDungeonTiles(GameObject stage)
        {
            var coinTile = AssetDatabase.LoadAssetAtPath<GameObject>(CoinTilePath);
            var enemyTile = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyTilePath);
            var weaponTile = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponTilePath);
            var debuffTile = AssetDatabase.LoadAssetAtPath<GameObject>(DeBuffTilePath);
            var hpTile = AssetDatabase.LoadAssetAtPath<GameObject>(HPTilePath);
            var playerTile = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerTilePath);

            // Room A (west, small): the player spawns in the corner, HP near the arch
            PlaceTile(playerTile, stage.transform, new Vector3(-15f, 0f, -4f));
            PlaceTile(hpTile, stage.transform, new Vector3(-11.5f, 0f, 0f));

            Bounds fb = StageFloorBounds(stage);

            // main hall: 10 coins + scattered combat tiles
            Vector2[] hallCoins =
            {
                new Vector2(-8f, -7f), new Vector2(-4f, -8f), new Vector2(-8f, 3f), new Vector2(-4f, 6f),
                new Vector2(0f, -7f), new Vector2(2f, 4f), new Vector2(8f, 2f), new Vector2(5f, -2f),
                new Vector2(-1f, -1f), new Vector2(7f, 7f)
            };
            foreach (Vector2 p in hallCoins)
                PlaceTile(coinTile, stage.transform, FloorSpot(p, fb));

            PlaceTile(enemyTile, stage.transform, FloorSpot(new Vector2(-8f, 0f), fb));
            PlaceTile(enemyTile, stage.transform, FloorSpot(new Vector2(0f, -4f), fb));
            PlaceTile(enemyTile, stage.transform, FloorSpot(new Vector2(7f, -7f), fb));

            PlaceTile(weaponTile, stage.transform, FloorSpot(new Vector2(-6f, 7f), fb));
            PlaceTile(weaponTile, stage.transform, FloorSpot(new Vector2(8f, -5f), fb));

            PlaceTile(debuffTile, stage.transform, FloorSpot(new Vector2(-2f, 7f), fb));
            PlaceTile(debuffTile, stage.transform, FloorSpot(new Vector2(3f, 1f), fb));

            // long hallway (elevated at y = 2.5): 4 coins + tiles (avoiding the upper floor footprint)
            Vector2[] longCoins =
            {
                new Vector2(12f, 5f), new Vector2(17f, 1f), new Vector2(22f, 5f), new Vector2(25f, 4f)
            };
            foreach (Vector2 p in longCoins)
                PlaceTile(coinTile, stage.transform, FloorSpot(p, fb));

            PlaceTile(enemyTile, stage.transform, FloorSpot(new Vector2(15f, 1f), fb));
            PlaceTile(weaponTile, stage.transform, FloorSpot(new Vector2(23f, 6f), fb));
            PlaceTile(debuffTile, stage.transform, FloorSpot(new Vector2(20f, 0f), fb));

            // small upper floor (y = 5): 6 coins
            Vector2[] upperCoins =
            {
                new Vector2(15.5f, 4.5f), new Vector2(18f, 5f), new Vector2(19f, 6.5f),
                new Vector2(15.5f, 7f), new Vector2(18.5f, 4f), new Vector2(16.5f, 6.5f)
            };
            foreach (Vector2 p in upperCoins)
                PlaceTile(coinTile, stage.transform, FloorSpot(p, fb));

            Debug.Log("[Capistrano] Dungeon tiles placed: 20 coins (10 hall / 4 long / 6 upper), 4 enemy, 3 weapon, 3 debuff, HP + player spawn in room A.");
        }

        static void BuildGameScene(Materials mats)
        {
            bool proceed = EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            if (!proceed)
            {
                Debug.LogWarning("[Capistrano] Scene build cancelled by user (unsaved changes dialog).");
                return;
            }

            // INTEGRATE into GameScene (user request: back to GameScene) — rebuilt fresh each run.
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int sectionFailures = 0;

            // clear previous game objects + the old stage (the dungeon stage replaces it)
            string[] rebuildNames = { "GameManager", "SharedHealth", "Player", "Stage", "Healthbar", "UIRuntime", "PlayerFallback", "FallbackCamera" };
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == "Main Camera" || System.Array.IndexOf(rebuildNames, rootGo.name) >= 0)
                    UnityEngine.Object.DestroyImmediate(rootGo); // replaced below / by the player camera
            }

            // ---- 1. lighting (reuses the scene's Directional Light when present)
            BuildLighting();

            // ---- 2. managers
            GameObject gameManager = CreateGameObject("GameManager");
            gameManager.AddComponent<GameManager>();
            GameObject sharedHealth = CreateGameObject("SharedHealth");
            HealthSystem health = sharedHealth.AddComponent<HealthSystem>();

            // ---- 3. PLAYER + CAMERA EARLY â€” the scene must never be cameraless
            GameObject player = null;
            try { player = BuildPlayer(mats); }
            catch (Exception e)
            {
                sectionFailures++;
                Debug.LogError("[Capistrano] Player build FAILED â€” creating fallback camera:\n" + e);
                CreateFallbackCamera();
            }
            if (player == null) player = CreateGameObject("PlayerFallback");

            // ---- 4. stage: the user DESIGNED the stage manually (ImageRef/10) — NEVER moved,
            // never rebuilt. Only missing gameplay is added: an exit door (if none) and the
            // tile set (only when the stage has no tile spawners at all).
            GameObject existingStage = GameObject.Find("Stage");
            bool stageProvided = existingStage != null;
            GameObject stage;
            if (stageProvided)
            {
                stage = existingStage;
                Debug.Log("[Capistrano] Stage found — PRESERVED exactly as designed (no rebuild).");

                if (stage.GetComponentInChildren<ExitDoor>(true) == null)
                {
                    try { PlaceExitDoor(mats, stage.transform, new Vector3(24f, 2.5f, 3f), 0f); }
                    catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Exit door FAILED:\n" + e); }
                }

                int coinTiles = stage.GetComponentsInChildren<CoinTile>(true).Length;
                int spawnerTiles = stage.GetComponentsInChildren<TileSpawner>(true).Length;
                if (coinTiles == 0 && spawnerTiles == 0)
                {
                    try { PlaceDungeonTiles(stage); }
                    catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Tile placement FAILED:\n" + e); }
                }
                else
                {
                    Debug.Log($"[Capistrano] Stage has {coinTiles} coin tiles + {spawnerTiles} spawner tiles — user placement preserved.");
                }
            }
            else
            {
                try { stage = BuildDungeonStage(mats); }
                catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Dungeon stage build FAILED:\n" + e); stage = CreateGameObject("Stage"); }

                try { PlaceExitDoor(mats, stage.transform, new Vector3(26.25f, 2.5f, 3f), 0f); }
                catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Exit door FAILED:\n" + e); }

                try { PlaceDungeonTiles(stage); }
                catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Tile placement FAILED:\n" + e); }
            }

            // ---- 7. healthbar entity
            GameObject healthbar = null;
            try { healthbar = BuildHealthbar(mats); }
            catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Healthbar build FAILED:\n" + e); }

            // ---- 8. shared health targets
            try
            {
                Targetable playerTarget = player != null ? player.GetComponent<Targetable>() : null;
                Targetable barTarget = healthbar != null ? healthbar.GetComponent<Targetable>() : null;
                health.SetTargets(playerTarget, barTarget);
            }
            catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] Health wiring FAILED:\n" + e); }

            // ---- 9. UI — built AT RUNTIME by RuntimeUIBuilder (user request: scrap the
            // editor-built UI). The scene only carries the builder component; Play mode
            // constructs canvas + HUD + crosshair + notifications + end screens every time.
            GameObject uiRuntime = CreateGameObject("UIRuntime");
            uiRuntime.AddComponent<RuntimeUIBuilder>();
            uiRuntime.AddComponent<RuntimeNavMeshBaker>(); // rebakes the navmesh every Play,
                                                           // reflecting the user's manual layout edits

            // ---- 10. NavMesh — baked from PHYSICS COLLIDERS so the user's own floors and
            // walls (with their carving wall obstacles) are respected in their preserved stage.
            // (agentClimb is applied at RUNTIME by RuntimeNavMeshBaker — 0.5 m stairs walkable.)
            try
            {
                NavMeshSurface surface = stage.GetComponent<NavMeshSurface>();
                if (surface == null) surface = stage.AddComponent<NavMeshSurface>();
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
                Debug.Log("[Capistrano] NavMesh baked (physics colliders).");
            }
            catch (Exception e) { sectionFailures++; Debug.LogError("[Capistrano] NavMesh bake FAILED (agents will fall back):\n" + e); }

            // ---- 11. ALWAYS SAVE
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            if (sectionFailures > 0)
                Debug.LogWarning($"[Capistrano] GameScene saved with {sectionFailures} failed section(s) â€” camera IS present. Fix errors and re-run the menu.");
            else
                Debug.Log("[Capistrano] GameScene built and saved cleanly: " + ScenePath);
        }

        static void CreateFallbackCamera()
        {
            GameObject cameraGo = new GameObject("FallbackCamera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 2.5f, -8f);
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cameraGo.AddComponent<AudioListener>();
        }

        static void BuildLighting()
        {
            if (GameObject.Find("Directional Light") != null) return; // reuse the template's light
            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        static GameObject CreateGameObject(string name)
        {
            return new GameObject(name);
        }

        /// <summary>
        /// UI objects MUST be created with their RectTransform up-front â€” converting a plain
        /// Transform afterwards is unreliable and was the likely cause of the missing HUD.
        /// </summary>
        static GameObject CreateUiObject(string name)
        {
            return new GameObject(name, typeof(RectTransform));
        }

        static void PlaceAllTiles(GameObject stage)
        {
            var coinTile = AssetDatabase.LoadAssetAtPath<GameObject>(CoinTilePath);
            var enemyTile = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyTilePath);
            var weaponTile = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponTilePath);
            var debuffTile = AssetDatabase.LoadAssetAtPath<GameObject>(DeBuffTilePath);
            var hpTile = AssetDatabase.LoadAssetAtPath<GameObject>(HPTilePath);
            var playerTile = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerTilePath);

            // remove previous scattered instances (idempotent re-runs — they overlapped/duplicated)
            foreach (string n in new[] { "Coin_Tile", "Enemy_Tile", "Weapon_Tile", "De_Buff_Tile", "HP_Tile", "Player_Tile" })
            {
                Transform child = stage.transform.Find(n);
                if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            // walkable bounds: flat colliders only (their dungeon floors) — walls excluded
            Bounds floorBounds = StageFloorBounds(stage);
            Vector3 min = floorBounds.min + new Vector3(1.2f, 0f, 1.2f);
            Vector3 max = floorBounds.max - new Vector3(1.2f, 0f, 1.2f);
            if (max.x - min.x < 1f || max.z - min.z < 1f)
            {
                min = floorBounds.min;
                max = floorBounds.max;
            }

            // SCATTERED placement (user request: nicely spaced) — a 6×6 jittered grid clipped
            // to the dungeon floor; every tile takes the next shuffled spot, raycast down so
            // tiles sit ON the user's floor surface.
            var spots = new System.Collections.Generic.List<Vector2>();
            const int cols = 6;
            const int rows = 6;
            float stepX = (max.x - min.x) / cols;
            float stepZ = (max.z - min.z) / rows;
            for (int gx = 0; gx < cols; gx++)
            {
                for (int gz = 0; gz < rows; gz++)
                {
                    spots.Add(new Vector2(
                        min.x + (gx + 0.5f) * stepX + UnityEngine.Random.Range(-0.25f, 0.25f) * stepX,
                        min.z + (gz + 0.5f) * stepZ + UnityEngine.Random.Range(-0.25f, 0.25f) * stepZ));
                }
            }

            for (int i = spots.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (spots[i], spots[j]) = (spots[j], spots[i]);
            }

            int spotIndex = 0;
            System.Func<Vector2> NextSpot = () =>
            {
                Vector2 v = spots[spotIndex % spots.Count];
                spotIndex++;
                return v;
            };

            PlaceTile(playerTile, stage.transform, FloorSpot(NextSpot(), floorBounds)); // the player spawns here
            foreach (Vector2 p in new Vector2[4])
                PlaceTile(enemyTile, stage.transform, FloorSpot(NextSpot(), floorBounds));
            foreach (Vector2 p in new Vector2[3])
                PlaceTile(weaponTile, stage.transform, FloorSpot(NextSpot(), floorBounds));
            foreach (Vector2 p in new Vector2[3])
                PlaceTile(debuffTile, stage.transform, FloorSpot(NextSpot(), floorBounds));
            foreach (Vector2 p in new Vector2[3])
                PlaceTile(hpTile, stage.transform, FloorSpot(NextSpot(), floorBounds));

            for (int i = 0; i < 20; i++)
                PlaceTile(coinTile, stage.transform, FloorSpot(NextSpot(), floorBounds));

            Debug.Log("[Capistrano] Tiles scattered on the dungeon floor: 20 coin, 4 enemy, 3 weapon, 3 debuff, 3 hp, 1 player spawn.");
        }

        /// <summary>Union of the flat (floor-like) collider bounds under the stage — walls excluded.</summary>
        static Bounds StageFloorBounds(GameObject stage)
        {
            Bounds b = new Bounds();
            bool any = false;
            foreach (Collider c in stage.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (c.bounds.size.y > 1.6f) continue; // walls/pillars — floors only
                if (any) b.Encapsulate(c.bounds);
                else { b = c.bounds; any = true; }
            }
            if (!any) b = new Bounds(Vector3.zero, new Vector3(18f, 1f, 18f));
            return b;
        }

        /// <summary>Raycasts down at the given x/z and returns a point ON the dungeon floor
        /// (skips wall tops), so scattered tiles sit on the user's floor surface.</summary>
        static Vector3 FloorSpot(Vector2 xz, Bounds floorBounds)
        {
            Vector3 origin = new Vector3(xz.x, floorBounds.max.y + 12f, xz.y);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 1000f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.bounds.size.y <= 1.6f)
                    return h.point; // floor-like surface — place here
            }
            return new Vector3(xz.x, floorBounds.min.y, xz.y); // fallback
        }

        static void PlaceTile(GameObject prefab, Transform parent, Vector3 position)
        {
            if (prefab == null) { Debug.LogWarning("[Capistrano] Tile prefab missing â€” skipped placement."); return; }
            GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (tile == null) { Debug.LogWarning("[Capistrano] Tile instantiation failed."); return; }
            tile.transform.SetParent(parent, false);
            tile.transform.position = position;
            GameObjectUtility.SetStaticEditorFlags(tile, (StaticEditorFlags)~0);
        }

        static GameObject BuildStage(Materials mats)
        {
            GameObject stage = CreateGameObject("Stage");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(stage.transform, false);
            floor.transform.localScale = new Vector3(2f, 1f, 2f); // 20x20 m
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            floor.GetComponent<Renderer>().sharedMaterial = mats.Floor;
            GameObjectUtility.SetStaticEditorFlags(floor, (StaticEditorFlags)~0);

            BuildWall(stage.transform, mats.Wall, "Wall_N", new Vector3(0f, 1.5f, 10.25f), new Vector3(21f, 3f, 0.5f));
            BuildWall(stage.transform, mats.Wall, "Wall_S", new Vector3(0f, 1.5f, -10.25f), new Vector3(21f, 3f, 0.5f));
            BuildWall(stage.transform, mats.Wall, "Wall_W", new Vector3(-10.25f, 1.5f, 0f), new Vector3(0.5f, 3f, 21f));
            BuildWall(stage.transform, mats.Wall, "Wall_E_A", new Vector3(10.25f, 1.5f, 5.85f), new Vector3(0.5f, 3f, 9.3f));
            BuildWall(stage.transform, mats.Wall, "Wall_E_B", new Vector3(10.25f, 1.5f, -5.85f), new Vector3(0.5f, 3f, 9.3f));

            return stage;
        }

        static void BuildWall(Transform parent, Material mat, string name, Vector3 pos, Vector3 scale)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(wall, (StaticEditorFlags)~0);

            // explicit collider guard (walls must always block)
            if (wall.GetComponent<BoxCollider>() == null)
                wall.AddComponent<BoxCollider>();

            // NavMeshAgents ignore physics colliders — carving obstacles make skeletons and
            // the Healthbar path AROUND the walls instead of walking through them (user request)
            NavMeshObstacle obstacle = wall.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one; // local space — inherits the wall scale
            obstacle.center = Vector3.zero;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }

        static GameObject PlaceExitDoor(Materials mats, Transform parent, Vector3 position, float yRotation)
        {
            GameObject exit = CreateGameObject("ExitDoor");
            exit.transform.SetParent(parent, false);
            exit.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yRotation, 0f));

            // snap the group to the floor below the placement point
            if (Physics.Raycast(position + Vector3.up * 30f, Vector3.down, out RaycastHit floorHit, 100f))
                exit.transform.position = new Vector3(position.x, floorHit.point.y, position.z);

            // match the door to the user's dungeon walls when their wall prefab is available
            Material wallMaterial = mats.DoorLocked;
            GameObject userWall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CurrentAssets/Wall_A.prefab");
            if (userWall != null)
            {
                Renderer wallRenderer = userWall.GetComponentInChildren<Renderer>();
                if (wallRenderer != null) wallMaterial = wallRenderer.sharedMaterial;
            }

            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "DoorSlab";
            slab.tag = "Exit";
            slab.transform.SetParent(exit.transform, false);
            slab.transform.localScale = new Vector3(0.15f, 2.6f, 2.2f);
            slab.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            slab.GetComponent<Renderer>().sharedMaterial = wallMaterial;

            Rigidbody rb = slab.AddComponent<Rigidbody>();
            rb.isKinematic = true; // required for trigger events against the player's CharacterController

            BoxCollider trigger = slab.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.0f, 2.4f, 2.2f);
            trigger.center = new Vector3(-0.4f, 0f, 0f); // sticks into the arena so the player crosses it

            // SOLID blocking collider — the door must physically block passage while locked
            // (user report: no collision when coins are not enough)
            BoxCollider solid = slab.AddComponent<BoxCollider>();
            solid.isTrigger = false;
            solid.size = Vector3.one; // inherits slab scale (0.15 × 2.6 × 2.2)
            solid.center = Vector3.zero;

            BuildFrame(exit.transform, wallMaterial, new Vector3(0f, 1.4f, 1.15f), new Vector3(0.3f, 2.8f, 0.3f));
            BuildFrame(exit.transform, wallMaterial, new Vector3(0f, 1.4f, -1.15f), new Vector3(0.3f, 2.8f, 0.3f));
            BuildFrame(exit.transform, wallMaterial, new Vector3(0f, 2.85f, 0f), new Vector3(0.3f, 0.3f, 2.6f));

            // NOTE: the giant world-space door text was removed (user request, ImageRef/4) —
            // the door state is communicated by the slab material (red = locked, green = open)

            ExitDoor door = slab.AddComponent<ExitDoor>();
            SetSerialized(door, "doorRenderer", slab.GetComponent<Renderer>());
            SetSerialized(door, "lockedMaterial", mats.DoorLocked);
            SetSerialized(door, "unlockedMaterial", mats.DoorUnlocked);

            return exit;
        }

        static void BuildFrame(Transform parent, Material mat, Vector3 localPos, Vector3 scale)
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "DoorFrame";
            post.transform.SetParent(parent, false);
            post.transform.localPosition = localPos;
            post.transform.localScale = scale;
            post.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// Player rig: CharacterController + camera + Mercenary_Swordsman body (Standout7),
        /// held Mercenary_Long_Sword / Mercenary_Bow visuals.
        /// </summary>
        static GameObject BuildPlayer(Materials mats)
        {
            GameObject player = CreateGameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(-7f, 0.25f, 0f);
            player.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // face +X (toward the exit)

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.45f;
            cc.center = new Vector3(0f, 1f, 0f);
            cc.skinWidth = 0.05f;

            // body: Mercenary_Swordsman (Standout7) with fallback to a gray capsule
            GameObject body = null;
            try
            {
                GameObject mercPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MercPlayerPath);
                if (mercPrefab != null)
                {
                    body = (GameObject)PrefabUtility.InstantiatePrefab(mercPrefab);
                    body.name = "Body_Mercenary";
                    body.transform.SetParent(player.transform, false);
                    // strip colliders so they don't fight the CharacterController
                    foreach (Collider c in body.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                    // normalize height to ~1.8 m and put feet at the root
                    Bounds b = CalcBounds(body);
                    float height = b.size.y > 0.001f ? b.size.y : 1.8f;
                    float s = 1.8f / height;
                    body.transform.localScale *= s;
                    b = CalcBounds(body);
                    float footDelta = player.transform.position.y - b.min.y;
                    body.transform.position += new Vector3(0f, footDelta, 0f);

                    // first-person: keep the head from filling the screen â€” render it in shadows only
                    foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
                    {
                        if (r.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0)
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }

                    Debug.Log("[Capistrano] Player body: Mercenary_Swordsman (Standout7).");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Capistrano] Mercenary body failed, using capsule fallback:\n" + e);
            }
            if (body == null)
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body_Capsule";
                UnityEngine.Object.DestroyImmediate(body.GetComponent<CapsuleCollider>());
                body.transform.SetParent(player.transform, false);
                body.transform.localPosition = new Vector3(0f, 1f, 0f);
                body.GetComponent<Renderer>().sharedMaterial = mats.Body;
            }

            GameObject cameraHolder = CreateGameObject("CameraHolder");
            cameraHolder.transform.SetParent(player.transform, false);
            cameraHolder.transform.localPosition = new Vector3(0f, 1.62f, 0.1f); // user tweak: Z 0.1 compensates held-item position

            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetParent(cameraHolder.transform, false);
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.08f; // keep held weapons from clipping
            cameraGo.AddComponent<AudioListener>();

            GameObject heldAnchor = CreateGameObject("HeldAnchor");
            heldAnchor.transform.SetParent(cameraHolder.transform, false);
            heldAnchor.transform.localPosition = new Vector3(0.42f, -0.34f, 0.75f);

            GameObject heldSword = PlaceHeld(heldAnchor.gameObject, HeldSwordPrefabPath);
            GameObject heldBow = PlaceHeld(heldAnchor.gameObject, HeldBowPrefabPath);
            GameObject heldPotion = PlaceHeld(heldAnchor.gameObject, HeldPotionPrefabPath);

            // held-item swing/recoil/throw animations (user request)
            HeldItemAnimator heldAnim = player.AddComponent<HeldItemAnimator>();
            SetSerialized(heldAnim, "heldAnchor", heldAnchor.transform);

            // components
            player.AddComponent<StatusEffectSystem>();
            player.GetComponent<StatusEffectSystem>().isPlayerEntity = true; // ATK buff doubles size (user request)
            player.AddComponent<StaminaSystem>();
            player.AddComponent<Targetable>().SetKindForBootstrap(Targetable.Kind.Player);
            SwordController swordCtl = player.AddComponent<SwordController>();
            BowController bowCtl = player.AddComponent<BowController>();
            PotionController potionCtl = player.AddComponent<PotionController>();
            InventorySystem inventory = player.AddComponent<InventorySystem>();
            PlayerController pc = player.AddComponent<PlayerController>();

            SetSerialized(pc, "inputActions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath));
            SetSerialized(pc, "cameraHolder", cameraHolder.transform);
            SetSerialized(pc, "bodyTransform", body.transform);

            SetSerialized(swordCtl, "viewCamera", cam);
            SetSerialized(bowCtl, "viewCamera", cam);
            SetSerialized(bowCtl, "arrowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath));
            SetSerialized(potionCtl, "viewCamera", cam);
            SetSerialized(potionCtl, "potionPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PotionProjectilePrefabPath));

            SetSerialized(inventory, "sword", swordCtl);
            SetSerialized(inventory, "bow", bowCtl);
            SetSerialized(inventory, "potion", potionCtl);
            SetSerialized(inventory, "swordVisual", heldSword);
            SetSerialized(inventory, "bowVisual", heldBow);
            SetSerialized(inventory, "potionVisual", heldPotion);

            return player;
        }

        static GameObject PlaceHeld(GameObject anchor, string prefabPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning("[Capistrano] Held visual missing: " + prefabPath); return null; }
            GameObject held = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            held.transform.SetParent(anchor.transform, false);
            held.SetActive(false);
            return held;
        }

        static GameObject BuildHealthbar(Materials mats)
        {
            GameObject healthbar = CreateGameObject("Healthbar");
            healthbar.tag = "Healthbar";
            healthbar.transform.position = new Vector3(0f, 1.05f, 0f);

            // outer (empty) cylinder â€” slightly SMALLER radius than the red fill, so the red
            // shell covers it where HP is present and the empty core shows where it is missing
            GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outer.name = "Outer";
            UnityEngine.Object.DestroyImmediate(outer.GetComponent<CapsuleCollider>());
            outer.transform.SetParent(healthbar.transform, false);
            outer.transform.localScale = new Vector3(0.92f, 1f, 0.92f);
            outer.GetComponent<Renderer>().sharedMaterial = mats.EmptyGray;

            // red fill child â€” larger radius, scales down in height as HP drops
            GameObject red = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            red.name = "FillRed";
            UnityEngine.Object.DestroyImmediate(red.GetComponent<CapsuleCollider>());
            red.transform.SetParent(healthbar.transform, false);
            red.transform.localScale = new Vector3(1f, 1f, 1f);
            red.GetComponent<Renderer>().sharedMaterial = mats.Red;

            // solid collider so arrows/sword hits register
            CapsuleCollider col = healthbar.AddComponent<CapsuleCollider>();
            col.radius = 0.5f;
            col.height = 2f;
            col.center = Vector3.zero;

            NavMeshAgent agent = healthbar.AddComponent<NavMeshAgent>();
            agent.speed = 2.6f;
            agent.acceleration = 8f;
            agent.angularSpeed = 240f;
            agent.stoppingDistance = 0.2f;
            agent.radius = 0.5f;
            agent.height = 2f;
            agent.autoBraking = false;

            healthbar.AddComponent<StatusEffectSystem>();
            healthbar.AddComponent<Targetable>().SetKindForBootstrap(Targetable.Kind.Healthbar);
            healthbar.AddComponent<HealthbarEntity>();
            HealthbarCylinderVisual visual = healthbar.AddComponent<HealthbarCylinderVisual>();
            SetSerialized(visual, "redFill", red.transform);
            SetSerialized(visual, "outerFill", outer.transform);

            // NOTE: the numerical HP readout moved to the HUD (user request) â€” no world-space text here.

            return healthbar;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>World-space HP readout above an enemy's head, billboarded to the camera (user request).</summary>
        static void AddEnemyHpLabel(GameObject enemyRoot, float height)
        {
            // remove ALL stale labels left by previous runs — they stacked up across runs
            // (user report: several "40 / 40" texts over one skeleton). Recursive, because
            // earlier labels may sit nested under model children, not just the root.
            DestroyAllStaleHpLabels(enemyRoot.transform);

            GameObject labelGo = CreateUiObject("HPLabel");
            labelGo.transform.SetParent(enemyRoot.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, height, 0f);

            TextMeshPro tmp = labelGo.AddComponent<TextMeshPro>();
            tmp.text = "40 / 40";
            tmp.fontSize = 7f; // smaller still (user request)
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap; // guarantee a single line
            tmp.rectTransform.sizeDelta = new Vector2(1.1f, 0.3f);
            try { if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset; } catch { }

            EnemyHealthLabel hpLabel = labelGo.AddComponent<EnemyHealthLabel>();
            hpLabel.label = tmp;
        }

        static void DestroyAllStaleHpLabels(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name == "HPLabel")
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                else
                    DestroyAllStaleHpLabels(child);
            }
        }

        static void EnsureComponent<T>(GameObject go, Action<T> configure) where T : Component        {
            T component = go.GetComponent<T>();
            if (component == null) component = go.AddComponent<T>();
            configure?.Invoke(component);
        }

        static void SetSerialized(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            if (target == null) { Debug.LogWarning($"[Capistrano] Cannot set '{property}' â€” target is null"); return; }
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning($"[Capistrano] Field '{property}' not found on {target.GetType().Name}");
        }

        static void SetSerializedFloat(UnityEngine.Object target, string property, float value)
        {
            if (target == null) { Debug.LogWarning($"[Capistrano] Cannot set '{property}' — target is null"); return; }
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning($"[Capistrano] Float field '{property}' not found on {target.GetType().Name}");
        }

        static void SetSerializedArray(UnityEngine.Object target, string property, UnityEngine.Object[] values)
        {
            if (target == null) { Debug.LogWarning($"[Capistrano] Cannot set '{property}' â€” target is null"); return; }
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning($"[Capistrano] Array field '{property}' not found on {target.GetType().Name}");
        }
    }

    /// <summary>Editor-time helper so the bootstrap can set Targetable.kind without exposing it.</summary>
    public static class TargetableBootstrapExtensions
    {
        public static void SetKindForBootstrap(this Targetable targetable, Targetable.Kind kind)
        {
            SerializedObject so = new SerializedObject(targetable);
            SerializedProperty prop = so.FindProperty("kind");
            if (prop != null)
            {
                prop.enumValueIndex = (int)kind;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
