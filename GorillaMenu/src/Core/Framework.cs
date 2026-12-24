using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMenu
{
    public enum Tab { Movement, Visuals, Emotes, Cosmetics, Settings }

    /// One menu line. A row with Minus/Plus is a stepper; otherwise it is a button.
    public sealed class Row
    {
        public Func<string> Label;
        public Action Press, Minus, Plus;
        public Func<bool> On;
    }

    /// Base class for features. Override only what you need, then add the class to Plugin.Awake.
    public abstract class Feature
    {
        protected Settings S => Ctx.Settings;
        public abstract Tab Tab { get; }
        /// True = only runs in a permitted room.
        public virtual bool Gated => true;
        public virtual void Rows(List<Row> rows) { }
        public virtual void Tick() { }
        public virtual void FixedTick() { }
        public virtual void LateTick() { }
        /// Undo every change made to the game. Must be safe to call repeatedly.
        public virtual void Revert() { }

        protected Row Toggle(string label, string key, bool fallback = false) => new Row
        {
            Label = () => label + (S.GetBool(key, fallback) ? "   ON" : "   OFF"),
            On = () => S.GetBool(key, fallback),
            Press = () => S.SetBool(key, !S.GetBool(key, fallback))
        };

        protected Row Stepper(string label, string key, float fallback, float step, float min, float max) => new Row
        {
            Label = () => label + "   " + S.GetFloat(key, fallback).ToString("0.0#"),
            Minus = () => S.Step(key, fallback, -step, min, max),
            Plus = () => S.Step(key, fallback, step, min, max)
        };
    }

    public static class Ctx
    {
        public static Settings Settings;
        public static bool Permitted;          // private modded room
        public static bool InRoom;
        public static readonly List<Feature> Features = new List<Feature>();
    }

    public static class RoomGate
    {
        public static void Refresh()
        {
            bool ok = false, inRoom = true;
            try
            {
                if (Game.ReadRoom(out inRoom, out var visible, out var mode))
                    ok = GatePolicy.Allows(inRoom, visible, mode);
                else inRoom = true;           // unknown: assume the worst
            }
            catch (Exception e) { Game.Warn("room check: " + e.Message); inRoom = true; }
            Ctx.InRoom = inRoom;
            if (Ctx.Permitted && !ok) RevertAll();
            Ctx.Permitted = ok;
        }

        public static void RevertAll()
        {
            foreach (var f in Ctx.Features)
                try { f.Revert(); } catch (Exception e) { Game.Warn("revert " + f.GetType().Name + ": " + e.Message); }
        }
    }

    public enum Button { LeftX, LeftY, RightA, RightB, LeftStickClick, RightStickClick }

    public static class Controls
    {
        public static XRNode HandOf(Button b) =>
            b == Button.LeftX || b == Button.LeftY || b == Button.LeftStickClick ? XRNode.LeftHand : XRNode.RightHand;

        public static bool Held(Button b)
        {
            var usage = b == Button.LeftX || b == Button.RightA ? CommonUsages.primaryButton :
                        b == Button.LeftY || b == Button.RightB ? CommonUsages.secondaryButton :
                        CommonUsages.primary2DAxisClick;
            return InputDevices.GetDeviceAtXRNode(HandOf(b)).TryGetFeatureValue(usage, out bool v) && v;
        }

        public static Vector2 Stick(XRNode hand) =>
            InputDevices.GetDeviceAtXRNode(hand).TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;

        public static bool Trigger(XRNode hand) =>
            InputDevices.GetDeviceAtXRNode(hand).TryGetFeatureValue(CommonUsages.trigger, out float v) && v > 0.6f;

        public static void Buzz(XRNode hand) => InputDevices.GetDeviceAtXRNode(hand).SendHapticImpulse(0, 0.3f, 0.03f);

        /// World pose of a controller, using the camera's parent as the tracking origin.
        public static bool Hand(XRNode hand, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero; rotation = Quaternion.identity;
            var cam = Camera.main;
            var device = InputDevices.GetDeviceAtXRNode(hand);
            if (cam == null || !device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) ||
                !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r)) return false;
            var origin = cam.transform.parent;
            position = origin != null ? origin.TransformPoint(p) : p;
            rotation = origin != null ? origin.rotation * r : r;
            return true;
        }

        // Rebindable actions
        public static Button Bound(string action, Button fallback) =>
            (Button)Mathf.Clamp(Ctx.Settings.GetInt("bind." + action, (int)fallback), 0, 5);
        public static bool Held2 => Held(MenuButton) || Held(Button.RightStickClick);   // right-hand-only users
        public static Button MenuButton => Bound("menu", Button.LeftY);
        public static Button WheelButton => Bound("wheel", Button.LeftX);
        public static Button FlyButton => Bound("fly", Button.RightA);
    }
}
