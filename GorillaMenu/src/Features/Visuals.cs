using System.Collections.Generic;
using UnityEngine;

namespace GorillaMenu
{
    /// Name tags, distance and outlines. Gated: seeing people through walls is a gameplay advantage.
    public sealed class Visuals : Feature
    {
        sealed class Mark { public GameObject Root; public TextMesh Tag; public LineRenderer Outline; public bool Walls; }

        static readonly string[] ColorNames = { "Accent", "Red", "Green", "Cyan", "Yellow", "White" };
        static readonly Color[] Colors = { Color.clear, Color.red, Color.green, Color.cyan, Color.yellow, Color.white };

        readonly Dictionary<Component, Mark> marks = new Dictionary<Component, Mark>();
        readonly List<Component> gone = new List<Component>();
        List<Component> rigs = new List<Component>();
        float next;

        public override Tab Tab => Tab.Visuals;

        public override void Rows(List<Row> rows)
        {
            rows.Add(Toggle("Name tags", "vis.names"));
            rows.Add(Toggle("Distance", "vis.dist"));
            rows.Add(Toggle("Outlines", "vis.outline"));
            rows.Add(Toggle("Show through walls", "vis.walls", true));
            rows.Add(new Row
            {
                Label = () => "Outline colour: " + ColorNames[ColorIndex],
                Press = () => S.SetInt("vis.color", (ColorIndex + 1) % ColorNames.Length)
            });
            rows.Add(Stepper("Opacity", "vis.alpha", 0.9f, 0.1f, 0.2f, 1f));
            rows.Add(Stepper("Tag size", "vis.size", 1f, 0.25f, 0.5f, 3f));
            rows.Add(Stepper("Max distance (m)", "vis.range", 60f, 10f, 10f, 200f));
        }

        int ColorIndex => Mathf.Clamp(S.GetInt("vis.color", 0), 0, ColorNames.Length - 1);

        public override void LateTick()
        {
            bool names = S.GetBool("vis.names"), dist = S.GetBool("vis.dist"), outline = S.GetBool("vis.outline");
            var cam = Camera.main;
            if ((!names && !dist && !outline) || cam == null) { Revert(); return; }

            if (Time.unscaledTime >= next)          // scene search once a second keeps VR frame time low
            {
                next = Time.unscaledTime + 1f;
                rigs = Game.RemoteRigs();
                gone.Clear();
                foreach (var k in marks.Keys) if (k == null || !rigs.Contains(k)) gone.Add(k);
                foreach (var k in gone) { Object.Destroy(marks[k].Root); marks.Remove(k); }
            }

            bool walls = S.GetBool("vis.walls", true);
            var color = ColorIndex == 0 ? Theme.Accent : Colors[ColorIndex];
            color.a = S.GetFloat("vis.alpha", 0.9f);
            foreach (var rig in rigs)
            {
                if (rig == null) continue;
                if (marks.TryGetValue(rig, out var m) && m.Walls != walls) { Object.Destroy(m.Root); marks.Remove(rig); }
                if (!marks.TryGetValue(rig, out m)) marks[rig] = m = Make(walls);

                var center = rig.transform.position;
                float d = Vector3.Distance(cam.transform.position, center);
                bool visible = rig.gameObject.activeInHierarchy && d <= S.GetFloat("vis.range", 60f);
                m.Root.SetActive(visible);
                if (!visible) continue;

                m.Tag.gameObject.SetActive(names || dist);
                m.Tag.text = (names ? Game.RigName(rig) : "") + (names && dist ? "\n" : "") + (dist ? d.ToString("0") + " m" : "");
                m.Tag.transform.position = center + Vector3.up * 0.55f;
                m.Tag.transform.rotation = Quaternion.LookRotation(m.Tag.transform.position - cam.transform.position);
                m.Tag.transform.localScale = Vector3.one * S.GetFloat("vis.size", 1f) * Mathf.Max(1f, d / 8f);
                m.Tag.color = new Color(1, 1, 1, color.a);

                m.Outline.enabled = outline;
                if (!outline) continue;
                m.Outline.startColor = m.Outline.endColor = color;
                var right = cam.transform.right * 0.28f;
                var up = Vector3.up;
                for (int i = 0; i < 24; i++)     // capsule-shaped ring facing the viewer
                {
                    float a = i * Mathf.PI * 2 / 24;
                    float y = Mathf.Sin(a);
                    m.Outline.SetPosition(i, center + right * Mathf.Cos(a) + up * (y * 0.28f + (y >= 0 ? 0.12f : -0.18f)));
                }
            }
        }

        static Mark Make(bool walls)
        {
            var root = new GameObject("GorillaMenu.Mark");
            var line = Draw.Line(root.transform, 0.015f, walls);
            line.positionCount = 24; line.loop = true;
            return new Mark { Root = root, Outline = line, Walls = walls,
                              Tag = Draw.Text(root.transform, Vector3.zero, "", 0.08f, 90, walls) };
        }

        public override void Revert()
        {
            foreach (var m in marks.Values) if (m.Root != null) Object.Destroy(m.Root);
            marks.Clear();
            rigs.Clear();
            next = 0;
        }
    }
}
