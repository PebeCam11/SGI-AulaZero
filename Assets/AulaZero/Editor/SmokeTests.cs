using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Posture = AulaZero.HandSimulator.Posture;

namespace AulaZero.EditorTests
{
    /// <summary>
    /// Pruebas de humo del juego en Play, sin gafas: menú SGI, una por área o todas. En modo batch:
    /// Unity -batchmode -projectPath . -executeMethod AulaZero.EditorTests.SmokeTests.RunAll
    /// Los resultados salen en la consola y en el log con [PRUEBA].
    /// </summary>
    [InitializeOnLoad]
    public static class SmokeTests
    {
        const string ScenePath = "Assets/AulaZero/AulaZero.unity";
        const string PendingKey = "AulaZero.Pruebas";
        const float FrameSeconds = 1f / 60f;
        const double MaxSeconds = 900;

        static readonly (string name, Func<IEnumerator<float>> run)[] s_Areas =
        {
            ("Sala", Room), ("Manos", Hands), ("Partida", Game), ("Poderes", PowersArea), ("Zombis", Zombies),
            ("Gore", Gore), ("Menú", Menu), ("Sonido y rendimiento", SoundAndPerformance),
        };

        static IEnumerator<float> s_Run;
        static double s_Started;
        static float s_WaitUntil;
        static bool s_Stepping;
        static int s_Passed;
        static readonly List<string> s_Failures = new();

        // ---------------------------------------------------------------- menú

        [MenuItem("SGI/Pruebas/Todas", priority = 0)]
        public static void RunAll() => Launch("*");
        [MenuItem("SGI/Pruebas/Sala", priority = 20)] static void RunRoom() => Launch("Sala");
        [MenuItem("SGI/Pruebas/Manos", priority = 21)] static void RunHands() => Launch("Manos");
        [MenuItem("SGI/Pruebas/Partida", priority = 22)] static void RunGame() => Launch("Partida");
        [MenuItem("SGI/Pruebas/Poderes", priority = 23)] static void RunPowers() => Launch("Poderes");
        [MenuItem("SGI/Pruebas/Zombis", priority = 24)] static void RunZombies() => Launch("Zombis");
        [MenuItem("SGI/Pruebas/Gore", priority = 25)] static void RunGore() => Launch("Gore");
        [MenuItem("SGI/Pruebas/Menú", priority = 26)] static void RunMenu() => Launch("Menú");
        [MenuItem("SGI/Pruebas/Sonido y rendimiento", priority = 27)] static void RunSound() => Launch("Sonido y rendimiento");

