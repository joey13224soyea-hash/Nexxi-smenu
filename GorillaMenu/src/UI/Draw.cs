// Procedural drawing: rounded panels, text, lines and click sounds. No asset files needed.
using System.Collections.Generic;
using UnityEngine;

namespace GorillaMenu
{
    public static class Theme
    {
        public static Color Accent => new Color(
            Ctx.Settings.GetFloat("ui.r", 0.55f), Ctx.Settings.GetFloat("ui.g", 0.35f), Ctx.Settings.GetFloat("ui.b", 1f));
        public static readonly Color Black = new Color(0.02f, 0.02f, 0.03f, 0.96f);
        public static readonly Color Card = new Color(0.11f, 0.11f, 0.14f, 1f);
    }

    public static class Draw
    {
        static Shader shader;
        static Font font;

        public static Material Mat(Color color, bool onTop = false)
        {
            if (shader == null)
                shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default") ?? Shader.Find("GUI/Text Shader");
            var m = new Material(shader) { color = color };
            m.SetInt("unity_GUIZTestMode", onTop ? 8 : 4);   // 8 = draw through walls
            return m;
        }

        public static GameObject Node(string name, Transform parent, Vector3 position)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        public static MeshRenderer Panel(Transform parent, Vector3 position, float w, float h, float radius, Color color, int order)
        {
            var go = Node("panel", parent, position);
            const int Seg = 6;
            var verts = new List<Vector3> { Vector3.zero };
            var corners = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= Seg; i++)
                {
                    float a = (c * 90f + i * 90f / Seg) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(corners[c].x * (w / 2 - radius) + Mathf.Cos(a) * radius,
                                          corners[c].y * (h / 2 - radius) + Mathf.Sin(a) * radius, 0));
                }
            var tris = new List<int>();
            int n = verts.Count - 1;
            for (int i = 1; i <= n; i++) { tris.Add(0); tris.Add(i % n + 1); tris.Add(i); }
            var mesh = new Mesh();
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            var colors = new Color[verts.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.colors = colors;
            mesh.uv = new Vector2[verts.Count];
            go.AddComponent<MeshFilter>().mesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.material = Mat(color);
            r.sortingOrder = order;
            return r;
        }

        public static TextMesh Text(Transform parent, Vector3 position, string text, float height, int order, bool onTop = false)
        {
            var go = Node("text", parent, position);
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial" }, 64);
            var t = go.AddComponent<TextMesh>();
            t.font = font; t.fontSize = 64; t.characterSize = height * 10f / 64f;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
            t.color = Color.white; t.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.material = font.material;
            if (onTop) r.material.SetInt("unity_GUIZTestMode", 8);
            r.sortingOrder = order;
            return t;
        }

        public static LineRenderer Line(Transform parent, float width, bool onTop)
        {
            var line = Node("line", parent, Vector3.zero).AddComponent<LineRenderer>();
            line.material = Mat(Color.white, onTop);
            line.startWidth = line.endWidth = width;
            line.useWorldSpace = true;
            return line;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color, int order = 110)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());   // decorations must never touch the player
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.material = Mat(color);
            r.sortingOrder = order;
            return go;
        }
    }

    public static class Sfx
    {
        static AudioSource source;
        static AudioClip click;

        public static void Click(Vector3 at)
        {
            if (!Ctx.Settings.GetBool("ui.sound", true)) return;
            if (source == null)
            {
                var go = new GameObject("GorillaMenu.Sfx");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.spatialBlend = 0.5f;
                var data = new float[1323];
                for (int i = 0; i < data.Length; i++)
                    data[i] = Mathf.Sin(i * 2 * Mathf.PI * 880 / 44100f) * (1f - (float)i / data.Length) * 0.25f;
                click = AudioClip.Create("click", data.Length, 1, 44100, false);
                click.SetData(data, 0);
            }
            source.transform.position = at;
            source.PlayOneShot(click);
        }
    }
}
