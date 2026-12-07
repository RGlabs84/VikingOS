using System.Collections.Generic;

namespace BarrkUI.HallOfArms
{
    // The runes Hall of Arms carves, as straight strokes in a unit box (x 0..1 left to right, y 0..1 top to bottom). Runes were cut
    // into wood and stone with straight strokes, which is why they need no font: NorseArt rasterises these. Pure data.
    //
    // Elder Futhark for the sockets (the rune chosen for each slot's meaning: ᛒ for the mail shirt, ᛏ Tyr on the sword hand, ᚠ wealth
    // for the treasure-finding Wishbone, ᛋ the sun through the mist, ᚦ the thorn for the arrows, ᚨ Odin for a spellbook) and Younger
    // Futhark for the title,
    // "ᚼᛅᛚᛚ ᚢᚠ ᛅᚱᛘᛋ" (Hall of Arms).
    internal static class RuneStrokes
    {
        // Each stroke is a polyline: x0, y0, x1, y1, ...
        private static readonly Dictionary<char, float[][]> _runes = new Dictionary<char, float[][]>
        {
            ['ᚺ'] = new[] { new[] { .25f, 0f, .25f, 1f }, new[] { .75f, 0f, .75f, 1f }, new[] { .25f, .32f, .75f, .62f } },
            ['ᚾ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .28f, .34f, .72f, .62f } },
            ['ᛒ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, 0f, .72f, .25f, .3f, .5f, .72f, .75f, .3f, 1f } },
            ['ᛚ'] = new[] { new[] { .35f, 0f, .35f, 1f }, new[] { .35f, 0f, .72f, .32f } },
            ['ᚲ'] = new[] { new[] { .72f, .12f, .3f, .5f, .72f, .88f } },
            ['ᛗ'] = new[] { new[] { .22f, 0f, .22f, 1f }, new[] { .78f, 0f, .78f, 1f }, new[] { .22f, 0f, .78f, .42f }, new[] { .78f, 0f, .22f, .42f } },
            ['ᚱ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, 0f, .72f, .24f, .3f, .48f, .74f, 1f } },
            ['ᛃ'] = new[] { new[] { .46f, .14f, .2f, .42f, .46f, .7f }, new[] { .54f, .3f, .8f, .58f, .54f, .86f } },
            ['ᛈ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, 0f, .72f, .26f, .72f, .02f }, new[] { .3f, 1f, .72f, .74f, .72f, .98f } },
            ['ᛇ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .5f, 0f, .78f, .22f }, new[] { .5f, 1f, .22f, .78f } },
            ['ᛏ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .18f, .32f, .5f, 0f, .82f, .32f } },
            ['ᛉ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .5f, .46f, .18f, .06f }, new[] { .5f, .46f, .82f, .06f } },
            ['ᚠ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, .36f, .78f, .04f }, new[] { .3f, .62f, .78f, .3f } },
            ['ᛋ'] = new[] { new[] { .66f, 0f, .3f, .42f, .7f, .58f, .34f, 1f } },
            ['ᛊ'] = new[] { new[] { .66f, 0f, .3f, .42f, .7f, .58f, .34f, 1f } },
            ['ᚨ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, .04f, .74f, .34f }, new[] { .3f, .3f, .74f, .6f } },
            ['ᚹ'] = new[] { new[] { .3f, 0f, .3f, 1f }, new[] { .3f, 0f, .72f, .26f, .3f, .52f } },
            ['ᚦ'] = new[] { new[] { .32f, 0f, .32f, 1f }, new[] { .32f, .26f, .72f, .5f, .32f, .74f } },
            // Younger Futhark, for the title
            ['ᚼ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .2f, .25f, .8f, .75f }, new[] { .8f, .25f, .2f, .75f } },
            ['ᛅ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .22f, .62f, .78f, .34f } },
            ['ᚢ'] = new[] { new[] { .3f, 1f, .3f, 0f, .72f, .34f, .72f, 1f } },
            ['ᛘ'] = new[] { new[] { .5f, 0f, .5f, 1f }, new[] { .2f, 0f, .5f, .36f, .8f, 0f } }
        };

        public static bool TryGet(char rune, out float[][] strokes) => _runes.TryGetValue(rune, out strokes);

        public const string Title = "ᚼᛅᛚᛚ ᚢᚠ ᛅᚱᛘᛋ";
    }
}
