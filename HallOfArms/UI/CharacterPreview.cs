using System.Collections.Generic;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // The figure in the Hall of Arms doorway: the real player, filmed by a small camera of our own into a texture. The camera sees only
    // the player's own layers, in a thin slab around the player (near and far planes either side of them), so the world and anyone
    // standing a few steps away are left out. A light of our own, limited to those layers, is switched on only for our render, so the
    // figure is lit at night too and the game's own camera is never affected. Rendered by hand (Camera.Render) only while the panel is
    // shown, so it costs nothing otherwise. Drag the figure to turn it.
    internal sealed class CharacterPreview
    {
        private const float Distance = 3.6f, Height = 0.95f, Fov = 30f, Slab = 1.3f;

        private GameObject _rig;
        private Camera _camera;
        private Light _light;
        private RenderTexture _texture;
        private Player _layersFor;
        private int _mask;
        private float _nextLayerScan;

        public float Yaw;
        public Texture Texture => _texture;

        // For the client rig (0.13.0, D3.7): how many textures the figure has had, and the last one's size.
        public int TexturesMade { get; private set; }
        public int Renders { get; private set; }
        public string TextureSize => _texture != null ? _texture.width + "x" + _texture.height : "none";

        // The first renders, one line each (ms, frame, bag open or shut, a collection inside it): for the client rig (D3.7).
        public readonly List<string> FirstRenders = new List<string>();

        public void Render(Player player, int width, int height)
        {
            if (player == null) return;
            long prof = FrameProfiler.Now();
            Ensure(width, height);
            FrameProfiler.Lap(FrameProfiler.Section.DollTexture, ref prof);

            if (_layersFor != player || Time.time >= _nextLayerScan)
            {
                _mask = LayersOf(player);
                _layersFor = player;
                _nextLayerScan = Time.time + 3f;
            }
            if (_mask == 0) return;

            Vector3 centre = player.transform.position + Vector3.up * Height;
            Quaternion facing = Quaternion.Euler(0f, player.transform.eulerAngles.y + Yaw, 0f);
            Vector3 eye = centre + facing * Vector3.forward * Distance;
            _rig.transform.position = eye;
            _rig.transform.rotation = Quaternion.LookRotation(centre - eye, Vector3.up);

            _camera.cullingMask = _mask;
            _light.cullingMask = _mask;
            _camera.nearClipPlane = Distance - Slab;
            _camera.farClipPlane = Distance + Slab;

            _light.enabled = true;
            bool note = FirstRenders.Count < 8;
            long t0 = note ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            int gc0 = note ? System.GC.CollectionCount(0) : 0;
            try { _camera.Render(); }
            finally { _light.enabled = false; }
            if (note)
            {
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                FirstRenders.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00} ms (frame {1}, bag {2}{3})",
                    ms, Time.frameCount, InventoryGui.IsVisible() ? "open" : "shut", System.GC.CollectionCount(0) != gc0 ? ", a collection inside" : ""));
            }
            Renders++;
            FrameProfiler.Lap(FrameProfiler.Section.DollCamera, ref prof);
        }

        private void Ensure(int width, int height)
        {
            width = Mathf.Clamp(width, 64, 1024);
            height = Mathf.Clamp(height, 64, 1024);
            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                if (_texture != null) { _texture.Release(); Object.Destroy(_texture); }
                _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "VikingOS hall preview", antiAliasing = 2 };
                _texture.Create();
                TexturesMade++;
                if (_camera != null) _camera.targetTexture = _texture;
            }
            if (_rig != null) return;

            _rig = new GameObject("VikingOS hall preview rig");
            Object.DontDestroyOnLoad(_rig);
            _camera = _rig.AddComponent<Camera>();
            _camera.enabled = false;   // rendered by hand
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.fieldOfView = Fov;
            _camera.allowHDR = false;
            _camera.allowMSAA = true;
            _camera.useOcclusionCulling = false;
            _camera.targetTexture = _texture;

            _light = _rig.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.intensity = 1.1f;
            _light.color = new Color(1f, 0.93f, 0.82f);
            _light.shadows = LightShadows.None;
            _light.enabled = false;
        }

        // Every layer the player's visible parts are drawn on (body, hair, armour, held items).
        private static int LayersOf(Player player)
        {
            int mask = 0;
            var seen = new HashSet<int>();
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>(false))
            {
                if (r.GetType().Name == "ParticleSystemRenderer") continue;   // effects, not the body (by name: that module is not referenced)
                if (seen.Add(r.gameObject.layer)) mask |= 1 << r.gameObject.layer;
            }
            return mask;
        }

        public void Dispose()
        {
            if (_rig != null) Object.Destroy(_rig);
            if (_texture != null) { _texture.Release(); Object.Destroy(_texture); }
            _rig = null;
            _texture = null;
        }
    }
}
