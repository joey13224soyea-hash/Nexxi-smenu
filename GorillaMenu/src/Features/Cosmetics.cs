using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMenu
{
    /// Accessories made by this mod, visible only to you. Does not touch or unlock the game's cosmetics.
    public sealed class Cosmetics : Feature
    {
        public override Tab Tab => Tab.Cosmetics;
        public override bool Gated => false;    // purely local decoration

        GameObject halo;
        readonly LineRenderer[] trails = new LineRenderer[2];
        readonly Vector3[][] history = { new Vector3[14], new Vector3[14] };
        bool trailsLive;

        public override void Rows(List<Row> rows)
        {
            rows.Add(Toggle("Hand trails (only you see)", "cos.trails"));
            rows.Add(Toggle("Halo (look up, only you see)", "cos.halo"));
        }

        public override void LateTick()
        {
            var cam = Camera.main;
            if (cam == null) return;

            if (S.GetBool("cos.halo"))
            {
                if (halo == null)
                {
                    halo = new GameObject("GorillaMenu.Halo");
                    var line = Draw.Line(halo.transform, 0.02f, false);
                    line.useWorldSpace = false; line.loop = true; line.positionCount = 24;
                    for (int i = 0; i < 24; i++)
                        line.SetPosition(i, new Vector3(Mathf.Cos(i * Mathf.PI / 12), 0, Mathf.Sin(i * Mathf.PI / 12)) * 0.14f);
                }
                halo.transform.position = cam.transform.position + Vector3.up * 0.25f;
                halo.GetComponentInChildren<LineRenderer>().startColor =
                    halo.GetComponentInChildren<LineRenderer>().endColor = Theme.Accent;
            }
            else if (halo != null) { Object.Destroy(halo); halo = null; }

            bool on = S.GetBool("cos.trails");
            for (int h = 0; h < 2; h++)
            {
                var node = h == 0 ? XRNode.LeftHand : XRNode.RightHand;
                if (!on || !Controls.Hand(node, out var p, out _))
                {
                    if (trails[h] != null) trails[h].enabled = false;
                    continue;
                }
                if (trails[h] == null)
                {
                    trails[h] = Draw.Line(null, 0.03f, false);
                    Object.DontDestroyOnLoad(trails[h].gameObject);
                    trails[h].positionCount = 14;
                    trailsLive = false;
                }
                var pts = history[h];
                if (!trailsLive || !trails[h].enabled) for (int i = 0; i < pts.Length; i++) pts[i] = p;
                for (int i = pts.Length - 1; i > 0; i--) pts[i] = pts[i - 1];
                pts[0] = p;
                trails[h].enabled = true;
                trails[h].SetPositions(pts);
                trails[h].startColor = Theme.Accent;
                trails[h].endColor = new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0);
            }
            trailsLive = on;
        }
    }
}
