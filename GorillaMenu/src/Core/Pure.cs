// Logic with no Unity or game dependencies, so it can be unit tested.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GorillaMenu
{
    public static class GatePolicy
    {
        /// Allowed only in a private room running a modded gamemode. Anything unknown means "no".
        public static bool Allows(bool inRoom, bool? isVisible, string gameMode) =>
            inRoom && isVisible == false && gameMode != null &&
            gameMode.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// Typed room code: letters and digits only, 12 at most.
    public sealed class CodeEntry
    {
        public bool Active { get; private set; }
        public string Text { get; private set; } = "";
        public void Begin() { Active = true; Text = ""; }
        public void Cancel() { Active = false; Text = ""; }
        public void Type(char c) { if (Active && Text.Length < 12 && c < 128 && char.IsLetterOrDigit(c)) Text += char.ToUpperInvariant(c); }
        public void Backspace() { if (Text.Length > 0) Text = Text.Substring(0, Text.Length - 1); }
        public string Submit() { if (!Active || Text.Length == 0) return null; var t = Text; Cancel(); return t; }
    }

    public static class WheelMath
    {
        /// Slot 0 is at the top, counting clockwise. Returns -1 inside the dead zone.
        public static int Slot(float x, float y, int slots = 8, float deadZone = 0.5f)
        {
            if (x * x + y * y < deadZone * deadZone) return -1;
            double angle = Math.Atan2(x, y) * 180.0 / Math.PI;
            if (angle < 0) angle += 360;
            double size = 360.0 / slots;
            return (int)((angle + size / 2) / size) % slots;
        }
    }

    public sealed class Settings
    {
        readonly Dictionary<string, string> values = new Dictionary<string, string>();
        readonly string path;
        public bool Dirty { get; private set; }

        public Settings(string path) { this.path = path; Load(); }

        public string Get(string key, string fallback) =>
            values.TryGetValue(key, out var v) ? v : fallback;

        public void Set(string key, string value)
        {
            if (values.TryGetValue(key, out var old) && old == value) return;
            values[key] = value; Dirty = true;
        }

        public bool GetBool(string key, bool fallback = false) =>
            bool.TryParse(Get(key, ""), out var v) ? v : fallback;
        public void SetBool(string key, bool value) => Set(key, value.ToString());

        public float GetFloat(string key, float fallback) =>
            float.TryParse(Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) &&
            !float.IsNaN(v) && !float.IsInfinity(v) ? v : fallback;
        public void SetFloat(string key, float value) => Set(key, value.ToString("R", CultureInfo.InvariantCulture));

        public int GetInt(string key, int fallback) => int.TryParse(Get(key, ""), out var v) ? v : fallback;
        public void SetInt(string key, int value) => Set(key, value.ToString());

        public void Step(string key, float fallback, float delta, float min, float max) =>
            SetFloat(key, (float)Math.Round(Math.Min(max, Math.Max(min, GetFloat(key, fallback) + delta)), 2));

        public void Reset(string prefix = "")
        {
            foreach (var key in new List<string>(values.Keys))
                if (key.StartsWith(prefix, StringComparison.Ordinal)) { values.Remove(key); Dirty = true; }
        }

        void Load()
        {
            try
            {
                if (!File.Exists(path)) return;
                foreach (var line in File.ReadAllLines(path))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) values[line.Substring(0, i)] = line.Substring(i + 1);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Save()
        {
            if (!Dirty) return;
            try
            {
                var lines = new List<string>();
                foreach (var kv in values) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(path, lines);
                Dirty = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    /// Hand positions are metres relative to the head (x right, y up, z forward).
    public struct Pose { public V3 Left, Right, Head; }

    public sealed class Emote
    {
        public readonly string Id, Name, Category;
        public readonly float Length;
        public readonly Func<float, Pose> At;
        public Emote(string id, string name, string category, float length, Func<float, Pose> at)
        { Id = id; Name = name; Category = category; Length = length; At = at; }
    }

    // To add an emote, add one line to All. It appears in the menu automatically.
    public static class EmoteLibrary
    {
        static float S(float t, float hz) => (float)Math.Sin(t * hz * Math.PI * 2);
        static V3 V(float x, float y, float z) => new V3(x, y, z);
        static Pose P(V3 l, V3 r, V3 head = default(V3)) => new Pose { Left = l, Right = r, Head = head };
        static readonly V3 RestL = new V3(-0.3f, -0.45f, 0.15f), RestR = new V3(0.3f, -0.45f, 0.15f);

        public static readonly Emote[] All =
        {
            new Emote("wave", "Wave", "Waves", 3f, t => P(RestL, V(0.4f + 0.15f * S(t, 2), 0.15f, 0.2f), V(0, 0, 8 * S(t, 1)))),
            new Emote("bigwave", "Big Wave", "Waves", 3f, t => P(V(-0.35f + 0.2f * S(t, 1.5f), 0.3f, 0.15f), V(0.35f + 0.2f * S(t, 1.5f), 0.3f, 0.15f))),
            new Emote("disco", "Disco", "Dances", 6f, t => { bool up = S(t, 1) > 0; return P(V(-0.25f, -0.35f, 0.15f), V(up ? 0.45f : -0.15f, up ? 0.3f : -0.45f, 0.25f), V(up ? -10 : 10, up ? 20 : -20, 0)); }),
            new Emote("robot", "Robot", "Dances", 6f, t => { int k = (int)(t * 3) % 4; return P(V(-0.35f, k < 2 ? 0f : -0.3f, k % 2 == 0 ? 0.45f : 0.2f), V(0.35f, k < 2 ? -0.3f : 0f, k % 2 == 0 ? 0.2f : 0.45f), V(0, k % 2 == 0 ? 25 : -25, 0)); }),
            new Emote("roll", "Arm Roll", "Dances", 5f, t => P(V(-0.12f, -0.25f + 0.15f * S(t, 1.5f), 0.35f + 0.15f * S(t + 1 / 6f, 1.5f)), V(0.12f, -0.25f - 0.15f * S(t, 1.5f), 0.35f - 0.15f * S(t + 1 / 6f, 1.5f)), V(8 * S(t, 3), 0, 0))),
            new Emote("cheer", "Cheer", "Celebrate", 3f, t => P(V(-0.3f, 0.25f + 0.15f * S(t, 3), 0.15f), V(0.3f, 0.25f + 0.15f * S(t, 3), 0.15f), V(-15, 0, 0))),
            new Emote("pump", "Fist Pump", "Celebrate", 2.5f, t => P(RestL, V(0.25f, -0.05f + 0.25f * S(t, 2), 0.3f), V(10 * S(t, 2), 0, 0))),
            new Emote("clap", "Clap", "Celebrate", 3f, t => { float x = 0.04f + 0.18f * Math.Abs(S(t, 1.5f)); return P(V(-x, -0.2f, 0.4f), V(x, -0.2f, 0.4f)); }),
            new Emote("chest", "Chest Beat", "Funny", 3f, t => P(V(-0.12f, -0.3f, 0.2f + 0.15f * S(t, 3)), V(0.12f, -0.3f, 0.2f - 0.15f * S(t, 3)), V(-10, 0, 0))),
            new Emote("shrug", "Shrug", "Funny", 2.5f, t => P(V(-0.5f, -0.2f, 0.25f), V(0.5f, -0.2f, 0.25f), V(0, 0, 18))),
            new Emote("facepalm", "Facepalm", "Funny", 3f, t => P(RestL, V(0.03f, -0.02f, 0.18f), V(25, 6 * S(t, 1), 0))),
            new Emote("flap", "Bird Flap", "Funny", 4f, t => P(V(-0.5f, -0.15f + 0.25f * S(t, 2), 0.05f), V(0.5f, -0.15f + 0.25f * S(t, 2), 0.05f), V(10 * S(t, 2), 0, 0))),
        };

        public static readonly string[] DefaultSlots = { "wave", "disco", "cheer", "chest", "robot", "clap", "shrug", "flap" };

        public static Emote Find(string id)
        {
            foreach (var e in All) if (e.Id == id) return e;
            return null;
        }
    }
}
