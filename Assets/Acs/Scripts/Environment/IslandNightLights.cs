using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumiWorld.Acs
{
    // One billboard batch for the entire world. No colliders, save records or gameplay RNG.
    internal sealed class IslandNightLights : System.IDisposable
    {
        private readonly HexWorldGenerator world;
        private readonly GameObject root;
        private readonly Material material;
        private readonly ParticleSystem motes;
        private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[256];
        private readonly List<(Vector3 position, float seed)> anchors = new List<(Vector3, float)>();
        private readonly List<PlacedCard> cards = new List<PlacedCard>();
        private readonly List<Light> lamps = new List<Light>();
        private double refresh;
        private int count = -1;

        public IslandNightLights(HexWorldGenerator generator)
        {
            world = generator;
            root = new GameObject("Island night lights");
            SceneManager.MoveGameObjectToScene(root, world.gameObject.scene);
            motes = root.AddComponent<ParticleSystem>();
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = motes.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = particles.Length;
            main.playOnAwake = false;
            var emission = motes.emission;
            emission.enabled = false;
            var shape = motes.shape;
            shape.enabled = false;
            material = new Material(Resources.Load<Shader>("VFX/LumiFirefly"));
            motes.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            root.SetActive(false);
        }

        private void Refresh()
        {
            count = world.MapTiles.Count;
            anchors.Clear();
            foreach (var pair in world.MapTiles)
            {
                var hex = pair.Key;
                if (!pair.Value || (hex.Q * 7 + hex.R * 11) % 3 != 0) continue;
                float top = HexBiomeClusterConnector.GetTileHeightLevels(pair.Value).topY;
                anchors.Add((HexMetrics.HexToWorldPosition(hex, top), hex.Q * 4.31f + hex.R * 7.73f));
                if (anchors.Count == particles.Length) break;
            }
            world.GetComponentsInChildren(false, cards);
            int used = 0;
            foreach (var card in cards)
            {
                if (card.CardType != CardType.Building || !world.MapTiles.ContainsKey(card.placedHex)) continue;
                if (used == lamps.Count)
                {
                    var go = new GameObject("Warm building light");
                    go.transform.SetParent(root.transform, false);
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.shadows = LightShadows.None;
                    light.range = 3.25f;
                    light.color = new Color(1, .66f, .28f);
                    lamps.Add(light);
                }
                var lamp = lamps[used++];
                lamp.transform.position = card.transform.position + card.transform.rotation * new Vector3(0, .78f, -1.05f);
                lamp.enabled = true;
                if (used == 24) break;
            }
            for (int i = used; i < lamps.Count; ++i) lamps[i].enabled = false;
        }

        public void Update(double seconds, float strength)
        {
            if (!world || !root) return;
            bool visible = strength > .04f;
            if (visible != root.activeSelf) root.SetActive(visible);
            if (!visible) return;
            if (count != world.MapTiles.Count || seconds >= refresh)
            {
                Refresh();
                refresh = seconds + 1;
            }
            foreach (var lamp in lamps) lamp.intensity = 4.2f * strength;
            int n = 0;
            foreach (var (p, seed) in anchors)
            {
                float t = (float)seconds + seed;
                float pulse = Mathf.SmoothStep(0, 1, .4f + .6f * Mathf.Sin(t * 1.73f + seed));
                particles[n++] = new ParticleSystem.Particle
                {
                    position = p + new Vector3(.63f * Mathf.Sin(.8f*t), .78f + .25f*Mathf.Cos(t), .6f*Mathf.Cos(.57f*t)),
                    startSize = .57f, startLifetime = 2, remainingLifetime = 1,
                    startColor = new Color(1,.72f,.16f,(.16f + .84f*pulse)*strength)
                };
            }
            motes.SetParticles(particles, n);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (material) Object.Destroy(material);
        }
    }
}
