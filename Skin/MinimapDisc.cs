using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Skin
{
    // Turns a map picture's square into a disc, so the picture can run past the square and be cut round by the frame's ring.
    // The disc is centred on the square, and its radius is Reach times the square's half-size. Its UVs are the square's own UV
    // mapping carried on past the square's edges, so the picture keeps its scale (the same metres per pixel). The uvRect that
    // Valheim sets every frame still decides what the picture shows, and nothing here touches it.
    //
    // A picture that is not the four vertices of a plain quad is left as it is, so Valheim's own square always comes back.
    public sealed class MinimapDisc : BaseMeshEffect
    {
        private const int Segments = 64;

        private float _reach = 1f;

        // The disc's radius over the square's half-size: 1 is the square's own inscribed disc.
        public float Reach
        {
            get { return _reach; }
            set
            {
                if (Mathf.Approximately(_reach, value)) return;
                _reach = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount != 4) return;

            var quad = new UIVertex[4];
            for (int i = 0; i < 4; i++) vh.PopulateUIVertex(ref quad[i], i);

            // The square's extreme vertices on each side. Its UVs run along its sides, so a flipped UV rect keeps its sign.
            int left = 0, right = 0, bottom = 0, top = 0;
            for (int i = 1; i < 4; i++)
            {
                if (quad[i].position.x < quad[left].position.x) left = i;
                if (quad[i].position.x > quad[right].position.x) right = i;
                if (quad[i].position.y < quad[bottom].position.y) bottom = i;
                if (quad[i].position.y > quad[top].position.y) top = i;
            }

            Vector2 centre = new Vector2(
                (quad[left].position.x + quad[right].position.x) * 0.5f,
                (quad[bottom].position.y + quad[top].position.y) * 0.5f);
            Vector2 half = new Vector2(
                (quad[right].position.x - quad[left].position.x) * 0.5f,
                (quad[top].position.y - quad[bottom].position.y) * 0.5f);
            if (half.x <= 0f || half.y <= 0f) return;

            Vector2 uvCentre = new Vector2(
                (quad[right].uv0.x + quad[left].uv0.x) * 0.5f,
                (quad[top].uv0.y + quad[bottom].uv0.y) * 0.5f);
            Vector2 uvHalf = new Vector2(
                (quad[right].uv0.x - quad[left].uv0.x) * 0.5f,
                (quad[top].uv0.y - quad[bottom].uv0.y) * 0.5f);

            // A fan: the centre, then a rim of Segments points. Each rim point's UV is the square's mapping, carried on.
            Color32 colour = quad[0].color;
            vh.Clear();
            vh.AddVert(centre, colour, uvCentre);
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vh.AddVert(
                    centre + new Vector2(_reach * half.x * cos, _reach * half.y * sin),
                    colour,
                    uvCentre + new Vector2(_reach * uvHalf.x * cos, _reach * uvHalf.y * sin));
            }
            for (int i = 0; i < Segments; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % Segments);
        }
    }
}
