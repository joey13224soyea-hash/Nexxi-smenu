using System.Collections.Generic;

namespace GorillaMenu
{
    public sealed class SettingsTab : Feature
    {
        static readonly string[] Names = { "Violet", "Cyan", "Lime", "Orange", "Pink" };
        static readonly float[][] Presets =
        {
            new[] { 0.55f, 0.35f, 1f }, new[] { 0.1f, 0.85f, 1f }, new[] { 0.5f, 1f, 0.2f },
            new[] { 1f, 0.55f, 0.1f }, new[] { 1f, 0.3f, 0.65f }
        };

        public override Tab Tab => Tab.Settings;
        public override bool Gated => false;

        void Preset()
        {
            int i = (S.GetInt("ui.preset", 0) + 1) % Names.Length;
            S.SetInt("ui.preset", i);
            S.SetFloat("ui.r", Presets[i][0]); S.SetFloat("ui.g", Presets[i][1]); S.SetFloat("ui.b", Presets[i][2]);
        }

        // Two actions can never share a button: cycling skips ones already in use.
        Row Bind(string label, string action, Button fallback) => new Row
        {
            Label = () => label + ": " + Controls.Bound(action, fallback),
            Press = () =>
            {
                int next = (int)Controls.Bound(action, fallback);
                do next = (next + 1) % 6;
                while ((Button)next == Controls.MenuButton || (Button)next == Controls.WheelButton || (Button)next == Controls.FlyButton);
                S.SetInt("bind." + action, next);
            }
        };

        public override void Rows(List<Row> rows)
        {
            rows.Add(new Row { Label = () => "Accent preset: " + Names[S.GetInt("ui.preset", 0) % Names.Length], Press = Preset });
            rows.Add(Stepper("Red", "ui.r", 0.55f, 0.1f, 0f, 1f));
            rows.Add(Stepper("Green", "ui.g", 0.35f, 0.1f, 0f, 1f));
            rows.Add(Stepper("Blue", "ui.b", 1f, 0.1f, 0f, 1f));
            rows.Add(Stepper("Menu size", "ui.size", 1f, 0.1f, 0.6f, 1.6f));
            rows.Add(new Row
            {
                Label = () => "Menu position: " + (S.GetBool("ui.onHand", true) ? "On hand" : "In front (reopen)"),
                Press = () => S.SetBool("ui.onHand", !S.GetBool("ui.onHand", true))
            });
            rows.Add(Bind("Menu button", "menu", Button.LeftY));
            rows.Add(Bind("Wheel button", "wheel", Button.LeftX));
            rows.Add(Bind("Fly button", "fly", Button.RightA));
            rows.Add(new Row { Label = () => Desk.Typing ? "Code: " + Desk.Code.Text + "_ (Enter)" : Game.Status != "" ? Game.Status : "Join a code (keyboard, J)", Press = Desk.Code.Begin });
            rows.Add(Toggle("Sound effects", "ui.sound", true));
            rows.Add(Toggle("FPS counter", "ui.fps"));
            rows.Add(new Row { Label = () => "Reset to default settings", Press = () => { RoomGate.RevertAll(); S.Reset(); } });
        }
    }
}
