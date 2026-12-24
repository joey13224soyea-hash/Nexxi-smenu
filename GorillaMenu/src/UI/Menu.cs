using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMenu
{
    /// The panel. Point with the right controller and pull the trigger (or left, if attached to the right hand).
    public sealed class Menu
    {
        const int PerPage = 6;
        const float Width = 0.46f, Height = 0.56f;

        sealed class Hit
        {
            public Rect Area; public Action Press; public Transform Visual; public MeshRenderer Back; public Func<bool> On;
            public TextMesh Text; public Func<string> Label;
        }

        readonly List<Hit> hits = new List<Hit>();
        GameObject root;
        Transform pointerDot, highlight;
        TextMesh status, fps;
        LineRenderer laser;
        Tab tab;
        int page, sel;
        readonly List<Row> shown = new List<Row>();
        float nextStick;
        bool open, buttonWas, triggerWas, otherWas, rebuild;
        float anim, frameTime = 0.011f, textTimer, highlightX;
        MeshRenderer border;
        TextMesh title;
        public EmotePreview Preview;

        bool OnHand => Ctx.Settings.GetBool("ui.onHand", true);
        XRNode MenuHand => Controls.HandOf(Controls.MenuButton);
        XRNode PointerHand => MenuHand == XRNode.LeftHand ? XRNode.RightHand : XRNode.LeftHand;

        public void Tick()
        {
            frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, 0.05f);
            TickFps();

            bool button = Controls.Held2 || Desk.Down(UnityEngine.InputSystem.Key.Q);
            if (button && !buttonWas) Toggle();
            buttonWas = button;

            if (root == null) return;
            anim = Mathf.MoveTowards(anim, open ? 1 : 0, Time.unscaledDeltaTime * 5f);
            if (!open && anim <= 0) { Destroy(); return; }
            if (rebuild) Build();
            float eased = 1 + 2.7f * Mathf.Pow(anim - 1, 3) + 1.7f * Mathf.Pow(anim - 1, 2);   // ease-out-back
            root.transform.localScale = Vector3.one * Mathf.Max(0.001f, eased) * Ctx.Settings.GetFloat("ui.size", 1f);

            if (OnHand) Place(false);
            Pointer();
            Navigate();
            Preview?.Tick();

            textTimer -= Time.unscaledDeltaTime;
            if (textTimer <= 0) { textTimer = 0.1f; RefreshText(); }
        }

        void Toggle()
        {
            open = !open;
            if (open)
            {
                if (root == null) { Build(); anim = 0; }
                if (!OnHand) Place(true);
            }
        }

        void Place(bool inFront)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (inFront)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                root.transform.position = cam.transform.position + forward * 0.65f - Vector3.up * 0.08f;
                root.transform.rotation = Quaternion.LookRotation(forward);
            }
            else if (Controls.Hand(MenuHand, out var p, out _))
            {
                root.transform.position = p + Vector3.up * 0.22f;
                root.transform.rotation = Quaternion.LookRotation(root.transform.position - cam.transform.position);
            }
        }

        void Build()
        {
            rebuild = false;
            var pos = root != null ? root.transform.position : Vector3.zero;
            var rot = root != null ? root.transform.rotation : Quaternion.identity;
            Destroy();
            root = new GameObject("GorillaMenu");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.transform.position = pos;
            root.transform.rotation = rot;
            var t = root.transform;

            border = Draw.Panel(t, Vector3.zero, Width + 0.012f, Height + 0.012f, 0.038f, Theme.Accent, 100);
            Draw.Panel(t, Vector3.zero, Width, Height, 0.033f, Theme.Black, 101);
            title = Draw.Text(t, new Vector3(0, 0.245f, 0), "GORILLA MENU", 0.026f, 110);
            status = Draw.Text(t, new Vector3(0, 0.215f, 0), "", 0.015f, 110);

            var tabs = (Tab[])Enum.GetValues(typeof(Tab));
            float tabW = (Width - 0.03f) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var which = tabs[i];
                float x = -Width / 2 + 0.015f + tabW * (i + 0.5f);
                Add(new Vector2(x, 0.175f), tabW - 0.006f, 0.04f, () => which.ToString(),
                    () => { tab = which; page = 0; rebuild = true; }, () => tab == which, 0.012f);
            }
            highlight = Draw.Panel(t, new Vector3(highlightX, 0.148f, 0),
                                   tabW - 0.02f, 0.006f, 0.0025f, Theme.Accent, 105).transform;

            Add(new Vector2(-0.19f, 0.245f), 0.05f, 0.036f, () => "<", () => SwitchTab(-1), null, 0.026f);
            Add(new Vector2(0.19f, 0.245f), 0.05f, 0.036f, () => ">", () => SwitchTab(1), null, 0.026f);
            var rows = new List<Row>();
            foreach (var f in Ctx.Features) if (f.Tab == tab) f.Rows(rows);
            shown.Clear(); shown.AddRange(rows);
            sel = Mathf.Clamp(sel, 0, Mathf.Max(0, rows.Count - 1));
            page = sel / PerPage;
            int pages = Math.Max(1, (rows.Count + PerPage - 1) / PerPage);
            page = ((page % pages) + pages) % pages;
            for (int i = 0; i < PerPage && page * PerPage + i < rows.Count; i++)
            {
                var row = rows[page * PerPage + i];
                float y = 0.11f - i * 0.053f;
                if (row.Minus == null)
                    Add(new Vector2(0, y), Width - 0.04f, 0.045f, row.Label, row.Press, () => Selected(row) || (row.On != null && row.On()), 0.018f);
                else
                {
                    Add(new Vector2(-0.18f, y), 0.06f, 0.045f, () => "-", row.Minus, null, 0.028f);
                    Add(new Vector2(0, y), 0.28f, 0.045f, row.Label, null, () => Selected(row), 0.017f);
                    Add(new Vector2(0.18f, y), 0.06f, 0.045f, () => "+", row.Plus, null, 0.028f);
                }
            }
            if (pages > 1)
            {
                Add(new Vector2(-0.15f, -0.238f), 0.1f, 0.038f, () => "< Prev", () => { sel = Math.Max(0, (page - 1) * PerPage); rebuild = true; }, null, 0.015f);
                Add(new Vector2(0, -0.238f), 0.12f, 0.038f, () => "Page " + (page + 1) + "/" + pages, null, null, 0.015f);
                Add(new Vector2(0.15f, -0.238f), 0.1f, 0.038f, () => "Next >", () => { sel = (page + 1) * PerPage < shown.Count ? (page + 1) * PerPage : 0; rebuild = true; }, null, 0.015f);
            }

            if (tab == Tab.Emotes) Preview?.Attach(t, new Vector3(Width / 2 + 0.11f, 0, 0));

            laser = Draw.Line(t, 0.003f, true);
            laser.positionCount = 2;
            laser.startColor = laser.endColor = Theme.Accent;
            laser.sortingOrder = 120;
            pointerDot = Draw.Panel(t, Vector3.zero, 0.012f, 0.012f, 0.006f, Color.white, 130).transform;
            textTimer = 0;
        }

        void Add(Vector2 at, float w, float h, Func<string> label, Action press, Func<bool> on, float textSize)
        {
            var holder = Draw.Node("button", root.transform, new Vector3(at.x, at.y, -0.002f)).transform;
            var back = Draw.Panel(holder, Vector3.zero, w, h, Mathf.Min(h / 2, 0.014f), Theme.Card, 103);
            var text = Draw.Text(holder, new Vector3(0, 0, -0.001f), label(), textSize, 112);
            hits.Add(new Hit { Area = new Rect(at.x - w / 2, at.y - h / 2, w, h), Press = press, Visual = holder,
                               Back = back, On = on, Text = text, Label = label });
        }

        void RefreshText()
        {
            foreach (var h in hits) h.Text.text = h.Label();
            border.material.color = title.color = highlight.GetComponent<MeshRenderer>().material.color = Theme.Accent;
            laser.startColor = laser.endColor = Theme.Accent;
            status.text = Ctx.Permitted ? "Private modded room: all features unlocked"
                                        : "Gameplay features locked (needs a private modded room)";
            status.color = Ctx.Permitted ? Color.green : new Color(1f, 0.6f, 0.2f);
        }

        void Pointer()
        {
            Hit hover = null;
            bool trigger = Controls.Trigger(PointerHand);
            bool aiming = false;
            if (Controls.Hand(PointerHand, out var origin, out var rotation))
            {
                // Intersect the controller ray with the panel plane, in panel space.
                var o = root.transform.InverseTransformPoint(origin);
                var d = root.transform.InverseTransformDirection(rotation * Vector3.forward);
                if (Mathf.Abs(d.z) > 0.001f && -o.z / d.z > 0)
                {
                    var p = o + d * (-o.z / d.z);
                    if (Mathf.Abs(p.x) < Width / 2 && Mathf.Abs(p.y) < Height / 2)
                    {
                        aiming = true;
                        pointerDot.localPosition = new Vector3(p.x, p.y, -0.006f);
                        laser.SetPosition(0, origin);
                        laser.SetPosition(1, pointerDot.position);
                        foreach (var h in hits)
                            if (h.Press != null && h.Area.Contains(new Vector2(p.x, p.y))) hover = h;
                    }
                }
            }
            laser.enabled = aiming;
            pointerDot.gameObject.SetActive(aiming);

            float ease = 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
            foreach (var h in hits)
            {
                h.Visual.localScale = Vector3.Lerp(h.Visual.localScale, Vector3.one * (h == hover ? 1.06f : 1f), ease);
                var target = h.On != null && h.On() ? Color.Lerp(Theme.Card, Theme.Accent, 0.75f)
                           : h == hover ? Color.Lerp(Theme.Card, Theme.Accent, 0.3f) : Theme.Card;
                h.Back.material.color = Color.Lerp(h.Back.material.color, target, ease);
            }
            var hp = highlight.localPosition;
            float tabW = (Width - 0.03f) / 5;
            hp.x = highlightX = Mathf.Lerp(hp.x, -Width / 2 + 0.015f + tabW * ((int)tab + 0.5f), ease);
            highlight.localPosition = hp;

            // With nothing pointed at, the trigger selects the highlighted row (one-handed use).
            bool other = Controls.Trigger(MenuHand);
            if (hover == null && anim >= 1 && open && ((trigger && !triggerWas) || (other && !otherWas)) && sel < shown.Count)
                Activate(shown[sel]);
            otherWas = other;
            if (trigger && !triggerWas && hover != null && anim >= 1)
            {
                Sfx.Click(pointerDot.position);
                Controls.Buzz(PointerHand);
                hover.Press();
                Ctx.Settings.Save();
                textTimer = 0;     // refresh labels now
            }
            triggerWas = trigger;
        }

        bool Selected(Row row) => sel < shown.Count && shown[sel] == row;

        void SwitchTab(int by)
        {
            tab = (Tab)(((int)tab + by + 5) % 5);
            sel = 0; rebuild = true;
        }

        // Either stick (or the arrow keys): up/down picks a row, left/right adjusts or changes tab.
        void Navigate()
        {
            if (!open || anim < 1) return;
            var a = Controls.Stick(XRNode.LeftHand);
            var b = Controls.Stick(XRNode.RightHand);
            var stick = a.sqrMagnitude > b.sqrMagnitude ? a : b;
            var key = UnityEngine.InputSystem.Keyboard.current;
            int y = Desk.Held(UnityEngine.InputSystem.Key.UpArrow) ? -1 : Desk.Held(UnityEngine.InputSystem.Key.DownArrow) ? 1 : stick.y > 0.6f ? -1 : stick.y < -0.6f ? 1 : 0;
            int x = Desk.Held(UnityEngine.InputSystem.Key.LeftArrow) ? -1 : Desk.Held(UnityEngine.InputSystem.Key.RightArrow) ? 1 : stick.x > 0.6f ? 1 : stick.x < -0.6f ? -1 : 0;
            var row = sel < shown.Count ? shown[sel] : null;
            if (row != null && Desk.Down(UnityEngine.InputSystem.Key.Enter)) Activate(row);
            if (x == 0 && y == 0) { nextStick = 0; return; }
            if (Time.unscaledTime < nextStick) return;
            nextStick = Time.unscaledTime + 0.25f;
            if (y != 0 && shown.Count > 0) { sel = (sel + y + shown.Count) % shown.Count; rebuild = true; }
            else if (row != null && row.Minus != null) { if (x < 0) row.Minus(); else row.Plus(); Ctx.Settings.Save(); textTimer = 0; }
            else SwitchTab(x);
        }

        void Activate(Row row)
        {
            if (row.Press == null) return;
            row.Press(); Ctx.Settings.Save(); textTimer = 0;
        }

        void TickFps()
        {
            var cam = Camera.main;
            if (!Ctx.Settings.GetBool("ui.fps") || cam == null)
            {
                if (fps != null) { UnityEngine.Object.Destroy(fps.gameObject); fps = null; }
                return;
            }
            if (fps == null) fps = Draw.Text(cam.transform, new Vector3(-0.12f, 0.1f, 0.5f), "", 0.014f, 200, true);
            fps.text = Mathf.RoundToInt(1f / Mathf.Max(frameTime, 0.0001f)) + " FPS";
        }

        public void Destroy()
        {
            Preview?.Detach();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            hits.Clear();
        }
    }
}
