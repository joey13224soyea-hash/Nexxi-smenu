// Emote playback, the radial wheel, the menu preview and the Emotes tab.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMenu
{
    /// Plays an emote by pointing the local rig's head/hand targets at animated stand-ins,
    /// then puts the original targets back.
    public sealed class EmotePlayer : Feature
    {
        public override Tab Tab => Tab.Emotes;
        public override bool Gated => false;   // Play() does its own check

        static readonly string[] Parts = { "leftHand", "rightHand", "head" };
        readonly object[] maps = new object[3];
        readonly Transform[] originals = new Transform[3], proxies = new Transform[3];
        Emote current;
        float time;

        /// Private modded room, or not in a room at all.
        public static bool Allowed => Ctx.Permitted || !Ctx.InRoom;

        Behaviour frozenRig;
        AudioSource music;
        Vector3 anchor; float anchorYaw;

        public void Play(Emote emote)
        {
            Revert();
            if (emote == null || !Allowed) return;
            var rig = Game.LocalRig;
            if (rig == null) { Game.Warn("offlineVRRig"); return; }
            for (int i = 0; i < 3; i++)
            {
                maps[i] = Game.Get(rig, Parts[i]);
                originals[i] = Game.Get(maps[i], "overrideTarget") as Transform;
                if (originals[i] == null) { Game.Warn(Parts[i] + ".overrideTarget"); return; }
            }
            current = emote; time = 0;
            var view = Camera.main;
            if (view != null) { anchor = view.transform.position; anchorYaw = view.transform.eulerAngles.y; }
            // Walk-around mode needs a private modded room: your body stays behind.
            if (Ctx.Permitted && S.GetBool("emote.walk", true) && rig is Behaviour b) { frozenRig = b; b.enabled = false; }
            StartMusic(emote, rig.transform.position);
            for (int i = 0; i < 3; i++)
            {
                proxies[i] = new GameObject("GorillaMenu.Emote." + Parts[i]).transform;
                Object.DontDestroyOnLoad(proxies[i].gameObject);
            }
            Animate();
            for (int i = 0; i < 3; i++) Game.Set(maps[i], "overrideTarget", proxies[i]);
        }

        // An original beat generated in code; a different tune for each emote.
        void StartMusic(Emote e, Vector3 at)
        {
            if (!S.GetBool("emote.music", true)) return;
            const int Rate = 22050;
            var data = new float[Rate * 2];
            int seed = e.Id.Length + e.Id[0];
            int[] scale = { 0, 3, 5, 7, 10, 12 };
            for (int i = 0; i < data.Length; i++)
            {
                int step = i / (Rate / 4);
                float t = (i % (Rate / 4)) / (float)Rate;
                float hz = 220f * Mathf.Pow(2f, scale[(step * seed + step / 3) % 6] / 12f);
                float note = Mathf.Sin(2 * Mathf.PI * hz * i / Rate) * Mathf.Exp(-t * 9f);
                float kick = step % 2 == 0 ? Mathf.Sin(2 * Mathf.PI * 60f * t) * Mathf.Exp(-t * 18f) : 0;
                data[i] = 0.2f * note + 0.35f * kick;
            }
            var clip = AudioClip.Create("beat", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            var go = new GameObject("GorillaMenu.Music");
            Object.DontDestroyOnLoad(go);
            go.transform.position = at;
            music = go.AddComponent<AudioSource>();
            music.clip = clip; music.loop = true; music.spatialBlend = 0.7f;
            music.volume = S.GetFloat("emote.volume", 0.6f);
            music.Play();
        }

        public override void Tick()
        {
            if (current == null) return;
            time += Time.deltaTime;
            // Squeezing both grips also stops an emote.
            if (!Allowed || (frozenRig != null && !Ctx.Permitted) || (frozenRig == null && time >= current.Length) || (Grip(XRNode.LeftHand) && Grip(XRNode.RightHand))) Revert();
            else Animate();
        }

        static bool Grip(XRNode n) =>
            InputDevices.GetDeviceAtXRNode(n).TryGetFeatureValue(CommonUsages.grip, out float v) && v > 0.8f;

        void Animate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var pose = current.At(time % current.Length);
            var yaw = Quaternion.Euler(0, frozenRig != null ? anchorYaw : cam.transform.eulerAngles.y, 0);
            var head = frozenRig != null ? anchor : cam.transform.position;
            Set(0, head + yaw * ToUnity(pose.Left), yaw);
            Set(1, head + yaw * ToUnity(pose.Right), yaw);
            Set(2, head, yaw * Quaternion.Euler(pose.Head.X, pose.Head.Y, pose.Head.Z));
            if (frozenRig == null) return;
            // The rig is switched off, so move its targets ourselves.
            for (int i = 0; i < 3; i++)
                if (Game.Get(maps[i], "rigTarget") is Transform target && proxies[i] != null)
                    target.SetPositionAndRotation(proxies[i].position, proxies[i].rotation);
        }

        void Set(int i, Vector3 p, Quaternion r) { if (proxies[i] != null) proxies[i].SetPositionAndRotation(p, r); }

        public static Vector3 ToUnity(V3 v) => new Vector3(v.X, v.Y, v.Z);

        public override void Revert()
        {
            for (int i = 0; i < 3; i++)
            {
                if (current != null && maps[i] != null && originals[i] != null) Game.Set(maps[i], "overrideTarget", originals[i]);
                if (proxies[i] != null) Object.Destroy(proxies[i].gameObject);
                proxies[i] = null;
            }
            current = null;
            if (frozenRig != null) frozenRig.enabled = true;
            frozenRig = null;
            if (music != null) { Object.Destroy(music.clip); Object.Destroy(music.gameObject); }
            music = null;
        }
    }

    /// The Emotes tab: pick an emote, preview it, favourite it and place it in wheel slots.
    public sealed class EmoteTab : Feature
    {
        public override Tab Tab => Tab.Emotes;
        public override bool Gated => false;

        readonly EmotePlayer player;
        int selected, slot;
        public EmoteTab(EmotePlayer player) { this.player = player; }

        public static string SlotId(int i) => Ctx.Settings.Get("emote.slot" + i, EmoteLibrary.DefaultSlots[i]);
        static bool Favourite(Emote e) => Ctx.Settings.GetBool("emote.fav." + e.Id);

        List<Emote> Ordered()
        {
            var list = new List<Emote>();
            foreach (var e in EmoteLibrary.All) if (Favourite(e)) list.Add(e);
            foreach (var e in EmoteLibrary.All) if (!Favourite(e)) list.Add(e);
            return list;
        }

        public Emote Selected => Ordered()[selected % EmoteLibrary.All.Length];

        void Move(int by)
        {
            int to = (slot + by + 8) % 8;
            string a = SlotId(slot), b = SlotId(to);
            S.Set("emote.slot" + slot, b);
            S.Set("emote.slot" + to, a);
            slot = to;
        }

        public override void Rows(List<Row> rows)
        {
            int n = EmoteLibrary.All.Length;
            rows.Add(new Row
            {
                Label = () => (Favourite(Selected) ? "* " : "") + Selected.Name + " (" + Selected.Category + ")",
                Minus = () => selected = (selected + n - 1) % n,
                Plus = () => selected = (selected + 1) % n
            });
            rows.Add(new Row { Label = () => EmotePlayer.Allowed ? "Play" : "Play (locked here)", Press = () => player.Play(Selected) });
            rows.Add(new Row { Label = () => "STOP EMOTE", Press = player.Revert });
            rows.Add(Toggle("Walk around your body", "emote.walk", true));
            rows.Add(Toggle("Emote music", "emote.music", true));
            rows.Add(Stepper("Music volume", "emote.volume", 0.6f, 0.1f, 0f, 1f));
            rows.Add(new Row { Label = () => "Favourite / unfavourite", Press = () =>
            {
                var e = Selected;
                S.SetBool("emote.fav." + e.Id, !Favourite(e));
                selected = Ordered().IndexOf(e);
            } });
            rows.Add(new Row
            {
                Label = () => "Slot " + (slot + 1) + ": " + (EmoteLibrary.Find(SlotId(slot))?.Name ?? "Empty"),
                Minus = () => slot = (slot + 7) % 8,
                Plus = () => slot = (slot + 1) % 8
            });
            rows.Add(new Row { Label = () => "Put selected emote in slot", Press = () => S.Set("emote.slot" + slot, Selected.Id) });
            rows.Add(new Row { Label = () => "Move slot counter-clockwise", Press = () => Move(-1) });
            rows.Add(new Row { Label = () => "Move slot clockwise", Press = () => Move(1) });
        }
    }

    /// Stick-figure gorilla driven by the same pose functions as the real emotes.
    public sealed class EmotePreview
    {
        readonly EmoteTab tab;
        GameObject root;
        Transform head, left, right;
        LineRenderer armL, armR;
        public EmotePreview(EmoteTab tab) { this.tab = tab; }

        public void Attach(Transform parent, Vector3 at)
        {
            root = Draw.Node("preview", parent, at);
            var t = root.transform;
            Draw.Panel(t, new Vector3(0, 0, 0.09f), 0.19f, 0.25f, 0.025f, Theme.Black, 101);
            var fur = new Color(0.45f, 0.45f, 0.5f);
            Draw.Shape(PrimitiveType.Capsule, t, new Vector3(0, -0.04f, 0), new Vector3(0.055f, 0.04f, 0.04f), fur);
            head = Draw.Shape(PrimitiveType.Sphere, t, new Vector3(0, 0.035f, 0), Vector3.one * 0.05f, fur).transform;
            armL = Draw.Line(t, 0.012f, false); armR = Draw.Line(t, 0.012f, false);
            armL.sortingOrder = armR.sortingOrder = 111;
            Draw.Shape(PrimitiveType.Sphere, head, new Vector3(0, -0.1f, -0.45f), new Vector3(0.6f, 0.45f, 0.3f), Color.black, 112);
            left = Draw.Shape(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.03f, Theme.Accent, 113).transform;
            right = Draw.Shape(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.03f, Theme.Accent, 113).transform;
            armL.positionCount = armR.positionCount = 2;
            armL.startColor = armL.endColor = armR.startColor = armR.endColor = fur;
        }

        public void Tick()
        {
            if (root == null) return;
            var e = tab.Selected;
            var pose = e.At(Time.unscaledTime % e.Length);
            const float K = 0.15f;
            // The figure faces the viewer, so mirror x and z.
            var origin = new Vector3(0, 0.035f, 0);
            left.localPosition = origin + new Vector3(-pose.Left.X, pose.Left.Y, -pose.Left.Z) * K;
            right.localPosition = origin + new Vector3(-pose.Right.X, pose.Right.Y, -pose.Right.Z) * K;
            head.localRotation = Quaternion.Euler(pose.Head.X, -pose.Head.Y, pose.Head.Z);
            var t = root.transform;
            armL.SetPosition(0, t.TransformPoint(0.022f, -0.01f, 0)); armL.SetPosition(1, left.position);
            armR.SetPosition(0, t.TransformPoint(-0.022f, -0.01f, 0)); armR.SetPosition(1, right.position);
        }

        public void Detach()
        {
            if (root != null) Object.Destroy(root);
            root = null;
        }
    }

    /// Hold the wheel button, tilt that controller's stick, release to play. Centre = cancel.
    public sealed class EmoteWheel
    {
        readonly EmotePlayer player;
        readonly Transform[] wedges = new Transform[8];
        readonly MeshRenderer[] backs = new MeshRenderer[8];
        GameObject root;
        int hover = -1;
        float anim;
        bool held;
        public EmoteWheel(EmotePlayer player) { this.player = player; }

        public void Tick()
        {
            var button = Controls.WheelButton;
            bool now = Controls.Held(button);
            if (now && !held && EmotePlayer.Allowed) Open();
            if (!now && held && root != null)
            {
                if (hover >= 0) player.Play(EmoteLibrary.Find(EmoteTab.SlotId(hover)));
                Close();
            }
            held = now;
            if (root == null) return;
            if (!EmotePlayer.Allowed) { Close(); return; }

            var stick = Controls.Stick(Controls.HandOf(button));
            int slot = WheelMath.Slot(stick.x, stick.y);
            if (slot >= 0 && slot != hover)     // keep last choice if the stick springs back before release
            {
                hover = slot;
                Sfx.Click(root.transform.position);
                Controls.Buzz(Controls.HandOf(button));
            }
            if (Controls.Held(Button.LeftStickClick) && button != Button.LeftStickClick) hover = -1;

            anim = Mathf.MoveTowards(anim, 1, Time.unscaledDeltaTime * 7f);
            root.transform.localScale = Vector3.one * Mathf.SmoothStep(0.3f, 1f, anim) * Ctx.Settings.GetFloat("ui.size", 1f);
            float ease = 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime);
            for (int i = 0; i < 8; i++)
            {
                wedges[i].localScale = Vector3.Lerp(wedges[i].localScale, Vector3.one * (i == hover ? 1.2f : 1f), ease);
                backs[i].material.color = Color.Lerp(backs[i].material.color, i == hover ? Theme.Accent : Theme.Black, ease);
            }
        }

        void Open()
        {
            Close();
            var cam = Camera.main;
            if (cam == null) return;
            root = new GameObject("GorillaMenu.Wheel");
            var forward = cam.transform.forward;
            root.transform.position = cam.transform.position + forward * 0.6f;
            root.transform.rotation = Quaternion.LookRotation(forward);
            Draw.Text(root.transform, Vector3.zero, "EMOTES\nclick L-stick\nto cancel", 0.015f, 142, true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                var w = Draw.Node("wedge", root.transform, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * 0.17f).transform;
                Draw.Panel(w, Vector3.zero, 0.098f, 0.098f, 0.048f, Theme.Accent, 138);
                backs[i] = Draw.Panel(w, Vector3.zero, 0.09f, 0.09f, 0.044f, Theme.Black, 139);
                var e = EmoteLibrary.Find(EmoteTab.SlotId(i));
                Draw.Text(w, Vector3.zero, e?.Name.Replace(' ', '\n') ?? "-", 0.018f, 141, true);
                wedges[i] = w;
            }
            hover = -1; anim = 0;
        }

        public void Close()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            hover = -1;
        }
    }
}
