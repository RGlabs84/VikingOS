using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BarrkUI.Configuration;
using Newtonsoft.Json;
using UnityEngine;

namespace BarrkUI.Skin
{
    // The UO-style art skin: pictures drawn in place of parts of Valheim's interface. The art lives in the VALtimaOnline mod: a folder
    // that VALtimaOnline writes, in Valheim's user folder beside the worlds (see Folder). VikingOS only READS it and ships no pictures,
    // because the art is VALtimaOnline's to deliver (the user's decision, 2026-10-05). The player's own UO art is Electronic Arts'
    // artwork, and it is never shipped with VikingOS.
    //
    // The contract with VALtimaOnline (agreed 2026-10-04) is two files in that folder:
    //   manifest.json   { "format": 1, "items": [ { "id", "file", "width", "height", ... } ] }
    //   skin.json       { "format": 1, "roles": { "<role>": { "item": "<id>", "slice": [l, t, r, b] } } }
    // Only the fields named here are read; every other field is ignored, so the generator can grow without
    // breaking this. "slice" is the 9-slice inset of the native picture, in pixels from each edge. It is optional:
    // without it the whole picture stretches. The item "radar-facet1" carries the placement fields the minimap
    // picture needs (see MinimapSkin). The paperdoll's arch and plaque come from its item (see PaperdollSkin).
    //
    // Failure is always local. A missing folder, an unreadable file, a picture whose size disagrees with the
    // manifest, or an inset that does not fit makes that ONE role fall back to Valheim's own art. The log says so
    // once. Nothing here throws into OnGUI.
    // What the player chose for the art. Auto is the default: the look is on in VALtima mode, which is while this client is in
    // a world that runs VALtimaOnline (single player included), and off elsewhere. On draws it always, and Off never does.
    internal enum UoArtSkinMode
    {
        Auto,
        On,
        Off,
    }

    internal static class UoArtSkin
    {
        // The roles VikingOS draws. VikingOS defines the names; VALtimaOnline decides which picture fills each.
        public const string InventoryPanel = "inventory.panel";
        public const string MinimapFrameSmall = "minimap.frame.small";
        public const string MinimapFrameLarge = "minimap.frame.large";
        public const string ContainerPanel = "container.panel";
        public const string PaperdollFrame = "paperdoll.frame";

        // The roles this build draws. A role outside this list is ignored rather than warned about: the generator may carry more.
        private static readonly string[] DrawnRoles = { InventoryPanel, MinimapFrameSmall, MinimapFrameLarge, ContainerPanel, PaperdollFrame };

        // Every sprite this makes is named with this prefix, so anything drawing one (PanelTheme's sweeps and its copy
        // checks) can recognise it as ours by name, the way it recognises its own gilt sprites.
        public const string SpriteNamePrefix = "VikingOS uo-art ";

        // Pictures that are not panel backgrounds (the paperdoll frame) use this prefix instead. The panel theme claims any sprite
        // with SpriteNamePrefix as one of its own panels, and would then re-skin and restore the paperdoll picture.
        public const string PictureNamePrefix = "VikingOS uo-picture ";

        private const int SupportedFormat = 1;

        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, ManifestItem> _items = new Dictionary<string, ManifestItem>();
        private static readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, ManifestItem> _roleItems = new Dictionary<string, ManifestItem>();
        private static bool _loaded;
        private static int _generation;

