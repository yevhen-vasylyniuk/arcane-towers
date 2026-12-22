using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Обвал будівлі: копія її спрайта розколюється на нерівні шматки, вони падають, підскакують і тануть у пилу.
    /// Сама будівля тим часом уже показує руїни під шматками.
    /// </summary>
    public class BuildingCollapse : MonoBehaviour
    {
        private const float Gravity = 7.5f;
        private const float RestTime = 0.25f;    // скільки шматок лежить, перш ніж почне танути
        private const float FadeTime = 0.4f;

        private class Chunk
        {
            public MeshRenderer sr;
            public Vector2 pos, vel;
            public float floor, spin, angle, delay, rest = -1f;
        }

        private Chunk[] chunks;
        private Mesh[] made;                     // створені під час гри сітки й матеріал треба прибрати самому
        private Material material;
        private static MaterialPropertyBlock block;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private float[] blasts;                  // моменти вторинних вибухів
        private int nextBlast;
        private float time;
        private float height;
        private Vector2 baseCenter;

        /// <summary>Запускає обвал за поточним виглядом body; footY — рівень землі. Викликати до заміни спрайта на руїни.</summary>
        public static void Spawn(SpriteRenderer body, float footY, Transform parent, bool blasts)
        {
            if (body == null || body.sprite == null || VfxManager.TrailMaterial == null) return;
            GameObject go = new GameObject("Vfx_Collapse");
            go.transform.SetParent(parent, true);
            go.AddComponent<BuildingCollapse>().Build(body, footY, blasts);
        }

        private void Build(SpriteRenderer body, float footY, bool withBlasts)
        {
            const int cols = 5, rows = 6;
            Sprite src = body.sprite;
            Rect rect = src.rect;
            float ppu = src.pixelsPerUnit;
            Vector3 scale = body.transform.lossyScale;
            Vector2 min = body.transform.TransformPoint(src.bounds.min);
            height = src.bounds.size.y * scale.y;
            baseCenter = new Vector2(body.transform.position.x, footY);

            // Вузли сітки зсунуті випадково, але спільні для сусідів: разом шматки складають цілий спрайт.
            Vector2[,] grid = new Vector2[cols + 1, rows + 1];
            float cw = rect.width / cols, ch = rect.height / rows;
            for (int x = 0; x <= cols; x++)
                for (int y = 0; y <= rows; y++)
                {
                    float jx = x == 0 || x == cols ? 0f : Random.Range(-0.32f, 0.32f) * cw;
                    float jy = y == 0 || y == rows ? 0f : Random.Range(-0.32f, 0.32f) * ch;
                    grid[x, y] = new Vector2(x * cw + jx, y * ch + jy);
                }

            chunks = new Chunk[cols * rows];
            made = new Mesh[cols * rows];
            Texture2D tex = src.texture;
            material = new Material(VfxManager.TrailMaterial);   // простий спрайтовий шейдер
            material.mainTexture = tex;
            int[] tris = { 0, 1, 2, 0, 2, 3 };
            for (int x = 0; x < cols; x++)
                for (int y = 0; y < rows; y++)
                {
                    int i = y * cols + x;
                    Vector2[] quad = { grid[x, y], grid[x, y + 1], grid[x + 1, y + 1], grid[x + 1, y] };
                    Vector2 mid = (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f;
                    Vector3[] verts = new Vector3[4];
                    Vector2[] uv = new Vector2[4];
                    for (int k = 0; k < 4; k++)
                    {
                        verts[k] = (quad[k] - mid) / ppu;
                        uv[k] = new Vector2((rect.x + quad[k].x) / tex.width, (rect.y + quad[k].y) / tex.height);
                    }
                    Mesh mesh = new Mesh();
                    mesh.vertices = verts;
                    mesh.uv = uv;
                    mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                    mesh.triangles = tris;
                    mesh.RecalculateBounds();
                    made[i] = mesh;

                    GameObject go = new GameObject("Chunk");
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = scale;
                    Chunk c = new Chunk();
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    c.sr = go.AddComponent<MeshRenderer>();
                    c.sr.sharedMaterial = material;
                    c.sr.sortingLayerID = body.sortingLayerID;
                    c.sr.sortingOrder = body.sortingOrder + 3;
                    c.pos = min + new Vector2(mid.x / ppu * scale.x, mid.y / ppu * scale.y);
                    float side = (mid.x / rect.width - 0.5f) * 2f, up = mid.y / rect.height;
                    c.floor = Mathf.Min(c.pos.y, footY + Random.Range(-0.12f, 0.2f) * height);
                    c.vel = new Vector2(side * Random.Range(0.3f, 1.1f) + Random.Range(-0.3f, 0.3f), Random.Range(0f, 1.3f) * up);
                    c.spin = Random.Range(-170f, 170f) * (0.4f + up);
                    c.delay = 0.12f + up * 0.2f + Random.Range(0f, 0.14f);    // спершу підламується низ
                    chunks[i] = c;
                    Place(c, 1f);
                }

            blasts = withBlasts ? new[] { 0.2f, 0.45f, 0.75f } : new float[0];
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            time += dt;
            if (nextBlast < blasts.Length && time >= blasts[nextBlast])
            {
                nextBlast++;
                Vector2 at = baseCenter + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.5f)) * height;
                VfxManager.Spawn(VfxId.Explosion, at, height * Random.Range(0.25f, 0.4f));
            }

            bool any = false;
            for (int i = 0; i < chunks.Length; i++)
            {
                Chunk c = chunks[i];
                if (!c.sr.enabled) continue;
                any = true;
                float alpha = 1f;
                if (time < c.delay)
                {
                    Place(c, 1f, Random.Range(-0.02f, 0.02f));       // тремтить перед падінням
                    continue;
                }
                if (c.rest >= 0f)
                {
                    c.rest += dt;
                    alpha = 1f - Mathf.Clamp01((c.rest - RestTime) / FadeTime);
                    if (alpha <= 0f) { c.sr.enabled = false; continue; }
                }
                else
                {
                    c.vel.y -= Gravity * dt;
                    c.pos += c.vel * dt;
                    c.angle += c.spin * dt;
                    if (c.pos.y <= c.floor && c.vel.y < 0f)
                    {
                        c.pos.y = c.floor;
                        if (c.vel.y < -2.2f)
                        {
                            MicroParticles.Dust(c.pos, height * 0.2f, 1, new Vector2(c.vel.x, 0f), 0.5f, c.sr.sortingOrder + 1);
                            c.vel = new Vector2(c.vel.x * 0.5f, -c.vel.y * 0.22f);
                            c.spin *= 0.5f;
                        }
                        else c.rest = 0f;
                    }
                }
                Place(c, alpha);
            }
            if (!any && nextBlast >= blasts.Length) Destroy(gameObject);
        }

        private static void Place(Chunk c, float alpha, float shake = 0f)
        {
            c.sr.transform.SetPositionAndRotation(new Vector3(c.pos.x + shake, c.pos.y, 0f), Quaternion.Euler(0f, 0f, c.angle));
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(ColorId, new Color(1f, 1f, 1f, alpha));
            c.sr.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (made == null) return;
            for (int i = 0; i < made.Length; i++) if (made[i] != null) Destroy(made[i]);
        }
    }
}