        static void Launch(string area)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PRUEBA] Sal de Play antes de lanzar las pruebas.");
                return;
            }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetString(PendingKey, area);
            EditorApplication.EnterPlaymode();
        }

        // ---------------------------------------------------------------- ejecución

        static SmokeTests() => EditorApplication.update += Update;

        static void Update()
        {
            if (!EditorApplication.isPlaying || s_Stepping) return;
            string pending = SessionState.GetString(PendingKey, "");
            if (pending == "") return;
            try
            {
                if (s_Run == null)
                {
                    s_Run = Everything(pending);
                    s_Started = EditorApplication.timeSinceStartup;
                    (s_Passed, s_WaitUntil) = (0, 0f);
                    s_Failures.Clear();
                }
                // Fotogramas de duración fija, paso a paso: mismo resultado en cualquier equipo y en modo batch
                Time.captureDeltaTime = FrameSeconds;
                for (int i = 0; i < 4; i++)
                {
                    s_Stepping = true;
                    EditorApplication.isPaused = true;
                    EditorApplication.Step();
                    s_Stepping = false;
                    if (EditorApplication.timeSinceStartup - s_Started > MaxSeconds) throw new TimeoutException("las pruebas tardan demasiado");
                    if (Time.frameCount < s_WaitUntil) continue;
                    if (!s_Run.MoveNext())
                    {
                        Finish();
                        return;
                    }
                    s_WaitUntil = Time.frameCount + s_Run.Current / FrameSeconds;
                }
            }
            catch (Exception e)
            {
                s_Stepping = false;
                Debug.LogException(e);
                s_Failures.Add(e.Message);
                Finish();
            }
        }

        static void Finish()
        {
            SessionState.EraseString(PendingKey);
            s_Run = null;
            Time.captureDeltaTime = 0f;
            string summary = $"[PRUEBA] {s_Passed} bien, {s_Failures.Count} mal" + (s_Failures.Count > 0 ? ":\n- " + string.Join("\n- ", s_Failures) : ".");
            if (s_Failures.Count > 0) Debug.LogError(summary); else Debug.Log(summary);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(s_Failures.Count > 0 ? 1 : 0);
                return;
            }
            EditorApplication.isPaused = false;
            EditorApplication.ExitPlaymode();
        }

        static IEnumerator<float> Everything(string area)
        {
            float limit = Time.time + 60f;
            while (!RoomModel.IsReady && Time.time < limit) yield return 0f;
            if (!RoomModel.IsReady) throw new Exception("no se ha cargado la sala");
            yield return 0.3f;
            foreach (var (name, run) in s_Areas)
            {
                if (area != "*" && area != name) continue;
                Debug.Log($"[PRUEBA] ---- {name}");
                Calm();
                var steps = run();
                while (steps.MoveNext()) yield return steps.Current;
                Settings.RestoreDefaults();
            }
        }

        static void Check(string what, bool ok, object detail = null)
        {
            string line = detail == null ? what : $"{what} ({detail})";
            if (ok) s_Passed++; else s_Failures.Add(line);
            Debug.Log($"[PRUEBA] {(ok ? "BIEN" : "MAL")}  {line}");
        }

        // ---------------------------------------------------------------- ayudas

        static GameSettings Settings => GameSettings.Instance;
        static GameDirector Director => Object.FindAnyObjectByType<GameDirector>();
        static ZombieSpawner Spawner => Object.FindAnyObjectByType<ZombieSpawner>();
        static PortalManager Portals => Object.FindAnyObjectByType<PortalManager>();
        static Transform Head => Camera.main.transform;

        /// <summary>Estado de partida conocido, sin zombis que salgan solos.</summary>
        static void Calm()
        {
            Settings.RestoreDefaults();
            Settings.adaptivePerformance = false;
            Settings.volume = 0f;
            Settings.zombieDamage = 0f;
            Settings.hideChance = 0f;
            HandSimulator.HoldBeam = HandSimulator.HoldShield = HandSimulator.HoldUltimate = HandSimulator.Click = false;
            HandSimulator.AimAt = HandSimulator.TouchAt = null;
            HandSimulator.SetPosture(true, Posture.Relaxed);
            HandSimulator.SetPosture(false, Posture.Pistol);
            Settings.NotifyChanged();
        }

        /// <summary>Partida libre en la que no sale nadie hasta que lo pide la prueba.</summary>
        static void BeginQuiet()
        {
            Settings.firstZombieDelay = 1000f;
            Director.Begin(GameMode.Free);
        }

        static void Look(Vector3 point) =>
            Object.FindAnyObjectByType<OVRCameraRig>().transform.rotation = Quaternion.LookRotation(point - Head.position);

        static void StandAt(Vector3 floor)
        {
            var rig = Object.FindAnyObjectByType<OVRCameraRig>().transform;
            rig.position = new Vector3(floor.x, RoomModel.FloorY + Settings.eyeHeight, floor.z);
        }

        /// <summary>Espera en tiempo real: el menú no sigue el tiempo del juego.</summary>
        static IEnumerator<float> Real(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return 0f;
        }

        static IEnumerator<float> Until(Func<bool> done, float seconds)
        {
            float end = Time.time + seconds;
            while (!done() && Time.time < end) yield return 0f;
        }

        /// <summary>Gira al jugador hacia donde haya más sitio libre. Devuelve la dirección y los metros.</summary>
        static (Vector3 way, float free) FaceOpenSpace()
        {
            var best = (way: Vector3.forward, free: 0f);
            for (int i = 0; i < 72; i++)
            {
                var way = Quaternion.Euler(0f, i * 5f, 0f) * Vector3.forward;
                float free = 10f;
                foreach (float height in new[] { 0.5f, 0.9f, 1.4f })
                    if (RoomHit.TryCast(new Ray(Player.FloorPosition + Vector3.up * height, way), 10f, out var hit)) free = Mathf.Min(free, hit.distance);
                if (free > best.free) best = (way, free);
            }
            Look(Head.position + best.way);
            return best;
        }

        static Zombie Spawn(ZombieType type, Vector3 position, bool boss = false)
        {
            position.y = RoomModel.FloorY;
            return Spawner.SpawnAt(new ZombieOrder { type = type, boss = boss }, position);
        }

        static bool InsideFurniture(Vector3 point) => RoomModel.Furniture.Any(item =>
        {
            var local = item.Transform.InverseTransformPoint(point) - item.Transform.InverseTransformPoint(item.Center);
            return Mathf.Abs(local.x) < item.Size.x * 0.5f && Mathf.Abs(local.y) < item.Size.y * 0.5f && Mathf.Abs(local.z) < item.Size.z * 0.5f;
        });

        // ---------------------------------------------------------------- áreas

        static IEnumerator<float> Room()
        {
            var view = Object.FindAnyObjectByType<RoomDebugView>();
            bool scanned = RoomModel.ScanMesh != null;
            Check("la sala trae malla", scanned || Settings.testScan < 0, scanned ? $"{RoomModel.ScanMesh.GetIndexCount(0) / 3} triángulos" : "sin malla");
            var wait = Real(1.5f);
            while (wait.MoveNext()) yield return 0f;
            Check("la malla no se ve al pulsar Play", !view.IsVisible && view.MeshAlpha == 0f &&
                view.scanMesh.EffectMeshObjects.Values.All(m => !m.effectMeshGO.GetComponent<MeshRenderer>().enabled));
            Settings.roomView = RoomViewMode.Full;
            Settings.NotifyChanged();
            wait = Real(1.2f);
            while (wait.MoveNext()) yield return 0f;
            Check("se puede mostrar", view.IsVisible && view.MeshAlpha > 0.8f, $"visibilidad {view.MeshAlpha:0.00}");
            if (scanned)
            {
                var mesh = view.scanMesh.EffectMeshObjects.Values.First().effectMeshGO.GetComponent<MeshRenderer>();
                Check("la malla se dibuja con su material", mesh.enabled && mesh.sharedMaterial.shader.name == "AulaZero/MallaAula", mesh.sharedMaterial.shader.name);
            }
            Check("planos y muebles", RoomModel.Floor != null && RoomModel.Furniture.Any(), $"{RoomModel.Surfaces.Count}");
            Check("rutas", RoomNavMesh.IsReady);
            Check("portales", Portals.Count > 0, Portals.Count);
            Check("todos a ras de suelo", Portals.Portals.All(p => Mathf.Abs(p.Base.y - RoomModel.FloorY) < 0.01f));
            Check("oclusión", Object.FindAnyObjectByType<Occlusion>().OccluderCount > 0);
            Settings.roomView = RoomViewMode.Hidden;
            Settings.NotifyChanged();
            yield return 0f;
            Check("se puede ocultar", !view.IsVisible);
            Settings.roomView = RoomViewMode.Labels;
            Settings.NotifyChanged();
            yield return 0f;
            Check("nombres de los muebles", view.GetComponentInParent<Transform>() != null &&
                Object.FindObjectsByType<TextMesh>().Any(t => t.name.StartsWith("Etiqueta")));
            Settings.roomView = RoomViewMode.Full;
            Settings.NotifyChanged();
            BeginQuiet();
            wait = Real(1.2f);
            while (wait.MoveNext()) yield return 0f;
            Check("en la partida se sigue viendo, más suave", view.IsVisible && Mathf.Abs(view.MeshAlpha - Settings.meshAlphaFull) < 0.05f, $"{view.MeshAlpha:0.00}");
        }

        static IEnumerator<float> Hands()
        {
            var wait = Real(0.3f);
            while (wait.MoveNext()) yield return 0f;
            foreach (var (posture, pose) in new[] { (Posture.Fist, HandPose.Fist), (Posture.Open, HandPose.Open),
                                                    (Posture.Pinch, HandPose.Pinch), (Posture.Pistol, HandPose.Pistol) })
            {
                HandSimulator.SetPosture(false, posture);
                wait = Real(0.2f);
                while (wait.MoveNext()) yield return 0f;
                Check($"postura {pose}", Hand.Right.Pose == pose, Hand.Right.Pose);
            }
            HandSimulator.SetPosture(false, Posture.PalmToFace);
            wait = Real(0.2f);
            while (wait.MoveNext()) yield return 0f;
            Check("palma a la cara", Hand.Right.PalmToFace && !Hand.Right.PalmUp);
            HandSimulator.SetPosture(false, Posture.PalmUp);
            wait = Real(0.2f);
            while (wait.MoveNext()) yield return 0f;
            Check("palma al cielo", Hand.Right.PalmUp && !Hand.Right.PalmToFace);
            HandSimulator.SetPosture(false, Posture.FistUp);
            wait = Real(0.2f);
            while (wait.MoveNext()) yield return 0f;
            Check("puño al cielo", Hand.Right.Pose == HandPose.Fist && Hand.Right.Up > 0.9f);

            // Gesto de disparo con una mano como la de las gafas, que las pruebas mueven a mano
            var holder = new GameObject("Mano de prueba");
            holder.SetActive(false);
            var hand = holder.AddComponent<Hand>();
            float degrees = 0f;
            var palm = Head.position + Head.forward * 0.4f;
            Ray aimed = default;
            int Move(float to, float seconds, Vector3 palmTo)
            {
                int shots = 0, steps = Mathf.Max(1, Mathf.RoundToInt(seconds * 72f));
                (float from, var palmFrom) = (degrees, palm);
                for (int i = 1; i <= steps; i++)
                {
                    degrees = Mathf.Lerp(from, to, (float)i / steps);
                    palm = Vector3.Lerp(palmFrom, palmTo, (float)i / steps);
                    var direction = Quaternion.Euler(-degrees, 0f, 0f) * Vector3.forward;
                    hand.Process(new HandState
                    {
                        tracked = true, palm = palm, palmNormal = Vector3.left, index = 1f, indexDirection = direction,
                        indexTip = palm + direction * 0.12f, systemPinch = 0f, pinchDistance = 0.08f,
                    }, 1f / 72f);
                    if (!hand.TriggerDown) continue;
                    shots++;
                    aimed = hand.ShotRay;
                }
                return shots;
            }
            Check("apuntar quieto no dispara", Move(0f, 0.5f, palm) == 0);
            Check("subir la puntería despacio no dispara", Move(25f, 0.8f, palm) == 0);
            Move(0f, 0.5f, palm);
            Check("el golpe hacia arriba dispara una vez", Move(25f, 0.12f, palm + Vector3.up * 0.03f) == 1);
            Check("hacia donde se apuntaba", Vector3.Angle(aimed.direction, Vector3.forward) < 3f, $"{Vector3.Angle(aimed.direction, Vector3.forward):0.0}°");
            Check("con la mano arriba no repite", Move(25f, 0.5f, palm) == 0);
            Check("bajarla no dispara", Move(0f, 0.15f, palm) == 0);
            Check("y el siguiente golpe sí", Move(25f, 0.12f, palm) == 1);
            Move(0f, 0.3f, palm);
            Check("levantar el brazo no dispara", Move(40f, 0.25f, palm + Vector3.up * 0.45f) == 0);
            Object.Destroy(holder);
        }

        static IEnumerator<float> Game()
        {
            Settings.waveSeconds = 12f;
            Settings.restSeconds = 2f;
            Settings.zombieInterval = 2f;
            Settings.bossEveryWaves = 2;
            if (Director.Phase != GamePhase.Start) Director.ToggleGame();
            yield return 0.2f;
            Check("pantalla de inicio", Director.Phase == GamePhase.Start && Director.OpenPanel.IsVisible);
            Check("no salen zombis antes de empezar", Zombie.Active.Count == 0 && Spawner.Coming == 0);

            Look(Head.position + Head.forward);
            Director.OpenPanel.TryFind("OLEADAS", out var button);
            HandSimulator.SetPosture(false, Posture.Open);
            HandSimulator.AimAt = button;
            var wait = Real(0.4f);
            while (wait.MoveNext()) yield return 0f;
            Check("la opción señalada se ilumina", Director.OpenPanel.HoveredLabel == "OLEADAS", Director.OpenPanel.HoveredLabel);
            HandSimulator.Click = true;
            yield return 0.1f;
            HandSimulator.Click = false;
            Check("elegir con un pellizco empieza las oleadas", Director.Phase == GamePhase.Playing && Director.Wave == 1, Director.Phase);
            HandSimulator.SetPosture(false, Posture.Pistol);
            HandSimulator.AimAt = null;

            Check("la primera oleada, solo caminantes", Spawner.TypeCount == 1 && Spawner.NextType() == ZombieType.Walker, Spawner.TypeCount);
            var hud = Object.FindAnyObjectByType<Hud>();
            int arrows = 0, seen = 0, opened = 0, near = 0;
            float Away(Portal p) => Vector3.Distance(Player.FloorPosition, p.Exit);
            float farthest = Portals.Portals.Max(Away), nearest = Portals.Portals.Min(Away), closest = float.MaxValue;
            Action<Portal> listen = p =>
            {
                opened++;
                closest = Mathf.Min(closest, Away(p));
                if (Away(p) < Portals.Portals.Max(Away) * Settings.farPortalShare - 0.01f) near++;
            };
            Portal.PortalOpening += listen;
            float end = Time.time + 60f;
            float gap = 0f, longest = 0f;
            while (Director.Phase == GamePhase.Playing && Time.time < end)
            {
                gap = Zombie.AliveCount + Spawner.Coming == 0 && Director.SecondsLeft > 0f ? gap + FrameSeconds : 0f;
                longest = Mathf.Max(longest, gap);
                arrows = Mathf.Max(arrows, hud.ArrowCount);
                seen = Mathf.Max(seen, Zombie.AliveCount);
                if (seen > 1 && Director.Kills < 2)
                    foreach (var zombie in Zombie.Active.Where(z => z.State == ZombieState.Walking).ToArray()) Kill(zombie);
                if (Director.SecondsLeft <= 0f) foreach (var zombie in Zombie.Active.Where(z => z.IsAlive).ToArray()) Kill(zombie);
                Look(Head.position + Quaternion.Euler(0f, Time.time * 40f, 0f) * Vector3.forward);
                yield return 0f;
            }
            Portal.PortalOpening -= listen;
            Check("sin ratos vacíos en la oleada", longest <= Settings.firstZombieDelay + 0.2f, $"{longest:0.0} s como mucho");
            Check("en la primera oleada salen lejos", opened > 1 && near == 0, $"{opened} zombis desde {closest:0.0} m; portales entre {nearest:0.0} y {farthest:0.0} m");
            Check("marcador a la vista", hud.IsVisible && hud.Title != "", hud.Title.Replace("\n", " "));
            Check("flechas hacia los portales", arrows > 0, arrows);
            Check("puntos con combo", Director.Score > Director.Kills * Settings.killPoints, $"{Director.Kills} zombis, {Director.Score} puntos");
            Check("descanso tras la oleada", Director.Phase == GamePhase.Rest, Director.Phase);
            var until = Until(() => Director.Wave == 2, 5f);
            while (until.MoveNext()) yield return 0f;
            Check("siguiente oleada, más difícil", Director.Wave == 2 && !GameDirector.IsFirstRound && GameDirector.SpeedFactor > 1f && GameDirector.HealthFactor > 1f);

            Check("con más tipos de zombis", Spawner.TypeCount == 3, Spawner.TypeCount);

            float bossAway = 0f, bossLimit = 0f;
            Action<Portal> watchBoss = p =>
            {
                // El jefe es el único zombi de la oleada que se pide mientras está pendiente
                if (bossAway == 0f) (bossAway, bossLimit) = (Away(p), Portals.Portals.Max(Away));
            };
            Portal.PortalOpening += watchBoss;
            until = Until(() => Zombie.Active.Any(z => z.IsBoss && z.State == ZombieState.Walking), 15f);
            while (until.MoveNext()) yield return 0f;
            var boss = Zombie.Active.FirstOrDefault(z => z.IsBoss);
            Portal.PortalOpening -= watchBoss;
            Check("llega el jefe final", boss != null);
            Check("el jefe sale lo más lejos posible", bossAway > 0f && bossAway > bossLimit - 0.01f, $"a {bossAway:0.0} m; el portal más lejano, a {bossLimit:0.0} m");
            if (boss != null)
            {
                float normal = Settings.zombieTypes[0].health * GameDirector.HealthFactor;
                Check("jefe con 10 veces más vida", Mathf.Approximately(boss.MaxHealth, normal * 10f), boss.MaxHealth);
                Check("barra de vida del jefe", Object.FindAnyObjectByType<BossBar>() != null);
                until = Until(() => Director.SecondsLeft <= 0f, 15f);
                while (until.MoveNext()) yield return 0f;
                yield return 1f;
                Check("la oleada espera al jefe", Director.Phase == GamePhase.Playing);
                int before = Director.Score;
                Kill(boss);
                Check("1000 puntos por el jefe", Director.Score - before >= Settings.bossPoints, Director.Score - before);
                // Puede quedar alguno saliendo de un portal
                until = Until(() => Director.Phase == GamePhase.Rest, 12f);
                while (until.MoveNext())
                {
                    foreach (var zombie in Zombie.Active.Where(z => z.IsAlive).ToArray()) Kill(zombie);
                    yield return 0f;
                }
                Check("termina al caer el jefe", Director.Phase == GamePhase.Rest, Director.Phase);
            }

            Director.SetPaused(true);
            float frozen = Time.time;
            wait = Real(0.3f);
            while (wait.MoveNext()) yield return 0f;
            Check("pausa", GameDirector.IsPaused && Mathf.Approximately(Time.time, frozen) && !Powers.Allowed);
            Director.SetPaused(false);

            // De qué lado viene el daño
            Settings.regenDelay = 0f;
            foreach (var (name, degrees) in new[] { ("de frente", 0f), ("por la derecha", 90f), ("por detrás", 180f), ("por la izquierda", -90f) })
            {
                yield return Settings.damageMarkSeconds + 0.1f;
                var from = Quaternion.Euler(0f, degrees, 0f) * Vector3.ProjectOnPlane(Head.forward, Vector3.up).normalized;
                Player.Instance.TakeDamage(new DamageInfo(1f, Head.position, -from));
                yield return 0.05f;
                Check($"marca de daño {name}", hud.HitCount == 1 && Mathf.Abs(Mathf.DeltaAngle(hud.HitSide, degrees)) < 5f, $"{hud.HitCount}, {hud.HitSide:0}°");
            }
            yield return Settings.damageMarkSeconds + 0.1f;
            Check("la marca se quita sola", hud.HitCount == 0);

            // Eliminar zombis cura
            (Settings.regenPerSecond, Settings.healthPerLevel) = (0f, 0f);
            Player.Instance.TakeDamage(new DamageInfo(60f, Head.position, Head.forward));
            float weak = Player.Instance.Health;
            Kill(Spawn(ZombieType.Walker, Player.FloorPosition + Vector3.forward));
            Check("un zombi da el 5 % de la vida", Mathf.Abs(Player.Instance.Health - weak - 5f) < 0.01f, Player.Instance.Health - weak);
            weak = Player.Instance.Health;
            Kill(Spawn(ZombieType.Walker, Player.FloorPosition + Vector3.forward, true));
            Check("el jefe, el 20 %", Mathf.Abs(Player.Instance.Health - weak - 20f) < 0.01f, Player.Instance.Health - weak);
            Player.Instance.Revive();
            Kill(Spawn(ZombieType.Walker, Player.FloorPosition + Vector3.forward));
            Check("sin pasar del máximo", Player.Instance.HealthShare == 1f);
            Settings.regenPerSecond = 4f;

            Player.Instance.TakeDamage(new DamageInfo(9999f, Head.position, Head.forward));
            yield return 0.2f;
            Check("al morir, resultados", Director.Phase == GamePhase.Results && Director.OpenPanel.IsVisible, Director.Phase);
            Director.OpenPanel.TryFind("REINTENTAR", out button);
            HandSimulator.SetPosture(false, Posture.Open);
            HandSimulator.AimAt = button;
            wait = Real(0.4f);
            while (wait.MoveNext()) yield return 0f;
            HandSimulator.Click = true;
            yield return 0.1f;
            HandSimulator.Click = false;
            Check("reintentar empieza de cero", Director.Wave == 1 && Director.Score == 0 && Player.Instance.HealthShare == 1f, Director.Phase);

            Settings.respawnSeconds = 1f;
            BeginQuiet();
            Player.Instance.TakeDamage(new DamageInfo(9999f, Head.position, Head.forward));
            yield return 0.2f;
            Check("en modo libre no se acaba", !Player.Instance.IsAlive && GameDirector.IsRunning);
            yield return 1.2f;
            Check("y se reaparece", Player.Instance.IsAlive);
            Player.Instance.TakeDamage(new DamageInfo(50f, Head.position, Head.forward));
            yield return Settings.regenDelay + 3f;
            Check("la vida se recupera sola", Player.Instance.Health > 55f, Player.Instance.Health);
            Director.ToggleGame();
            Check("parar vuelve al inicio", Director.Phase == GamePhase.Start);
        }

        static string Flat(Zombie zombie) => $"a {Vector3.Distance(Player.FloorPosition, zombie.transform.position):0.0} m y {Vector3.Angle(Vector3.ProjectOnPlane(Head.forward, Vector3.up), Vector3.ProjectOnPlane(zombie.transform.position - Head.position, Vector3.up)):0}°";

        static void Kill(Zombie zombie) => zombie.TakeDamage(new DamageInfo(99999f, zombie.AimPoint(0), Vector3.forward));

        static IEnumerator<float> PowersArea()
        {
            BeginQuiet();
            var (way, free) = FaceOpenSpace();
            var front = Player.FloorPosition + way * Mathf.Min(2f, free - 0.5f);
            var wait = Real(0.8f);
            while (wait.MoveNext()) yield return 0f;

            // Disparo rápido
            var zombie = Spawn(ZombieType.Walker, front);
            yield return 1f;
            HandSimulator.AimAt = zombie.AimPoint(0);
            yield return 0.25f;
            float health = zombie.Health;
            HandSimulator.Click = true;
            yield return 0.1f;
            Check("el disparo quita vida", zombie.Health == health - Settings.shotDamage, zombie.Health);
            yield return 0.4f;
            Check("un disparo por pulsación", zombie.Health == health - Settings.shotDamage, zombie.Health);
            HandSimulator.Click = false;
            HandSimulator.AimAt = zombie.AimPoint(0);
            yield return 0.25f;
            HandSimulator.Click = true;
            yield return 0.1f;
            HandSimulator.Click = false;
            Check("muere con dos", !zombie.IsAlive);
            HandSimulator.AimAt = null;

            // De cerca: dentro del cuerpo, al lado y, de lejos, sin regalar nada
            Zombie.RemoveAll();
            Settings.zombieSpeed = 0.1f;
            var close = Spawn(ZombieType.Walker, Player.FloorPosition + way * 1f);
            yield return Settings.zombieRiseSeconds + 0.2f;
            health = close.Health;
            FingerGun.Shoot(new Ray(close.AimPoint(0), way));
            Check("acierta con la mano dentro del zombi", close.Health < health, close.Health);
            health = close.Health;
            var tip = Player.FloorPosition + Vector3.up * 1.1f + way * 0.45f;
            var wide = Quaternion.Euler(0f, 28f, 0f);
            FingerGun.Shoot(new Ray(tip, wide * (close.AimPoint(0) - tip).normalized));
            Check("de cerca ayuda a apuntar", close.Health < health, close.Health);
            Zombie.RemoveAll();
            zombie = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(2.6f, free - 0.3f));
            yield return Settings.zombieRiseSeconds + 0.2f;
            health = zombie.Health;
            FingerGun.Shoot(new Ray(tip, wide * (zombie.AimPoint(0) - tip).normalized));
            Check("de lejos hay que apuntar", zombie.Away < Settings.closeRange || zombie.Health == health, $"a {zombie.Away:0.0} m");
            Zombie.RemoveAll();

            // Rayo cargado
            var beam = Object.FindAnyObjectByType<ChargedBeam>();
            Settings.zombieSpeed = 0.1f;
            var near = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(1.5f, free - 1f));
            var far = Spawn(ZombieType.Climber, Player.FloorPosition + way * Mathf.Min(2.4f, free - 0.3f));
            yield return 1f;
            HandSimulator.HoldBeam = true;
            yield return 0.12f;
            HandSimulator.HoldBeam = false;
            yield return 0.6f;
            Check("sin carga suficiente no sale", near.IsAlive && far.IsAlive, $"{near.State} {near.Health}, {far.State} {far.Health}");
            // De nuevo en fila: mientras tanto se han ido moviendo
            Zombie.RemoveAll();
            near = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(1.5f, free - 1f));
            far = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(2.4f, free - 0.3f));
            HandSimulator.HoldBeam = true;
            yield return Settings.beamChargeSeconds + 0.4f;
            Check("juntar las manos carga", beam.Charge > 0.95f, beam.Charge);
            HandSimulator.HoldBeam = false;
            yield return 0.3f;
            Check("el rayo atraviesa a los dos", beam.LastHits == 2 && !near.IsAlive && !far.IsAlive, $"{beam.LastHits} alcanzados; libre {free:0.0} m; {Flat(near)} {near.State}; {Flat(far)} {far.State}");

            // Escudo
            Player.Instance.Revive();
            HandSimulator.HoldShield = true;
            yield return 0.4f;
            var shield = Shield.Instance;
            Check("el puño izquierdo levanta el escudo", shield.IsUp);
            Player.Instance.TakeDamage(new DamageInfo(10f, Head.position, -way));
            Check("bloquea el golpe de frente", Player.Instance.HealthShare == 1f && shield.Blocked > 0);
            int shots = FingerGun.Shots;
            HandSimulator.Click = true;
            yield return 0.1f;
            HandSimulator.Click = false;
            Check("la derecha dispara a la vez", FingerGun.Shots == shots + 1 && shield.IsUp);
            Player.Instance.TakeDamage(new DamageInfo(10f, Head.position, way));
            Check("por la espalda no protege", Player.Instance.Health == Settings.playerHealth - 10f, Player.Instance.Health);
            yield return Settings.shieldSeconds;
            Check("se agota", !shield.IsUp);
            HandSimulator.HoldShield = false;
            yield return Settings.shieldRechargeSeconds;
            Check("se recarga", shield.Energy > 0.9f, shield.Energy);

            // Ataque definitivo
            HandSimulator.HoldUltimate = true;
            yield return 0.8f;
            HandSimulator.HoldUltimate = false;
            yield return 0.5f;
            near = Spawn(ZombieType.Walker, front);
            var boss = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(3f, free - 0.4f), true);
            yield return 1f;
            Check("sin la barra llena no hay definitivo", near.IsAlive);
            // Otro fuera de la sala: más lejos que cualquier rincón
            var corner = Spawn(ZombieType.Walker, Player.FloorPosition - way * 12f);
            float cornerAway = Vector3.Distance(Player.FloorPosition, corner.transform.position);
            Ultimate.Instance.Add(1f);
            HandSimulator.HoldUltimate = true;
            yield return 0.8f;
            Check("el puño al cielo lo prepara, sin explotar", near.IsAlive && Ultimate.UsesPalmUp);
            HandSimulator.HoldUltimate = false;
            yield return 0.4f;
            Check("alcanza también a los más lejanos", !corner.IsAlive, $"a {cornerAway:0.0} m");
            Check("abrir la mano limpia la sala", !near.IsAlive && Ultimate.Instance.Charge < 0.1f, near.State);
            Check("al jefe solo lo hiere", boss.IsAlive && boss.Health < boss.MaxHealth, boss.Health);
            Check("cierra los portales", !Portals.AreOpen);
            yield return Settings.ultimatePortalSeconds + 0.5f;
            Check("y se vuelven a abrir", Portals.AreOpen);
            Zombie.RemoveAll();
        }

        /// <summary>Busca dos puntos del suelo separados por un mueble que se pueda cruzar.</summary>
        static bool FindCrossing(float height, float width, out Vector3 from, out Vector3 to)
        {
            for (int i = 0; i < 6000; i++)
            {
                from = RoomModel.Room.GenerateRandomPositionInRoom(0.3f, false) ?? Vector3.zero;
                to = RoomModel.Room.GenerateRandomPositionInRoom(0.3f, false) ?? Vector3.zero;
                if (!RoomNavMesh.TryNearest(new Vector3(from.x, RoomModel.FloorY, from.z), 0.2f, out from) ||
                    !RoomNavMesh.TryNearest(new Vector3(to.x, RoomModel.FloorY, to.z), 0.2f, out to)) continue;
                if (Vector3.Distance(from, to) > 1.8f && RoomNavMesh.IsConnected(from, to) &&
                    FurniturePaths.TryCross(from, to, height, width, out _)) return true;
            }
            from = to = default;
            return false;
        }

        static IEnumerator<float> Zombies()
        {
            BeginQuiet();
            var home = Player.FloorPosition;
            Settings.zombieSpeed = 1f;

            // Salen por un portal, con aviso
            Portal opening = null;
            Action<Portal> listen = portal => opening = portal;
            Portal.PortalOpening += listen;
            Check("se pide a los portales", Spawner.Request(new ZombieOrder { type = ZombieType.Walker }) && opening != null);
            Portal.PortalOpening -= listen;
            yield return Settings.portalWarningSeconds * 0.8f;
            Check("durante el aviso no sale", Zombie.Active.Count == 0);
            var until = Until(() => Zombie.Active.Count > 0, 3f);
            while (until.MoveNext()) yield return 0f;
            Check("sale del portal", Zombie.Active.Count == 1 && Zombie.Active[0].State == ZombieState.Emerging);
            Zombie.RemoveAll();

            // Todos los tipos llegan, cada uno a su manera
            var colors = new HashSet<Color>();
            foreach (ZombieType type in Enum.GetValues(typeof(ZombieType)))
            {
                bool climbs = type == ZombieType.Climber, jumps = type == ZombieType.Jumper;
                bool special = climbs || jumps;
                Vector3 from, to;
                bool found = special
                    ? FindCrossing(climbs ? Settings.climbMaxHeight : Settings.jumpMaxHeight, climbs ? 10f : Settings.jumpMaxWidth, out from, out to)
                    : FindCrossing(5f, 10f, out from, out to);
                if (!found)
                {
                    (from, to) = (Portals.Portals[0].Exit, home);
                    Debug.Log($"[PRUEBA] En esta sala no hay ningún mueble que cruzar para {type}.");
                }
                StandAt(to);
                yield return 0f;
                var zombie = Spawn(type, from);
                colors.Add(Settings.zombieTypes[(int)type].color);
                var states = new HashSet<ZombieState>();
                bool inside = false, warned = false;
                float highest = 0f, end = Time.time + 40f;
                while (zombie.State != ZombieState.Attacking && Time.time < end)
                {
                    states.Add(zombie.State);
                    warned |= zombie.State == ZombieState.Jumping && zombie.JumpStage < 0f && Object.FindObjectsByType<JumpFx>().Any(fx => fx.IsVisible);
                    highest = Mathf.Max(highest, zombie.transform.position.y - RoomModel.FloorY);
                    if (zombie.State == ZombieState.Walking) inside |= InsideFurniture(zombie.transform.position + Vector3.up * 0.3f);
                    yield return 0f;
                }
                Check($"{type} llega al jugador", zombie.State == ZombieState.Attacking, string.Join(", ", states));
                Check($"{type} no atraviesa muebles", !inside);
                if (found && climbs) Check("el trepador se sube al mueble", states.Contains(ZombieState.Climbing), $"{highest:0.00} m");
                if (found && jumps) Check("el saltador lo salta", states.Contains(ZombieState.Jumping), $"{highest:0.00} m");
                if (found && jumps) Check("y el aro avisa de dónde cae", warned && Object.FindObjectsByType<JumpFx>().All(fx => !fx.IsVisible));
                if (!special) Check($"{type} va por el suelo", highest < 0.05f, highest);
                Kill(zombie);
                yield return Settings.zombieDeathSeconds + 0.1f;
                Check($"{type} vuelve al almacén", Zombie.Active.Count == 0);
            }
            var column = Column(home);
            while (column.MoveNext()) yield return column.Current;
            var follow = PortalsFollow(home);
            while (follow.MoveNext()) yield return follow.Current;

            Check("cada tipo con su color", colors.Count == Settings.zombieTypes.Length, colors.Count);

            // Cuanto más avanzan las oleadas, más tipos; los nuevos se anuncian y salen primero
            int types = 0;
            bool more = true, first = true;
            for (int wave = 1; wave <= 5; wave++)
            {
                string news = Spawner.StartWave(wave);
                more &= Spawner.TypeCount > types;
                types = Spawner.TypeCount;
                if (wave > 1) first &= news.Contains(Settings.zombieTypes[(int)Spawner.NextType()].name);
            }
            Check("cada oleada trae tipos nuevos", more && types == Settings.zombieTypes.Length, types);
            Check("que salen los primeros", first);
            Spawner.StartWave(0);
            Check("y van saliendo todos", Enumerable.Range(0, types).Select(_ => Spawner.NextType()).Distinct().Count() == types);

            Settings.gameMode = GameMode.Waves;
            Check("en oleadas no saltan hasta la 4", !GameDirector.CanJump);
            Settings.gameMode = GameMode.Free;

            // Esconderse
            Settings.hideChance = 1f;
            bool hid = false, possible = false;
            for (int attempt = 0; attempt < 12 && !hid; attempt++)
            {
                var a = RoomModel.Room.GenerateRandomPositionInRoom(0.4f, false) ?? home;
                var b = RoomModel.Room.GenerateRandomPositionInRoom(0.4f, false) ?? home;
                if (Vector3.Distance(a, b) < 2.8f || !RoomNavMesh.TryNearest(new Vector3(a.x, RoomModel.FloorY, a.z), 0.3f, out a)) continue;
                StandAt(b);
                yield return 0f;
                if (!FurniturePaths.TryHide(a, Head.position, out _)) continue;
                possible = true;
                var zombie = Spawn(ZombieType.Walker, a);
                float end = Time.time + 12f;
                while (Time.time < end && !hid && zombie.State != ZombieState.Attacking)
                {
                    Look(zombie.AimPoint(0));
                    hid = zombie.State == ZombieState.Hiding;
                    yield return 0f;
                }
                if (hid)
                {
                    yield return Settings.hideSeconds * 1.4f;
                    Check("y vuelve a salir", zombie.State != ZombieState.Hiding, zombie.State);
                }
                Zombie.RemoveAll();
            }
            if (possible) Check("se esconde detrás de un mueble", hid);
            else Debug.Log("[PRUEBA] En esta sala no hay donde esconderse.");
            Settings.hideChance = 0f;

            // Solo los tipos activos
            for (int i = 0; i < types; i++) Settings.zombieTypes[i].active = i == (int)ZombieType.Crawler;
            Check("se respetan los tipos activos", Enumerable.Range(0, 20).All(_ => Spawner.NextType() == ZombieType.Crawler));

            // Aguante: muchos a la vez, reutilizados
            StandAt(home);
            for (int i = 0; i < types; i++) Settings.zombieTypes[i].active = true;
            (Settings.maxZombies, Settings.zombieInterval, Settings.firstZombieDelay) = (6, 0.5f, 0f);
            int before = Spawner.CreatedCount, most = 0;
            Director.Begin(GameMode.Free);
            for (float end = Time.time + 30f; Time.time < end;)
            {
                most = Mathf.Max(most, Zombie.AliveCount);
                var ready = Zombie.Active.FirstOrDefault(z => z.State == ZombieState.Attacking);
                if (ready != null) Kill(ready);
                yield return 0.1f;
            }
            Check("no pasa del máximo", most > 1 && most <= 6, most);
            Check("se reutilizan", Spawner.CreatedCount < Director.Kills + 1 || Director.Kills < 8, $"{Spawner.CreatedCount} creados, {Director.Kills} eliminados, antes {before}");
        }

        /// <summary>Con una columna justo entre el zombi y el jugador, la rodea en vez de quedarse detrás.</summary>
        static IEnumerator<float> Column(Vector3 home)
        {
            StandAt(home);
            var column = GameObject.CreatePrimitive(PrimitiveType.Cube);
            column.name = "Columna de prueba";
            column.transform.localScale = new Vector3(0.4f, 2.4f, 0.4f);
            var block = column.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            block.carving = true;
            block.carveOnlyStationary = false;
            float margin = 1f + Settings.zombieRadius * 2f / 0.4f;
            block.size = new Vector3(margin, 1f, margin);
            foreach (float away in new[] { 0.6f, 1.1f })
            {
                var from = home;
                bool placed = false;
                for (int i = 0; i < 24 && !placed; i++)
                {
                    var way = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                    column.transform.position = home + way * away + Vector3.up * 1.2f;
                    yield return 0.1f;
                    from = home + way * (away + 0.55f);
                    placed = RoomNavMesh.TryNearest(from, 0.1f, out from) && RoomNavMesh.TryTarget(from, out _);
                }
                if (!placed)
                {
                    Debug.Log($"[PRUEBA] En esta sala no cabe una columna a {away} m.");
                    continue;
                }
                var zombies = new[] { Spawn(ZombieType.Walker, from), Spawn(ZombieType.Brute, from), Spawn(ZombieType.Runner, from) };
                float start = Time.time;
                var until = Until(() => zombies.All(z => z.State == ZombieState.Attacking), 25f);
                bool inside = false;
                while (until.MoveNext())
                {
                    inside |= zombies.Any(z => column.GetComponent<Collider>().bounds.Contains(z.transform.position + Vector3.up));
                    yield return 0f;
                }
                bool clear = zombies.All(z =>
                {
                    var a = z.transform.position + Vector3.up * 1.4f;
                    var b = new Vector3(Head.position.x, a.y, Head.position.z);
                    return !column.GetComponent<Collider>().bounds.IntersectRay(new Ray(a, b - a), out float hit) || hit > Vector3.Distance(a, b);
                });
                Check($"tres zombis rodean una columna a {away} m y atacan a la vista", zombies.All(z => z.State == ZombieState.Attacking) && clear && !inside,
                      $"{Time.time - start:0.0} s, {string.Join(", ", zombies.Select(z => z.State))}, a la vista {clear}, por dentro {inside}");
                Zombie.RemoveAll();
            }
            Object.Destroy(column);
            yield return 0.2f;
        }

        /// <summary>Al cambiar el jugador de sitio, los portales automáticos se reparten de nuevo lejos de él.</summary>
        static IEnumerator<float> PortalsFollow(Vector3 home)
        {
            Portals.Prepare();
            yield return 0.1f;
            var before = Portals.Portals.ToArray();
            StandAt(home + Vector3.forward * 0.3f);
            yield return 0.2f;
            Check("un paso corto no mueve los portales", Portals.Portals.SequenceEqual(before));
            var goal = Portals.Portals.OrderByDescending(p => Vector3.Distance(p.Exit, home)).First().Exit;
            StandAt(goal);
            yield return 0.2f;
            Check("al cruzar la sala cambian de sitio", Portals.Count > 0 && !Portals.Portals.SequenceEqual(before), $"{before.Length} → {Portals.Count}");
            StandAt(home);
            yield return 0.2f;
        }

        static IEnumerator<float> Gore()
        {
            BeginQuiet();
            var blood = Blood.Instance;
            var (way, free) = FaceOpenSpace();
            var spot = Player.FloorPosition + way * Mathf.Min(2f, free - 0.4f);
            var counts = new int[4];
            for (int level = 0; level <= 3; level++)
            {
                blood.Clear();
                yield return 2f;
                Settings.gore = level;
                Settings.NotifyChanged();
                var zombie = Spawn(ZombieType.Walker, spot);
                yield return 1f;
                Kill(zombie);
                yield return 0.1f;
                counts[level] = blood.StainCount;
                if (level == 1)
                {
                    yield return Settings.lowGoreStainSeconds + 0.5f;
                    Check("con nivel 1 las manchas se borran solas", blood.StainCount == 0, blood.StainCount);
                }
            }
            int Pieces() => blood.GetComponentsInChildren<MeshRenderer>().Count(r => r.name is "Trozo" or "Miembro");
            Check("con nivel 3 saltan trozos", Pieces() > 0, Pieces());
            yield return 2f;
            Check("y se quedan en el suelo, dentro de la sala", blood.GetComponentsInChildren<MeshRenderer>().Where(r => r.name is "Trozo" or "Miembro")
                .All(r => r.transform.position.y > RoomModel.FloorY - 0.05f), Pieces());
            var victim = Spawn(ZombieType.Walker, spot);
            yield return 1f;
            var neck = victim.GetComponent<ZombieAnimator>().head;
            victim.TakeDamage(new DamageInfo(9999f, victim.head.transform.position, way));
            Check("un disparo mortal en la cabeza la revienta", neck.localScale == Vector3.zero && Blood.Instance.StainCount > counts[3]);
            yield return Settings.zombieDeathSeconds + 0.2f;
            var next = Spawn(ZombieType.Walker, spot);
            yield return 0.1f;
            Check("el siguiente vuelve a tener cabeza", next.GetComponent<ZombieAnimator>().head.localScale == Vector3.one);
            Zombie.RemoveAll();
            Check("nivel 0 sin sangre", counts[0] == 0);
            Check("más nivel, más manchas", counts[1] > 0 && counts[2] > counts[1] && counts[3] > counts[2], string.Join(", ", counts));
            var stain = blood.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Mancha");
            Settings.bloodColor = BloodColor.Green;
            Settings.NotifyChanged();
            Check("el color cambia en las manchas que ya hay", stain.sharedMaterial.color.g > stain.sharedMaterial.color.r);
            Settings.maxStains = 10;
            for (int i = 0; i < 20; i++) blood.TryStain(new Ray(Head.position, Vector3.down), 0.2f);
            Check("límite de manchas", blood.StainCount == 10, blood.StainCount);
            blood.Clear();
            yield return 2f;
            Check("limpiar la sala", blood.StainCount == 0 && Pieces() == 0, blood.StainCount);
        }

        static IEnumerator<float> Menu()
        {
            var menu = Object.FindAnyObjectByType<GameMenu>();
            if (Director.Phase != GamePhase.Start) Director.ToggleGame();
            HandSimulator.SetPosture(true, Posture.PalmToFace);
            var wait = Real(Settings.menuPalmSeconds + 0.5f);
            while (wait.MoveNext()) yield return 0f;
            Check("en la pantalla de inicio no hay menú de muñeca", Director.Phase == GamePhase.Start && !GameMenu.IsOpen && !menu.BadgePosition.HasValue);
            BeginQuiet();
            HandSimulator.SetPosture(true, Posture.Fist);
            wait = Real(Settings.menuPalmSeconds + 0.4f);
            while (wait.MoveNext()) yield return 0f;
            Check("con el puño no se abre", !GameMenu.IsOpen);
            // Con el rótulo de la muñeca, sin gesto
            HandSimulator.SetPosture(true, Posture.Relaxed);
            wait = Real(0.3f);
            while (wait.MoveNext()) yield return 0f;
            Check("el rótulo MENÚ está en la muñeca", menu.BadgePosition.HasValue);
            foreach (bool open in new[] { true, false })
            {
                HandSimulator.TouchAt = menu.BadgePosition;
                wait = Real(0.6f);
                while (wait.MoveNext()) yield return 0f;
                Check(open ? "tocarlo abre el menú, una sola vez" : "volver a tocarlo lo cierra", GameMenu.IsOpen == open);
                HandSimulator.TouchAt = null;
                wait = Real(0.6f);
                while (wait.MoveNext()) yield return 0f;
                if (open) Check("y se queda abierto sin mirar la palma", GameMenu.IsOpen);
            }
            // Con el menú abierto todo se queda quieto
            var (way, free) = FaceOpenSpace();
            var walker = Spawn(ZombieType.Walker, Player.FloorPosition + way * Mathf.Min(3f, free - 0.4f));
            yield return Settings.zombieRiseSeconds + 0.3f;
            GameMenu.OpenInFront();
            yield return 0f;
            yield return 0f;
            var (place, pose, clock) = (walker.transform.position, walker.GetComponent<ZombieAnimator>().legL.localRotation, Time.time);
            wait = Real(1f);
            while (wait.MoveNext()) yield return 0f;
            Check("con el menú abierto el juego se pausa", GameDirector.IsPaused && Time.time == clock);
            Check("los zombis se quedan quietos", walker.State == ZombieState.Walking && walker.transform.position == place &&
                walker.GetComponent<ZombieAnimator>().legL.localRotation == pose, walker.State);
            Settings.menuPauses = false;
            wait = Real(0.5f);
            while (wait.MoveNext()) yield return 0f;
            Check("si se elige, el juego sigue con el menú abierto", !GameDirector.IsPaused && walker.transform.position != place && GameMenu.IsOpen);
            var stood = Player.FloorPosition;
            StandAt(stood + Head.right * 1.5f);
            wait = Real(1.5f);
            while (wait.MoveNext()) yield return 0f;
            Check("el menú va con el jugador cuando anda", Vector3.Distance(menu.Panel.Root.position, Head.position) < Settings.menuDistance + 0.1f,
                  Vector3.Distance(menu.Panel.Root.position, Head.position));
            StandAt(stood);
            Settings.menuPauses = true;
            wait = Real(1.5f);
            while (wait.MoveNext()) yield return 0f;
            (place, clock) = (walker.transform.position, Time.time);
            menu.Panel.TryFind("CERRAR", out var close);
            HandSimulator.AimAt = close;
            wait = Real(0.3f);
            while (wait.MoveNext()) yield return 0f;
            HandSimulator.Click = true;
            wait = Real(0.2f);
            while (wait.MoveNext()) yield return 0f;
            HandSimulator.Click = false;
            Check("el botón CERRAR lo cierra", !GameMenu.IsOpen);
            yield return 0.5f;
            Check("y el juego sigue", !GameDirector.IsPaused && Time.time > clock + 0.4f && walker.transform.position != place);
            Zombie.RemoveAll();
            HandSimulator.AimAt = null;
            HandSimulator.SetPosture(true, Posture.PalmToFace);
            wait = Real(Settings.menuPalmSeconds + 0.4f);
            while (wait.MoveNext()) yield return 0f;
            Check("se abre al mirarse la palma izquierda", GameMenu.IsOpen);
            Check("poderes desactivados con el menú", !Powers.Allowed);
            int shots = FingerGun.Shots;

            foreach (var (tab, label, changed) in new (string, string, Func<object>)[]
            {
                ("Modo", "+ Duración de la oleada (s)", () => Settings.waveSeconds), ("Modo", "− Volumen (%)", () => Settings.volume),
                ("Modo", "Con el menú abierto", () => Settings.menuPauses), ("Zombis", "Portales según te mueves", () => Settings.portalsFollow),
                ("Zombis", "Trepador", () => Settings.zombieTypes[1].active), ("Zombis", "+ Zombis a la vez", () => Settings.maxZombies),
                ("Gore", "− Nivel de gore", () => Settings.gore), ("Gore", "Color de la sangre", () => Settings.bloodColor),
                ("Poderes", "Color de la energía", () => Settings.powerColor), ("Poderes", "Disparo", () => Settings.autoFire),
                ("Depurar", "Malla del aula", () => Settings.roomView), ("Depurar", "Lo real tapa", () => Settings.occlusion),
                ("Depurar", "Ver rendimiento", () => Settings.showPerformance),
            })
            {
                if (label.Contains("Volumen")) Settings.volume = 0.5f;
                foreach (string name in new[] { tab, label })
                {
                    if (!menu.Panel.TryFind(name, out var position))
                    {
                        Check($"botón {name}", false, "no está");
                        continue;
                    }
                    var old = changed();
                    // El panel sigue a la mano: se apunta y se pulsa
                    HandSimulator.AimAt = position;
                    wait = Real(0.25f);
                    while (wait.MoveNext()) yield return 0f;
                    HandSimulator.Click = true;
                    wait = Real(0.3f);
                    while (wait.MoveNext()) yield return 0f;
                    var once = changed();
                    HandSimulator.Click = false;
                    wait = Real(0.1f);
                    while (wait.MoveNext()) yield return 0f;
                    if (name == label) Check($"{tab} · {label}", !Equals(old, once), $"{old} → {once}");
                }
            }
            Check("una pulsación, un cambio", Settings.maxZombies == 4, Settings.maxZombies);
            Check("pulsar no cuenta como disparo", FingerGun.Shots == shots);

            HandSimulator.SetPosture(true, Posture.Relaxed);
            wait = Real(0.15f);
            while (wait.MoveNext()) yield return 0f;
            Check("espera un poco antes de cerrarse", GameMenu.IsOpen);
            wait = Real(Settings.menuCloseSeconds + 0.05f);
            while (wait.MoveNext()) yield return 0f;
            Check("se cierra al girar la muñeca", !GameMenu.IsOpen);
            Check("los poderes tardan un momento en volver", !Powers.Allowed);
            wait = Real(Settings.powersAfterMenuSeconds + 0.05f);
            while (wait.MoveNext()) yield return 0f;
            Check("y vuelven", Powers.Allowed);
        }

        static IEnumerator<float> SoundAndPerformance()
        {
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
            {
                var clip = Sfx.Clip(sound);
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                float loudest = data.Max(Mathf.Abs);
                if (loudest < 0.05f) Check($"sonido {sound}", false, loudest);
            }
            Check("todos los sonidos se generan", true, Enum.GetValues(typeof(Sound)).Length);
            Settings.volume = 0.3f;
            Settings.NotifyChanged();
            Check("volumen general", Mathf.Approximately(AudioListener.volume, 0.3f), AudioListener.volume);
            yield return 0f;

            var monitor = Object.FindAnyObjectByType<PerformanceMonitor>();
            Settings.adaptivePerformance = true;
            for (int i = 0; i < 40 * 5; i++) monitor.Sample(1f / 40f, 72f);
            Check("con 40 FPS de 72 entra el ahorro", PerformanceMonitor.SavingLevel > 0 && PerformanceMonitor.ZombieFactor < 1f, PerformanceMonitor.Fps);
            for (int i = 0; i < 72 * 25; i++) monitor.Sample(1f / 72f, 72f);
            Check("con 72 FPS se quita", PerformanceMonitor.SavingLevel == 0, PerformanceMonitor.Fps);
        }
    }
}
