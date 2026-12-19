using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DieAgain.EditorTools
{
    /// <summary>
    /// Menu: Die Again > Build Prefabs and Demo Scenes.
    /// Imports the pixel art in Assets/DieAgain/Art, builds prefabs for every level object, a main menu,
    /// three playable chambers and an ending, and registers the scenes in Build Settings.
    /// Re-running it overwrites the generated prefabs and scenes.
    /// </summary>
    public static class DieAgainSceneBuilder
    {
        private const string Root = "Assets/DieAgain";
        private const string ArtDir = Root + "/Art";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const float PixelsPerUnit = 16f;

        private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        private static readonly Color Background = new Color(0.05f, 0.06f, 0.09f);
        private static readonly Color LabelColor = new Color(0.75f, 0.92f, 1f, 0.95f);
        private static readonly Color LabelDim = new Color(0.75f, 0.92f, 1f, 0.6f);
        private static readonly Color LabelStep = new Color(1f, 0.85f, 0.35f, 1f);

        [MenuItem("Die Again/Build Prefabs and Demo Scenes", priority = 0)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            ImportArt();
            BuildPrefabs();

            string menu = BuildMainMenu();
            string c1 = BuildChamber01();
            string c2 = BuildChamber02();
            string c3 = BuildChamber03();
            string ending = BuildEnding();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(menu, true),
                new EditorBuildSettingsScene(c1, true),
                new EditorBuildSettingsScene(c2, true),
                new EditorBuildSettingsScene(c3, true),
                new EditorBuildSettingsScene(ending, true)
            };

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(menu);
            EditorUtility.DisplayDialog("Die Again",
                "Built prefabs and 5 scenes (MainMenu, Chamber_01, Chamber_02, Chamber_03, Ending) and added them to Build Settings.\n\nPress Play in MainMenu.",
                "OK");
        }

        [MenuItem("Die Again/Build Prefabs Only", priority = 1)]
        public static void BuildPrefabsOnly()
        {
            EnsureFolders();
            ImportArt();
            BuildPrefabs();
            AssetDatabase.SaveAssets();
        }

        // ================================================================== assets

        private static void EnsureFolders()
        {
            foreach (var dir in new[] { ArtDir, PrefabDir, SceneDir })
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            AssetDatabase.Refresh();
        }

        /// <summary>Pixel-art import settings: 16 px per unit, no filtering, no compression, full-rect meshes for tiling.</summary>
        private static void ImportArt()
        {
            foreach (var file in Directory.GetFiles(ArtDir, "*.png"))
            {
                string path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            var vignette = AssetImporter.GetAtPath(Root + "/Resources/DieAgain/vignette.png") as TextureImporter;
            if (vignette != null)
            {
                vignette.textureType = TextureImporterType.Default;
                vignette.alphaIsTransparency = true;
                vignette.mipmapEnabled = false;
                vignette.SaveAndReimport();
            }
        }

        private static Sprite S(string name)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{name}.png");
            if (sprite == null) Debug.LogError($"Die Again builder: missing sprite Art/{name}.png");
            return sprite;
        }

        private static Sprite[] Frames(params string[] names)
        {
            var list = new Sprite[names.Length];
            for (int i = 0; i < names.Length; i++) list[i] = S(names[i]);
            return list;
        }

        // ================================================================== prefabs

        private static void BuildPrefabs()
        {
            Prefabs.Clear();

            // Player: animated test subject
            {
                var go = new GameObject("Player") { tag = "Player" };
                var vis = AddVisual(go, S("player_idle_0"), 10);
                var rb = go.AddComponent<Rigidbody2D>();
                rb.freezeRotation = true;
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.7f, 0.95f);
                col.offset = new Vector2(0f, -0.025f);
                var pc = go.AddComponent<PlayerController>(); // adds state machine, death handler, recorder, ability
                Set(pc, ("baseColor", Color.white));

                var anim = go.AddComponent<CharacterAnimator>();
                anim.target = vis;
                anim.idle = Frames("player_idle_0", "player_idle_1");
                anim.run = Frames("player_run_0", "player_run_1", "player_run_2", "player_run_3");
                anim.jump = Frames("player_jump_0");
                anim.fall = Frames("player_fall_0");
                anim.ghostIdle = Frames("ghost_idle_0", "ghost_idle_1");
                anim.ghostRun = Frames("ghost_run_0", "ghost_run_1", "ghost_run_2", "ghost_run_3");
                anim.ghostJump = Frames("ghost_jump_0");
                anim.ghostFall = Frames("ghost_fall_0");
                Save(go, "Player");
            }

            Save(TiledBlock("Floor", S("tile_floor"), 0), "Floor");
            Save(TiledBlock("Wall", S("tile_wall"), 0), "Wall");

            // Hazards
            {
                var go = TiledTrigger("Hazard_Spikes", S("spikes"), 4);
                SetHazard(go, DeathCause.Spikes, HazardShape.Area, false);
                Save(go, "Hazard_Spikes");
            }
            {
                var go = TiledTrigger("Hazard_Electric", S("electric_0"), 4);
                Animate(go, Frames("electric_0", "electric_1", "electric_2"), 14f);
                SetHazard(go, DeathCause.Electric, HazardShape.Area, true);
                Save(go, "Hazard_Electric");
            }
            {
                var go = TiledTrigger("Hazard_Fire", S("fire_0"), 4);
                Animate(go, Frames("fire_0", "fire_1", "fire_2"), 10f);
                SetHazard(go, DeathCause.Fire, HazardShape.Area, false);
                Save(go, "Hazard_Fire");
            }
            {
                var go = new GameObject("Hazard_Laser");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = S("laser_emitter");
                sr.sortingOrder = 4;
                var hz = go.AddComponent<Hazard>();
                Set(hz, ("cause", DeathCause.Laser), ("shape", HazardShape.Laser));
                Save(go, "Hazard_Laser");
            }

            // Switches
            {
                var go = TiledTrigger("Switch_PressurePlate", S("plate"), 5);
                Set(go.AddComponent<Switch>(), ("type", SwitchType.PressurePlate));
                Save(go, "Switch_PressurePlate");
            }
            {
                var go = new GameObject("Switch_Button");
                AddVisual(go, S("button"), 3);
                var col = go.AddComponent<BoxCollider2D>();
                col.size = Vector2.one;
                col.isTrigger = true;
                Set(go.AddComponent<Switch>(), ("type", SwitchType.Button),
                    ("offColor", new Color(1f, 0.55f, 0.55f)), ("onColor", new Color(0.55f, 1f, 0.65f)));
                Save(go, "Switch_Button");
            }
            {
                var go = new GameObject("Switch_Terminal");
                AddVisual(go, S("terminal"), 3);
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1f, 1.5f);
                col.isTrigger = true;
                Set(go.AddComponent<Switch>(), ("type", SwitchType.PoweredTerminal));
                Save(go, "Switch_Terminal");
            }

            // Door
            {
                var go = new GameObject("Door");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = S("door");
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = Vector2.one;
                sr.sortingOrder = 3;
                go.AddComponent<BoxCollider2D>().size = Vector2.one;
                Set(go.AddComponent<Door>(), ("closedColor", Color.white), ("openColor", new Color(1f, 1f, 1f, 0.12f)));
                Save(go, "Door");
            }

            // Checkpoint (pivot at floor level)
            {
                var go = new GameObject("Checkpoint");
                var vis = AddVisual(go, S("checkpoint"), 2);
                vis.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1f, 2f);
                col.offset = new Vector2(0f, 1f);
                col.isTrigger = true;
                Set(go.AddComponent<Checkpoint>(), ("inactiveColor", new Color(0.55f, 0.55f, 0.6f)),
                    ("activeColor", new Color(0.55f, 1f, 0.9f)));
                Save(go, "Checkpoint");
            }

            // Level exit (pivot at floor level)
            {
                var go = new GameObject("LevelExit");
                var vis = AddVisual(go, S("exit"), 1);
                vis.transform.localPosition = new Vector3(0f, 1f, 0f);
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1.2f, 2f);
                col.offset = new Vector2(0f, 1f);
                col.isTrigger = true;
                Set(go.AddComponent<LevelExit>(), ("lockedColor", new Color(1f, 0.55f, 0.55f)), ("readyColor", Color.white));
                Save(go, "LevelExit");
            }

            // Security robot
            {
                var go = new GameObject("SecurityEnemy");
                var vis = AddVisual(go, S("enemy_0"), 9);
                go.AddComponent<Rigidbody2D>();
                go.AddComponent<BoxCollider2D>().size = new Vector2(0.8f, 0.9f);
                Set(go.AddComponent<SecurityEnemy>(),
                    ("patrolColor", Color.white), ("alertColor", new Color(1f, 0.9f, 0.45f)),
                    ("chaseColor", new Color(1f, 0.5f, 0.5f)), ("distractedColor", new Color(0.75f, 0.7f, 1f)));
                var anim = go.AddComponent<CharacterAnimator>();
                anim.target = vis;
                anim.idle = Frames("enemy_0", "enemy_1");
                anim.run = Frames("enemy_0", "enemy_1");
                anim.idleFps = 3f;
                anim.runFps = 8f;
                Save(go, "SecurityEnemy");
            }

            // Secret data chip
            {
                var go = new GameObject("Secret");
                AddVisual(go, S("secret"), 6);
                go.AddComponent<BoxCollider2D>().size = new Vector2(0.6f, 0.6f);
                go.AddComponent<Secret>();
                Save(go, "Secret");
            }

            // Moving platform
            {
                var go = new GameObject("MovingPlatform");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = S("platform");
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(1f, 0.5f);
                sr.sortingOrder = 2;
                go.AddComponent<BoxCollider2D>().size = new Vector2(1f, 0.5f);
                go.AddComponent<Rigidbody2D>();
                go.AddComponent<MovingPlatform>();
                Save(go, "MovingPlatform");
            }

            // Security sensor (emitter on the floor, beam up)
            {
                var go = new GameObject("SecuritySensor");
                AddVisual(go, S("sensor"), 5);
                go.AddComponent<SecuritySensor>();
                Save(go, "SecuritySensor");
            }

            // Terminal message trigger (invisible)
            {
                var go = new GameObject("TerminalSign");
                go.AddComponent<BoxCollider2D>().isTrigger = true;
                go.AddComponent<TerminalSign>();
                Save(go, "TerminalSign");
            }
        }

        private static GameObject TiledBlock(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = Vector2.one;
            sr.sortingOrder = order;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
            return go;
        }

        private static GameObject TiledTrigger(string name, Sprite sprite, int order)
        {
            var go = TiledBlock(name, sprite, order);
            go.GetComponent<BoxCollider2D>().isTrigger = true;
            return go;
        }

        private static void SetHazard(GameObject go, DeathCause cause, HazardShape shape, bool timed)
        {
            var hz = go.AddComponent<Hazard>();
            Set(hz, ("cause", cause), ("shape", shape), ("timed", timed),
                ("useCauseColor", false), ("activeColor", Color.white));
        }

        private static void Animate(GameObject go, Sprite[] frames, float fps)
        {
            var anim = go.AddComponent<SpriteAnimator>();
            anim.target = go.GetComponent<SpriteRenderer>();
            anim.frames = frames;
            anim.fps = fps;
        }

        private static SpriteRenderer AddVisual(GameObject parent, Sprite sprite, int order)
        {
            var vis = new GameObject("Visual");
            vis.transform.SetParent(parent.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static void Save(GameObject go, string name)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            var asset = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            Prefabs[name] = asset;
        }

        // ================================================================== scene helpers

        private static Scene NewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.transform.position = new Vector3(0f, 2f, -10f);
            var c = cam.AddComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = 6f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Background;
            cam.AddComponent<AudioListener>();
            AddGlobalLight2DIfUrp();
            return scene;
        }

        /// <summary>
        /// URP 2D projects render lit sprites dark without a light, so add a Global Light 2D when URP is installed.
        /// Uses reflection so the script still compiles in Built-in render pipeline projects.
        /// </summary>
        private static void AddGlobalLight2DIfUrp()
        {
            System.Type lightType = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                lightType = asm.GetType("UnityEngine.Rendering.Universal.Light2D");
                if (lightType != null) break;
            }
            if (lightType == null) return;
            var go = new GameObject("Global Light 2D");
            var light = go.AddComponent(lightType);
            var prop = lightType.GetProperty("lightType");
            if (prop != null && prop.CanWrite)
            {
                var global = System.Enum.Parse(prop.PropertyType, "Global");
                prop.SetValue(light, global);
            }
        }

        /// <summary>Two parallax layers of the lab interior behind the chamber.</summary>
        private static void Backdrop(float minX, float maxX)
        {
            float width = (maxX - minX) + 40f;
            float cx = (minX + maxX) * 0.5f;

            var far = new GameObject("BG_Far");
            far.transform.position = new Vector3(cx, 3f, 0f);
            var farSr = far.AddComponent<SpriteRenderer>();
            farSr.sprite = S("bg_far");
            farSr.drawMode = SpriteDrawMode.Tiled;
            farSr.size = new Vector2(width, 32f);
            farSr.sortingOrder = -100;
            farSr.color = new Color(0.85f, 0.88f, 1f);
            var p1 = far.AddComponent<ParallaxBackground>();
            p1.factorX = 0.85f;
            p1.factorY = 0.95f;

            var mid = new GameObject("BG_Mid");
            mid.transform.position = new Vector3(cx, 1f, 0f);
            var midSr = mid.AddComponent<SpriteRenderer>();
            midSr.sprite = S("bg_mid");
            midSr.drawMode = SpriteDrawMode.Tiled;
            midSr.size = new Vector2(width, 8f);
            midSr.sortingOrder = -90;
            var p2 = mid.AddComponent<ParallaxBackground>();
            p2.factorX = 0.55f;
            p2.factorY = 0.8f;
        }

        private static GameObject Spawn(string prefab, Vector2 position, Transform parent, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs[prefab]);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            if (name != null) go.name = name;
            return go;
        }

        /// <summary>Spawns a prefab covering the rectangle min..max. Tiled sprites are resized, others scaled.</summary>
        private static GameObject SpawnRect(string prefab, Vector2 min, Vector2 max, Transform parent, string name = null)
        {
            var go = Spawn(prefab, (min + max) * 0.5f, parent, name);
            Vector2 size = max - min;
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr != null && sr.drawMode != SpriteDrawMode.Simple)
            {
                sr.size = size;
                foreach (var bc in go.GetComponents<BoxCollider2D>()) bc.size = size;
            }
            else
            {
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
            return go;
        }

        /// <summary>Solid floor block with a bright trim on top.</summary>
        private static GameObject Floor(Vector2 min, Vector2 max, Transform parent, string name = "Floor")
        {
            var go = SpawnRect("Floor", min, max, parent, name);
            Trim(go.transform, "tile_floor_top", new Vector2((min.x + max.x) * 0.5f, max.y - 0.125f), max.x - min.x);
            return go;
        }

        private static GameObject Wall(Vector2 min, Vector2 max, Transform parent, string name = "Wall")
        {
            return SpawnRect("Wall", min, max, parent, name);
        }

        private static GameObject Ceiling(Vector2 min, Vector2 max, Transform parent)
        {
            var go = SpawnRect("Wall", min, max, parent, "Ceiling");
            Trim(go.transform, "tile_ceiling_trim", new Vector2((min.x + max.x) * 0.5f, min.y + 0.125f), max.x - min.x);
            return go;
        }

        private static void Trim(Transform parent, string sprite, Vector2 center, float width)
        {
            var trim = new GameObject("Trim");
            trim.transform.SetParent(parent, true);
            trim.transform.position = center;
            var sr = trim.AddComponent<SpriteRenderer>();
            sr.sprite = S(sprite);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(width, 0.25f);
            sr.sortingOrder = 1;
        }

        /// <summary>Text painted in the world, used to explain each puzzle during the presentation.</summary>
        private static void Label(Transform parent, string text, Vector2 position, Color color, float size = 0.055f)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Compat.UIFont;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            if (tm.font != null) mr.sharedMaterial = tm.font.material;
            mr.sortingOrder = 8;
        }

        private static void Sign(Vector2 min, Vector2 max, Transform parent, string message, float duration = 4f)
        {
            var go = SpawnRect("TerminalSign", min, max, parent, "Sign");
            Set(go.GetComponent<TerminalSign>(), ("message", message), ("duration", duration));
        }

        private static LevelConfig Systems(Vector2 spawn, float minX, float maxX)
        {
            var spawnPoint = new GameObject("PlayerSpawn");
            spawnPoint.transform.position = spawn;

            var player = Spawn("Player", spawn, null, "Player");

            var cam = GameObject.FindWithTag("MainCamera");
            var follow = cam.AddComponent<CameraFollow>();
            follow.target = player.transform;
            cam.transform.position = new Vector3(spawn.x + 2f, spawn.y + 1.5f, -10f);

            var systems = new GameObject("LevelSystems");
            systems.AddComponent<HUDController>();
            systems.AddComponent<LevelStats>();
            systems.AddComponent<CorruptionEffects>();

            Backdrop(minX, maxX);

            var cfgGo = new GameObject("LevelConfig");
            var cfg = cfgGo.AddComponent<LevelConfig>();
            cfg.playerSpawn = spawnPoint.transform;
            cfg.cameraMinX = minX;
            cfg.cameraMaxX = maxX;
            cfg.killY = -8f;
            return cfg;
        }

        private static string SaveScene(Scene scene, string name)
        {
            string path = $"{SceneDir}/{name}.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ================================================================== menu and ending

        /// <summary>Lab backdrop with the test subject and two echoes standing on a floor, behind the menu UI.</summary>
        private static void MenuStage()
        {
            Backdrop(-12f, 12f);
            var stage = new GameObject("Stage").transform;
            Floor(new Vector2(-14f, -9f), new Vector2(14f, -5f), stage);

            var player = new GameObject("TitleSubject");
            player.transform.position = new Vector3(0f, -4f, 0f);
            player.transform.localScale = new Vector3(2f, 2f, 1f);
            var sr = player.AddComponent<SpriteRenderer>();
            sr.sprite = S("player_idle_0");
            sr.sortingOrder = 10;
            Animate(player, Frames("player_idle_0", "player_idle_1"), 2.5f);

            for (int i = 0; i < 2; i++)
            {
                var echo = new GameObject("TitleEcho");
                echo.transform.position = new Vector3(i == 0 ? -2.4f : 2.4f, -4f, 0f);
                echo.transform.localScale = new Vector3(i == 0 ? 2f : -2f, 2f, 1f);
                var esr = echo.AddComponent<SpriteRenderer>();
                esr.sprite = S("ghost_idle_0");
                esr.color = new Color(0.35f, 0.9f, 1f, 0.45f);
                esr.sortingOrder = 9;
                Animate(echo, Frames("ghost_idle_0", "ghost_idle_1"), 2.5f);
            }
        }

        private static string BuildMainMenu()
        {
            var scene = NewScene();
            GameObject.FindWithTag("MainCamera").transform.position = new Vector3(0f, 0f, -10f);
            MenuStage();
            new GameObject("MainMenu").AddComponent<MainMenu>();
            return SaveScene(scene, "MainMenu");
        }

        private static string BuildEnding()
        {
            var scene = NewScene();
            GameObject.FindWithTag("MainCamera").transform.position = new Vector3(0f, 0f, -10f);
            MenuStage();
            new GameObject("Ending").AddComponent<EndingScreen>();
            return SaveScene(scene, "Ending");
        }

        // ================================================================== chambers

        /// <summary>
        /// Chamber 01: tutorial, built to be explained live in front of a class. Echoes are Static (they stay
        /// exactly where you died), there are no timers, and every step is labelled on the wall.
        /// 1. Move and jump.
        /// 2. An electrified pressure plate opens the door. Step on it: you die, your echo stays on the plate,
        ///    the door opens immediately.
        /// 3. A spike pit is too wide to jump. Die in it, then stand on your echo and jump across.
        /// </summary>
        private static string BuildChamber01()
        {
            var scene = NewScene();
            var level = new GameObject("Level").transform;

            Wall(new Vector2(-2f, -4f), new Vector2(-1f, 8f), level, "WallLeft");
            Ceiling(new Vector2(-2f, 7f), new Vector2(38f, 8f), level);
            Wall(new Vector2(37f, -4f), new Vector2(38f, 8f), level, "WallRight");
            Floor(new Vector2(-1f, -4f), new Vector2(22f, 0f), level, "FloorA");
            Floor(new Vector2(22f, -4f), new Vector2(28.5f, -2f), level, "PitFloor");
            Floor(new Vector2(28.5f, -4f), new Vector2(37f, 0f), level, "FloorB");

            // Step 0: movement
            Label(level, "A / D  TO MOVE        SPACE  TO JUMP", new Vector2(4f, 3.6f), LabelColor);
            Floor(new Vector2(6f, 0f), new Vector2(8f, 1f), level, "Step");

            // Step 1: electrified plate opens the door
            SpawnRect("Switch_PressurePlate", new Vector2(11f, 0f), new Vector2(13f, 0.25f), level, "Plate_A");
            var electric = SpawnRect("Hazard_Electric", new Vector2(11f, 0f), new Vector2(13f, 0.5f), level, "ElectricPlate");
            Set(electric.GetComponent<Hazard>(), ("timed", false));
            var doorA = SpawnRect("Door", new Vector2(16f, 0f), new Vector2(16.8f, 7f), level, "Door_A");
            Set(doorA.GetComponent<Door>(), ("requiredSwitchIds", new[] { "A" }));

            Label(level, "1.  STEP ON THE PLATE", new Vector2(12f, 4.2f), LabelStep, 0.07f);
            Label(level, "THE DOOR OPENS WHILE THE PLATE IS PRESSED.\nTHE PLATE WILL KILL YOU.\nYOUR ECHO STAYS ON IT.",
                new Vector2(12f, 2.7f), LabelDim, 0.045f);

            Spawn("Checkpoint", new Vector2(19f, 0f), level);

            // Step 2: pit too wide to jump
            SpawnRect("Hazard_Spikes", new Vector2(22f, -2f), new Vector2(28.5f, -1.5f), level, "Spikes");
            Label(level, "2.  TOO FAR TO JUMP", new Vector2(25.25f, 4.2f), LabelStep, 0.07f);
            Label(level, "FALL IN. YOUR ECHO BECOMES A PLATFORM.\nSTAND ON IT AND JUMP ACROSS.",
                new Vector2(25.25f, 2.9f), LabelDim, 0.045f);
            Spawn("Secret", new Vector2(25.25f, 1.4f), level);

            // Step 3: exit
            Label(level, "3.  REACH THE EXIT", new Vector2(33.5f, 4.2f), LabelStep, 0.07f);
            Spawn("LevelExit", new Vector2(33.5f, 0f), level);

            var cfg = Systems(new Vector2(1f, 0.5f), -2f, 38f);
            cfg.chamberTitle = "Chamber 01: First Death";
            cfg.deathBudget = 12;
            cfg.echoLimit = 3;
            cfg.echoMode = EchoMode.Static;
            cfg.echoesAreSolid = true;
            cfg.deathAbilitiesEnabled = false;

            return SaveScene(scene, "Chamber_01");
        }

        /// <summary>
        /// Chamber 02: echoes now replay your whole last life, and causes of death give abilities.
        /// 1. Dropping off the ledge lands you in a laser. Your echo then blocks the beam for the next life.
        /// 2. An electric strip grants Charged; a powered terminal past a security robot opens door T.
        /// 3. A fire wall can only be crossed with Heat Resistance, earned by dying in it.
        /// </summary>
        private static string BuildChamber02()
        {
            var scene = NewScene();
            var level = new GameObject("Level").transform;

            Wall(new Vector2(-2f, -4f), new Vector2(-1f, 8f), level, "WallLeft");
            Ceiling(new Vector2(-2f, 7f), new Vector2(40f, 8f), level);
            Wall(new Vector2(39f, -4f), new Vector2(40f, 8f), level, "WallRight");
            Floor(new Vector2(-1f, -4f), new Vector2(7f, 3f), level, "Ledge");
            Floor(new Vector2(7f, -4f), new Vector2(39f, 0f), level, "Corridor");

            Label(level, "IN THIS WING, ECHOES REPLAY YOUR WHOLE LAST LIFE", new Vector2(3f, 5.6f), LabelColor, 0.045f);

            // Puzzle 1: laser corridor under the ledge
            var laser = Spawn("Hazard_Laser", new Vector2(7.5f, 0.5f), level, "Laser");
            Set(laser.GetComponent<Hazard>(), ("laserDirection", Vector2.right), ("laserMaxDistance", 12f));
            Wall(new Vector2(14f, 0f), new Vector2(14.6f, 1f), level, "Pillar");
            Label(level, "1.  THE LASER STOPS AT THE FIRST BODY", new Vector2(10.5f, 4.6f), LabelStep, 0.055f);
            Label(level, "DROP IN ONCE. NEXT LIFE, LAND ON YOUR ECHO.", new Vector2(10.5f, 3.7f), LabelDim, 0.042f);
            Spawn("Secret", new Vector2(9.5f, 5.6f), level);

            Spawn("Checkpoint", new Vector2(16f, 0f), level);

            // Puzzle 2: charge, robot, terminal
            var strip = SpawnRect("Hazard_Electric", new Vector2(18f, 0f), new Vector2(19.5f, 0.5f), level, "ElectricStrip");
            Set(strip.GetComponent<Hazard>(), ("onDuration", 1.0f), ("offDuration", 1.6f));
            Label(level, "2.  DIE BY ELECTRICITY TO GET CHARGED", new Vector2(22.5f, 4.6f), LabelStep, 0.055f);
            Label(level, "A CHARGED BODY POWERS THE TERMINAL (PRESS E).\nJUMP OVER THE ROBOT.", new Vector2(22.5f, 3.5f), LabelDim, 0.042f);

            var enemy = Spawn("SecurityEnemy", new Vector2(25.5f, 0.45f), level);
            Set(enemy.GetComponent<SecurityEnemy>(),
                ("patrolDistance", 2f), ("chaseLimit", 3f), ("sightRange", 5f), ("startFacingRight", false));

            var terminal = Spawn("Switch_Terminal", new Vector2(29.8f, 0.75f), level, "Terminal_T");
            Set(terminal.GetComponent<Switch>(), ("switchId", "T"));
            var doorT = SpawnRect("Door", new Vector2(31f, 0f), new Vector2(31.8f, 7f), level, "Door_T");
            Set(doorT.GetComponent<Door>(), ("requiredSwitchIds", new[] { "T" }), ("stayOpenOnceOpened", true));

            Spawn("Checkpoint", new Vector2(33f, 0f), level);

            // Puzzle 3: fire wall
            SpawnRect("Hazard_Fire", new Vector2(34.5f, 0f), new Vector2(35.5f, 7f), level, "FireWall");
            Label(level, "3.  DIE IN FIRE, WALK THROUGH FIRE", new Vector2(35.5f, 4.6f), LabelStep, 0.05f);

            var exit = Spawn("LevelExit", new Vector2(37.3f, 0f), level);
            Set(exit.GetComponent<LevelExit>(), ("requiredDoors", new Object[] { doorT.GetComponent<Door>() }));

            var cfg = Systems(new Vector2(1f, 3.5f), -2f, 40f);
            cfg.chamberTitle = "Chamber 02: Residual Charge";
            cfg.deathBudget = 12;
            cfg.echoLimit = 3;
            cfg.echoMode = EchoMode.Replay;
            cfg.echoesAreSolid = true;

            return SaveScene(scene, "Chamber_02");
        }

        /// <summary>
        /// Chamber 03: static echoes, a security sensor and a timed lift.
        /// 1. A floor sensor seals the door for the rest of the life if it sees you. Die on the electric pad
        ///    over it and your echo blinds the sensor for every later life.
        /// 2. A timed button starts a lift across a spike pit. Ride across before time runs out.
        /// </summary>
        private static string BuildChamber03()
        {
            var scene = NewScene();
            var level = new GameObject("Level").transform;

            Wall(new Vector2(-2f, -4f), new Vector2(-1f, 8f), level, "WallLeft");
            Ceiling(new Vector2(-2f, 7f), new Vector2(40f, 8f), level);
            Wall(new Vector2(39f, -4f), new Vector2(40f, 8f), level, "WallRight");
            Floor(new Vector2(-1f, -4f), new Vector2(18f, 0f), level, "FloorA");
            Floor(new Vector2(18f, -4f), new Vector2(30f, -3f), level, "PitFloor");
            Floor(new Vector2(30f, -4f), new Vector2(39f, 0f), level, "FloorB");

            Label(level, "ECHOES IN THIS WING STAY WHERE THEY FALL", new Vector2(3f, 5.6f), LabelColor, 0.045f);

            // Puzzle 1: sensor lockdown
            Spawn("SecuritySensor", new Vector2(7f, 0.125f), level, "Sensor");
            var pad = SpawnRect("Hazard_Electric", new Vector2(6.6f, 0f), new Vector2(7.4f, 0.5f), level, "ElectricPad");
            Set(pad.GetComponent<Hazard>(), ("onDuration", 1.0f), ("offDuration", 2.0f));
            var doorS = SpawnRect("Door", new Vector2(11f, 0f), new Vector2(11.8f, 7f), level, "Door_Lockdown");
            Set(doorS.GetComponent<Door>(), ("requiredSwitchIds", new string[0]), ("blockedBySwitchIds", new[] { "ALARM" }));
            Label(level, "1.  IF THE SENSOR SEES YOU, THE DOOR LOCKS", new Vector2(7f, 4.6f), LabelStep, 0.05f);
            Label(level, "DIE ON THE PAD. YOUR ECHO BLINDS THE SENSOR.", new Vector2(7f, 3.7f), LabelDim, 0.042f);

            Spawn("Checkpoint", new Vector2(13.5f, 0f), level);

            // Puzzle 2: timed button and lift
            var button = Spawn("Switch_Button", new Vector2(15.7f, 0.5f), level, "Button_M");
            Set(button.GetComponent<Switch>(), ("switchId", "M"), ("autoReleaseAfter", 6f));
            var lift = SpawnRect("MovingPlatform", new Vector2(18.2f, -0.5f), new Vector2(21.2f, 0f), level, "Lift");
            Set(lift.GetComponent<MovingPlatform>(), ("mode", MovingPlatform.Mode.WhileSwitchActive),
                ("travel", new Vector2(8.6f, 0f)), ("speed", 3.2f), ("switchId", "M"));
            SpawnRect("Hazard_Spikes", new Vector2(18f, -3f), new Vector2(30f, -2.5f), level, "Spikes");
            Label(level, "2.  PRESS E. THE LIFT RUNS FOR 6 SECONDS", new Vector2(22f, 4.6f), LabelStep, 0.05f);
            Spawn("Secret", new Vector2(24f, 3.2f), level);

            Label(level, "EXIT PROTOCOL", new Vector2(36.5f, 4.2f), LabelStep, 0.06f);
            Sign(new Vector2(31f, 0f), new Vector2(33f, 4f), level,
                "EXIT PROTOCOL ACCEPTED. THE FACILITY WILL KEEP THE OTHERS.");
            Spawn("LevelExit", new Vector2(36.5f, 0f), level);

            var cfg = Systems(new Vector2(1f, 0.5f), -2f, 40f);
            cfg.chamberTitle = "Chamber 03: Exit Protocol";
            cfg.deathBudget = 10;
            cfg.echoLimit = 2;
            cfg.echoMode = EchoMode.Static;
            cfg.echoesAreSolid = true;

            return SaveScene(scene, "Chamber_03");
        }

        // ================================================================== serialized field helper

        /// <summary>Sets private [SerializeField] values the same way the Inspector does.</summary>
        private static void Set(Object target, params (string name, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                var p = so.FindProperty(name);
                if (p == null)
                {
                    Debug.LogError($"Die Again builder: no field '{name}' on {target.GetType().Name}");
                    continue;
                }

                switch (value)
                {
                    case bool b: p.boolValue = b; break;
                    case int i: p.intValue = i; break;
                    case float f: p.floatValue = f; break;
                    case string s: p.stringValue = s; break;
                    case Vector2 v: p.vector2Value = v; break;
                    case Color c: p.colorValue = c; break;
                    case System.Enum e: p.enumValueIndex = System.Convert.ToInt32(e); break;
                    case string[] arr:
                        p.arraySize = arr.Length;
                        for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).stringValue = arr[k];
                        break;
                    case Object[] objs:
                        p.arraySize = objs.Length;
                        for (int k = 0; k < objs.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = objs[k];
                        break;
                    case Object o: p.objectReferenceValue = o; break;
                    default:
                        Debug.LogError($"Die Again builder: unsupported value type for '{name}'");
                        break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