        // ImageConversion.LoadImage, bound by exact signature via reflection - the same reason as EmoteRenderer's
        // copy: the module also declares ReadOnlySpan overloads, and a direct call fails CS0518 on net48.
        private static readonly MethodInfo LoadImageMethod =
            typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) })
            ?? typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });

        // Valheim's user folder, beside the worlds: VALtimaOnline/uo-art. It sits outside every profile, so Gale's profile exports never
        // carry the player's art (the peer's finding, 2026-10-05). The one place this path is spelled out.
        public static string Folder => Path.Combine(UnityEngine.Application.persistentDataPath, "VALtimaOnline", "uo-art");

        // Whether the player has the skin switched on at all. Everything in this namespace checks it first, so with the
        // switch off nothing is read and nothing is drawn.
        public static bool Enabled
        {
            get
            {
                if (ConfigManager.uoArtSkin == null) return false;

                switch (ConfigManager.uoArtSkin.Value)
                {
                    case UoArtSkinMode.On:
                        return true;
                    case UoArtSkinMode.Auto:
                        return ValtimaMode.Active;
                    default:
                        return false;
                }
            }
        }

        // Bumped by Reset, so anything built from the art can tell that what it was built from has been replaced.
        public static int Generation => _generation;

        // The sprite a role should draw, or null when it should draw Valheim's own art: the switch is off, the folder has no
        // art, or this role did not load. Reads the folder once; cheap after that.
        public static Sprite SpriteFor(string role)
        {
            if (!Enabled) return null;

            EnsureLoaded();
            return _sprites.TryGetValue(role, out Sprite sprite) ? sprite : null;
        }

        // A manifest item by id, or null. Reads the folder once.
        public static ManifestItem Item(string id)
        {
            if (!Enabled || id == null) return null;

            EnsureLoaded();
            return _items.TryGetValue(id, out ManifestItem item) ? item : null;
        }

        // The manifest item a drawn role was cut from, for the geometry it carries beside its picture (the paperdoll's arch and
        // plaque). Null when the role is off or absent, exactly as SpriteFor is.
        public static ManifestItem ItemForRole(string role)
        {
            if (!Enabled || role == null) return null;

            EnsureLoaded();
            return _roleItems.TryGetValue(role, out ManifestItem item) ? item : null;
        }

        // The picture of a manifest item, read and checked once. Null if it cannot be read; the failure is logged once.
        public static Texture2D TextureFor(ManifestItem item)
        {
            if (item == null || item.id == null) return null;

            if (_textures.TryGetValue(item.id, out Texture2D cached)) return cached;

            Texture2D texture = LoadTexture(item);
            _textures[item.id] = texture;
            return texture;
        }

        // Forgets what was read, so the next call reads the folder again - for after VALtimaOnline regenerates the art or the
        // player flips the switch. Sprites already handed out stay alive for as long as their callers hold them.
        public static void Reset()
        {
            _sprites.Clear();
            _items.Clear();
            _textures.Clear();
            _roleItems.Clear();
            _loaded = false;
            _generation++;
        }

        // Whether a sprite was made here, judged by its name. Sprites are never destroyed, so reference alone would not
        // survive a Reset; the name is the same test PanelTheme already uses for its own sprites.
        public static bool IsOurs(Sprite sprite) =>
            sprite != null && sprite.name != null && sprite.name.StartsWith(SpriteNamePrefix, StringComparison.Ordinal);

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            try
            {
                Load();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"uo-art skin: could not read {Folder} (non-fatal, Valheim's own art stays). Reason: {ex.Message}");
            }

            Plugin.Log.LogInfo($"uo-art skin: {_sprites.Count} role(s) drawn from the VALtimaOnline folder");
        }

        // The folder's manifest and skin. Without both files the folder is absent, which is the usual case: most players never
        // generate it.
        private static void Load()
        {
            string manifestPath = Path.Combine(Folder, "manifest.json");
            string skinPath = Path.Combine(Folder, "skin.json");

            if (!File.Exists(manifestPath) || !File.Exists(skinPath)) return;

            ManifestFile manifest = JsonConvert.DeserializeObject<ManifestFile>(File.ReadAllText(manifestPath));
            SkinFile skin = JsonConvert.DeserializeObject<SkinFile>(File.ReadAllText(skinPath));
            if (manifest?.format != SupportedFormat || skin?.format != SupportedFormat || manifest.items == null || skin.roles == null)
            {
                Plugin.Log.LogWarning($"uo-art skin: {manifestPath} and {skinPath} are not format {SupportedFormat} files with items and roles (non-fatal, Valheim's own art stays).");
                return;
            }

            foreach (ManifestItem item in manifest.items)
            {
                if (item != null && item.id != null) _items[item.id] = item;
            }

            foreach (KeyValuePair<string, RoleEntry> role in skin.roles)
            {
                // A role this build does not draw is ignored rather than warned about: the generator may carry more.
                if (Array.IndexOf(DrawnRoles, role.Key) < 0) continue;

                // A role that cannot be read is left to Valheim's own art. Its neighbours still load.
                try
                {
                    Sprite sprite = MakeSprite(role.Key, role.Value);
                    if (sprite != null) _sprites[role.Key] = sprite;
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning($"uo-art skin: role \"{role.Key}\" could not be read (non-fatal, Valheim's own art stays for it). Reason: {ex.Message}");
                }
            }
        }

        private static Texture2D LoadTexture(ManifestItem item)
        {
            string path = item.file == null ? null : Path.Combine(Folder, item.file);
            if (path == null || !File.Exists(path))
            {
                Plugin.Log.LogWarning($"uo-art skin: item \"{item.id}\" has no picture on disk (non-fatal, Valheim's own art stays for what it fills).");
                return null;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = SpriteNamePrefix + item.id,
                hideFlags = HideFlags.HideAndDontSave,   // runtime textures are discarded on scene loads unless kept
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            if (!LoadPng(texture, File.ReadAllBytes(path)) || texture.width != item.width || texture.height != item.height)
            {
                UnityEngine.Object.Destroy(texture);
                Plugin.Log.LogWarning($"uo-art skin: picture \"{item.file}\" did not load at the size its manifest entry gives (non-fatal, Valheim's own art stays for what it fills).");
                return null;
            }

            return texture;
        }

        private static Sprite MakeSprite(string role, RoleEntry entry)
        {
            if (entry == null || entry.item == null || !_items.TryGetValue(entry.item, out ManifestItem item))
            {
                Plugin.Log.LogWarning($"uo-art skin: role \"{role}\" names no item in the manifest, so Valheim's own art stays for it.");
                return null;
            }

            Texture2D texture = TextureFor(item);
            if (texture == null) return null;

            _roleItems[role] = item;   // kept beside the sprite: a role's item carries geometry the paperdoll needs

            Vector4 border = Vector4.zero;
            if (entry.slice != null)
            {
                if (IsInset(entry.slice, texture.width, texture.height))
                {
                    // Unity counts a sprite's border from its bottom-left corner: left, bottom, right, top.
                    border = new Vector4(entry.slice[0], entry.slice[3], entry.slice[2], entry.slice[1]);
                }
                else
                {
                    Plugin.Log.LogWarning($"uo-art skin: the slice for \"{role}\" does not fit its picture, so the picture stretches whole.");
                }
            }

            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = (role == PaperdollFrame ? PictureNamePrefix : SpriteNamePrefix) + role;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static bool LoadPng(Texture2D texture, byte[] bytes)
        {
            if (LoadImageMethod == null) return false;

            object[] args = LoadImageMethod.GetParameters().Length == 3
                ? new object[] { texture, bytes, false }
                : new object[] { texture, bytes };

            return (bool)LoadImageMethod.Invoke(null, args);
        }

        // [left, top, right, bottom] as distances from each edge, leaving room in the middle for the picture to stretch.
        private static bool IsInset(int[] slice, int width, int height)
        {
            if (slice.Length != 4) return false;

            int left = slice[0], top = slice[1], right = slice[2], bottom = slice[3];
            return left >= 0 && top >= 0 && right >= 0 && bottom >= 0
                && left + right < width && top + bottom < height;
        }

        // The two files VALtimaOnline writes. Only the fields named here are read. Newtonsoft fills these by reflection,
        // which the compiler cannot see, so the "never assigned" warning is noise here and is silenced for this block only.
#pragma warning disable CS0649
        public sealed class ManifestFile
        {
            public int format;
            public List<ManifestItem> items;
        }

        public sealed class ManifestItem
        {
            public string id;
            public string file;
            public int width;
            public int height;

            // Placement for the radar picture only (MinimapSkin reads these; no other item has them). A radar item is
            // shaped one of two ways: facet (UO tiles under one fixed transform, facet/tiles_per_px/canvas_origin/
            // metres_per_tile/world_origin_canvas) or world (the picture's own metre bounds, world_min_m/world_max_m,
            // for a world whose layout no single facet transform covers). Both shapes carry world_seed.
            public int facet;
            public int tiles_per_px;
            public int[] origin_tile;
            public int[] canvas_origin;
            public double metres_per_tile;        // one UO tile in metres; 0 when the item leaves it out
            public double[] world_origin_canvas;  // canvas index of Valheim's (0,0): the sample point (N-1)/2 on an N-pixel canvas
            public string world_seed;
            public double[] world_min_m;          // [x, z] of the picture's south-west corner, in world metres (world shape only)
            public double[] world_max_m;          // [x, z] of the picture's north-east corner, in world metres (world shape only)

            // Paperdoll only (PaperdollSkin reads these; no other item has them). Each is [x, y, w, h] in picture pixels from
            // the top-left corner: "window" is the arch the figure shows through, "plaque" is where the character's name sits.
            public int[] window;
            public int[] plaque;
        }

        public sealed class SkinFile
        {
            public int format;
            public Dictionary<string, RoleEntry> roles;
        }

        public sealed class RoleEntry
        {
            public string item;
            public int[] slice;
        }
#pragma warning restore CS0649
    }
}
