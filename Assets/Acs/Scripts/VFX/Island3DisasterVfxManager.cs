using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Coordinates cohesive cluster-level 3D VFX for Island 3 disasters:
    /// Sandstorm (layered sand ribbons), Heatwave (Option H1 Solar Mirage Thermal Dome),
    /// and Volcanic Eruption (crater smoke plume + parabolic lava bombs + glowing impact cracks).
    /// Automatically attaches alongside DisasterRuntimeManager with zero scene wiring needed.
    /// </summary>
    public sealed class Island3DisasterVfxManager : MonoBehaviour
    {
        private static Island3DisasterVfxManager active;

        private DisasterRuntimeManager manager;
        private readonly Dictionary<string, IIsland3DisasterVfxController> activeControllers =
            new Dictionary<string, IIsland3DisasterVfxController>();
        private readonly List<GameObject> tileBuffer = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active = null;

        public static Island3DisasterVfxManager AttachWhenReady(DisasterRuntimeManager disasterManager)
        {
            if (disasterManager == null || !Application.isPlaying) return null;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;

            if (active != null)
            {
                if (active.manager == disasterManager) return active;
                Destroy(active.gameObject);
                active = null;
            }

            var go = new GameObject("Island3DisasterVfxManager");
            var ctrl = go.AddComponent<Island3DisasterVfxManager>();
            ctrl.Bind(disasterManager);
            active = ctrl;
            return active;
        }

        public static void ClearAllActive()
        {
            if (active == null) return;
            active.DismissAll();
        }

        private void Bind(DisasterRuntimeManager disasterManager)
        {
            manager = disasterManager;
            manager.DisasterStarted += OnDisasterStartedOrChanged;
            manager.DisasterChanged += OnDisasterStartedOrChanged;
            manager.DisasterEnded += OnDisasterEnded;

            // Catch any disasters restored from save prior to attach
            if (manager.ActiveDisasters != null)
            {
                for (int i = 0; i < manager.ActiveDisasters.Count; i++)
                    OnDisasterStartedOrChanged(manager.ActiveDisasters[i]);
            }
        }

        public void ShowVisitCluster(string key, DisasterKind kind, List<GameObject> tiles)
        {
            if (string.IsNullOrEmpty(key) || tiles == null || tiles.Count == 0) return;
            if (!SupportsClusterVfx(kind)) return;
            EnsureController(key, kind, tiles);
        }

        private static bool SupportsClusterVfx(DisasterKind kind)
        {
            return kind == DisasterKind.Sandstorm ||
                   kind == DisasterKind.Heatwave ||
                   kind == DisasterKind.VolcanicEruption;
        }

        private void OnDisasterStartedOrChanged(DisasterInstance instance)
        {
            if (instance == null || manager == null || !SupportsClusterVfx(instance.kind)) return;

            manager.FillInstanceTiles(instance, tileBuffer);
            if (tileBuffer.Count == 0)
                manager.FillAffectedTiles(instance, tileBuffer);
            if (tileBuffer.Count == 0) return;

            EnsureController(instance.instanceId, instance.kind, tileBuffer);
        }

        private void EnsureController(string instanceId, DisasterKind kind, List<GameObject> tiles)
        {
            if (activeControllers.TryGetValue(instanceId, out var existing))
            {
                if (existing is MonoBehaviour mb && mb != null)
                {
                    existing.SyncTiles(tiles);
                    return;
                }
                activeControllers.Remove(instanceId);
            }

            var go = new GameObject($"VFX_{kind}_{instanceId}");
            go.transform.SetParent(transform, false);

            IIsland3DisasterVfxController created = null;
            switch (kind)
            {
                case DisasterKind.Sandstorm:
                    var storm = go.AddComponent<SandstormClusterVfx>();
                    storm.Initialize(tiles);
                    created = storm;
                    break;

                case DisasterKind.Heatwave:
                    var dome = go.AddComponent<HeatwaveDomeVfx>();
                    dome.Initialize(tiles);
                    created = dome;
                    break;

                case DisasterKind.VolcanicEruption:
                    var volcano = go.AddComponent<VolcanicEruptionVfx>();
                    volcano.Initialize(tiles);
                    created = volcano;
                    break;
            }

            if (created != null)
                activeControllers[instanceId] = created;
            else
                Destroy(go);
        }

        private void OnDisasterEnded(DisasterInstance instance)
        {
            if (instance == null || string.IsNullOrEmpty(instance.instanceId)) return;
            if (activeControllers.TryGetValue(instance.instanceId, out var ctrl))
            {
                activeControllers.Remove(instance.instanceId);
                if (ctrl is MonoBehaviour mb && mb != null)
                    ctrl.BeginDismiss();
            }
        }

        private void DismissAll()
        {
            foreach (var pair in activeControllers)
            {
                if (pair.Value is MonoBehaviour mb && mb != null)
                    pair.Value.BeginDismiss();
            }
            activeControllers.Clear();
        }

        private void OnDestroy()
        {
            if (manager != null)
            {
                manager.DisasterStarted -= OnDisasterStartedOrChanged;
                manager.DisasterChanged -= OnDisasterStartedOrChanged;
                manager.DisasterEnded -= OnDisasterEnded;
            }
            if (active == this) active = null;
        }
    }
}
