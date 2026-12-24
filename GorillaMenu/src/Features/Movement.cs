// Every class here is Gated: it only runs in a private modded room and reverts on leaving.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GorillaMenu
{
    public sealed class Fly : Feature
    {
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows)
        {
            rows.Add(Toggle("Fly (button or WASD)", "move.fly"));
            rows.Add(Stepper("Fly speed", "move.flySpeed", 8f, 1f, 2f, 25f));
        }

        public override void FixedTick()
        {
            bool noclip = S.GetBool("move.noclip");
            if (!S.GetBool("move.fly") && !noclip) return;
            var body = Game.Body;
            var cam = Camera.main;
            if (body == null || cam == null) return;
            var keys = Desk.Move(cam.transform);
            float speed = S.GetFloat("move.flySpeed", 8f);
            if (Controls.Held(Controls.FlyButton))
                Game.SetVelocity(body, cam.transform.forward * speed);
            else if (keys.sqrMagnitude > 0.01f)
                Game.SetVelocity(body, keys * speed);
            else if (noclip || S.GetBool("move.fly"))   // hover, so you do not fall through the floor
            {
                Game.SetVelocity(body, Vector3.zero);
                body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            }
        }
    }

    public sealed class Noclip : Feature
    {
        readonly List<Collider> disabled = new List<Collider>();
        float next;
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows) => rows.Add(Toggle("Noclip (hover + fly)", "move.noclip"));

        public override void Tick()
        {
            if (!S.GetBool("move.noclip")) { Revert(); return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;          // catches newly loaded map pieces
            foreach (var c in Object.FindObjectsOfType<MeshCollider>())
                if (c.enabled && !c.isTrigger) { c.enabled = false; disabled.Add(c); }
        }

        public override void Revert()
        {
            foreach (var c in disabled) if (c != null) c.enabled = true;
            disabled.Clear();
            next = 0;
        }
    }

    public sealed class Speed : Feature
    {
        float baseJump = -1, baseMax = -1;
        Component player;
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows) => rows.Add(Stepper("Movement speed x", "move.speed", 1f, 0.1f, 0.5f, 3f));

        // The game rewrites these as modes change, so apply late every frame.
        public override void LateTick()
        {
            float mult = S.GetFloat("move.speed", 1f);
            if (Mathf.Approximately(mult, 1f)) { Revert(); return; }
            player = Game.Player;
            if (player == null) return;
            if (baseJump < 0 && Game.Get(player, "jumpMultiplier") is float j && Game.Get(player, "maxJumpSpeed") is float m)
            { baseJump = j; baseMax = m; }
            if (baseJump < 0) { Game.Warn("GTPlayer speed fields"); return; }
            Game.Set(player, "jumpMultiplier", baseJump * mult);
            Game.Set(player, "maxJumpSpeed", baseMax * mult);
        }

        public override void Revert()
        {
            if (baseJump >= 0 && player != null)
            {
                Game.Set(player, "jumpMultiplier", baseJump);
                Game.Set(player, "maxJumpSpeed", baseMax);
            }
            baseJump = baseMax = -1;
        }
    }

    public sealed class LongArms : Feature
    {
        Transform target;
        Vector3 original;
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows)
        {
            rows.Add(Toggle("Long arms", "move.longArms"));
            rows.Add(Stepper("Arm reach x", "move.armScale", 1.2f, 0.05f, 1.05f, 1.6f));
        }

        public override void Tick()
        {
            if (!S.GetBool("move.longArms")) { Revert(); return; }
            var p = Game.Player;
            if (p == null) return;
            if (target == null) { target = p.transform; original = target.localScale; }
            target.localScale = original * S.GetFloat("move.armScale", 1.2f);
        }

        public override void Revert()
        {
            if (target != null) target.localScale = original;
            target = null;
        }
    }

    public sealed class LowGravity : Feature
    {
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows)
        {
            rows.Add(Toggle("Low gravity", "move.lowGrav"));
            rows.Add(Stepper("Gravity strength", "move.gravity", 0.4f, 0.1f, 0.1f, 0.9f));
        }

        // Counter-force on your own body only; world gravity is never changed.
        public override void FixedTick()
        {
            if (!S.GetBool("move.lowGrav") || S.GetBool("move.noclip")) return;
            var body = Game.Body;
            if (body != null) body.AddForce(-Physics.gravity * (1f - S.GetFloat("move.gravity", 0.4f)), ForceMode.Acceleration);
        }
    }

    public sealed class Teleport : Feature
    {
        const int Spots = 4;
        readonly Vector3?[] saved = new Vector3?[Spots];   // per session: positions differ between maps
        int slot;
        public override Tab Tab => Tab.Movement;

        public override void Rows(List<Row> rows)
        {
            rows.Add(new Row
            {
                Label = () => "Location " + (slot + 1) + (saved[slot].HasValue ? " (saved)" : " (empty)"),
                Minus = () => slot = (slot + Spots - 1) % Spots,
                Plus = () => slot = (slot + 1) % Spots
            });
            rows.Add(new Row { Label = () => "Save where I am standing", Press = () =>
            {
                var p = Game.Player;
                if (Ctx.Permitted && p != null) saved[slot] = p.transform.position;
            } });
            rows.Add(new Row { Label = () => "Teleport to location", Press = () =>
            {
                if (Ctx.Permitted && saved[slot].HasValue) Game.Teleport(saved[slot].Value);
            } });
        }
    }

    public sealed class ResetMovement : Feature
    {
        public override Tab Tab => Tab.Movement;
        public override void Rows(List<Row> rows) => rows.Add(new Row
        {
            Label = () => "Reset movement settings",
            Press = () =>
            {
                S.Reset("move.");
                foreach (var f in Ctx.Features) if (f.Tab == Tab.Movement) f.Revert();
            }
        });
    }
}
