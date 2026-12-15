using System;
using System.Linq;
using Meta.XR.MRUtilityKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace SalaMesh.EditorTools
{
    /// <summary>
    /// Prepara el proyecto para ver la sala del Quest 3 en Play por Link: OpenXR en PC, funciones de Meta,
    /// passthrough y escena. Se ejecuta solo si falta algo. Menú: Sala > Configurar proyecto.
    /// </summary>
    public static class SalaMeshSetup
    {
        const string ScenePath = "Assets/SalaMesh/SalaMesh.unity";
        const string MaterialPath = "Assets/SalaMesh/MallaSala.mat";
        const string Mruk = "Packages/com.meta.xr.mrutilitykit/Core/";
        const string RigPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        const string TriedKey = "SalaMesh.SetupTried";

        [InitializeOnLoadMethod]
        static void AutoRun()
        {
            if (Application.isBatchMode || SessionState.GetBool(TriedKey, false)) return;
            EditorApplication.update += WaitAndRun;
        }

        static void WaitAndRun()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || OVRProjectConfig.CachedProjectConfig == null) return;
            EditorApplication.update -= WaitAndRun;
            SessionState.SetBool(TriedKey, true);
            if (IsConfigured()) return;
            try { Run(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static bool IsConfigured()
        {
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                   general != null && general.Manager != null &&
                   general.Manager.activeLoaders.Any(l => l is OpenXRLoader);
        }

        [MenuItem("Sala/Configurar proyecto")]
        public static void Run()
        {
            ConfigureXR();
            ConfigureMeta();
            ConfigureUrp();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) CreateScene();
            AddSceneToBuildList();
            AssetDatabase.SaveAssets();
            if (!Application.isBatchMode && !SceneManager.GetActiveScene().isDirty)
                EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[SALA] Proyecto configurado. Escena: " + ScenePath);
        }

        public static void RunBatch()
        {
            try
            {
                Run();
                if (!IsConfigured()) throw new Exception("La configuración quedó incompleta");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // Play usa los ajustes XR de PC (Standalone), aunque la plataforma activa sea Android.
        static void ConfigureXR()
        {
            const BuildTargetGroup group = BuildTargetGroup.Standalone;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                    out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;
            if (!general.Manager.activeLoaders.Any(l => l is OpenXRLoader) &&
                !XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, group))
                throw new Exception("No se pudo activar OpenXR para PC");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(group);
            var metaSet = OpenXRFeatureSetManager.GetFeatureSetWithId(group, "com.meta.openxr.featureset.metaxr");
            if (metaSet == null) throw new Exception("No se encontró Meta XR Feature Set");
            metaSet.isEnabled = true;
            OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(group);

            var openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            foreach (var f in openXr.GetFeatures())
            {
                if (f.GetType().Name != "MetaXRFeature" && f.GetType().Name != "OculusTouchControllerProfile") continue;
                f.enabled = true;
                EditorUtility.SetDirty(f);
            }
            EditorUtility.SetDirty(openXr);
            if (!openXr.GetFeatures().Any(f => f.enabled && f.GetType().Name == "MetaXRFeature"))
                throw new Exception("No se pudo activar Meta XR Feature");
        }

        static void ConfigureMeta()
        {
            var config = OVRProjectConfig.CachedProjectConfig;
            if (config == null) throw new Exception("OVRProjectConfig todavía no está disponible");
            config.sceneSupport = OVRProjectConfig.FeatureSupport.Required;
            config.anchorSupport = OVRProjectConfig.AnchorSupport.Enabled;
            config.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            OVRProjectConfig.CommitProjectConfig(config);
        }

        // Con HDR, el búfer de color de URP no guarda transparencia y el passthrough de fondo saldría negro.
        static void ConfigureUrp()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                urp.supportsHDR = false;
                EditorUtility.SetDirty(urp);
            }
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new Exception("Falta el recurso " + path);
        }

        static void CreateScene()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Load<Material>(Mruk + "Materials/Wireframe.mat"));
                material.SetColor("_WireframeColor", new Color(0f, 0.9f, 1f, 0.9f));
                material.SetColor("_Color", new Color(0f, 0.5f, 1f, 0.08f));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            // Aditiva para no cerrar la escena abierta (Unity no lo permite si aún no tiene nombre).
            var previous = SceneManager.GetActiveScene();
            bool additive = !string.IsNullOrEmpty(previous.path);
            if (!additive && previous.isDirty) throw new Exception("Guarda la escena abierta y usa Sala > Configurar proyecto");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(RigPath), scene);
            rig.GetComponent<OVRManager>().isInsightPassthroughEnabled = true;
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.clear;
                cam.nearClipPlane = 0.05f;
            }
            new GameObject("Passthrough").AddComponent<OVRPassthroughLayer>();   // siempre va de fondo (underlay) en esta versión

            var mruk = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Mruk + "Tools/MRUK.prefab"), scene);
            var settings = mruk.GetComponent<MRUK>().SceneSettings;
            settings.DataSource = MRUK.SceneDataSource.Device;   // nunca salas de ejemplo
            settings.LoadSceneOnStartup = false;                 // la carga RoomMeshLoader

            var full = NewEffectMesh("Malla de la sala", material, MRUKAnchor.SceneLabels.GLOBAL_MESH);
            full.BarycentricCoordinatesEnabled = true;
            full.Colliders = true;
            var planes = NewEffectMesh("Paredes y muebles (respaldo)",
                Load<Material>(Mruk + "Materials/TransparentSceneAnchor.mat"),
                ~(MRUKAnchor.SceneLabels.GLOBAL_MESH | MRUKAnchor.SceneLabels.CEILING));

            var loader = new GameObject("Sala").AddComponent<RoomMeshLoader>();
            loader.globalMesh = full;
            loader.fallbackPlanes = planes;

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            foreach (var component in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)))
                if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("No se pudo guardar " + ScenePath);
            if (additive)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static EffectMesh NewEffectMesh(string name, Material material, MRUKAnchor.SceneLabels labels)
        {
            var effect = new GameObject(name).AddComponent<EffectMesh>();
            effect.SpawnOnStart = MRUK.RoomFilter.None;
            effect.MeshMaterial = material;
            effect.Labels = labels;
            effect.CastShadow = false;
            return effect;
        }

        static void AddSceneToBuildList()
        {
            if (EditorBuildSettings.scenes.Any(s => s.path == ScenePath)) return;
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Prepend(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
        }
    }
}
