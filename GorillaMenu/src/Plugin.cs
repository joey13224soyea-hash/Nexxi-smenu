using System;
using System.IO;
using BepInEx;

namespace GorillaMenu
{
    [BepInPlugin("local.gorillamenu", "Gorilla Menu", "1.5.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        Menu menu;
        EmoteWheel wheel;

        void Awake()
        {
            Game.Log = m => Logger.LogWarning(m);
            Ctx.Settings = new Settings(Path.Combine(Paths.ConfigPath, "GorillaMenu.settings"));

            var emotes = new EmotePlayer();
            var emoteTab = new EmoteTab(emotes);
            // Add new features here. Order here = order of rows in each tab.
            Ctx.Features.Clear();
            Ctx.Features.AddRange(new Feature[]
            {
                new Fly(), new Noclip(), new Speed(), new LongArms(), new LowGravity(), new Teleport(), new ResetMovement(),
                new Visuals(), emoteTab, emotes, new Cosmetics(), new SettingsTab()
            });
            menu = new Menu { Preview = new EmotePreview(emoteTab) };
            wheel = new EmoteWheel(emotes);
        }

        void Update()
        {
            RoomGate.Refresh();
            var code = Desk.TickTyping();
            if (code != null) Game.Join(code);
            if (Desk.Down(UnityEngine.InputSystem.Key.J)) Desk.Code.Begin();
            Safe(menu.Tick);
            Safe(wheel.Tick);
            foreach (var f in Ctx.Features) if (!f.Gated || Ctx.Permitted) Safe(f.Tick);
        }

        void FixedUpdate()
        {
            RoomGate.Refresh();     // physics can run before Update after leaving a room
            foreach (var f in Ctx.Features) if (!f.Gated || Ctx.Permitted) Safe(f.FixedTick);
        }

        void LateUpdate()
        {
            foreach (var f in Ctx.Features) if (!f.Gated || Ctx.Permitted) Safe(f.LateTick);
        }

        // One broken feature (say, after a game update) must not take the others down.
        static void Safe(Action action)
        {
            try { action(); }
            catch (Exception e) { Game.Warn(e.GetType().Name + " " + e.Message); }
        }

        void OnDestroy() => Shutdown();
        void OnApplicationQuit() => Shutdown();

        void Shutdown()
        {
            RoomGate.RevertAll();
            menu?.Destroy();
            wheel?.Close();
            Ctx.Settings?.Save();
        }
    }
}
