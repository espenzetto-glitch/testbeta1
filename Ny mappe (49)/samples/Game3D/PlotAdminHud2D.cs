#nullable enable
using System;
using System.Numerics;
using Raylib_cs;
using RiftWorld.WorldPlots;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// The same plot admin panel drawn for 2D scenes: a card with colored ON/OFF pills, a limit stepper and a color-coded feed.
/// It reads the rows from Game3DPlotAdmin.Controller and sends clicks back as PlotAdminAction values, exactly like the 3D panel,
/// so nothing is written twice. Call it every frame from your 2D draw code:
///     float used = PlotAdminHud2D.Draw(x: 16, y: 16, width: 420);
/// It uses the mouse position in screen pixels. Returns the height it used, so you can stack other UI below it.
/// </summary>
public static class PlotAdminHud2D
{
    private static readonly Color CardBg = new(30, 32, 38, 235);
    private static readonly Color Line = new(70, 72, 80, 255);
    private static readonly Color TextCol = new(224, 226, 230, 255);
    private static readonly Color DimCol = new(150, 154, 162, 255);
    private static readonly Color OnCol = new(64, 168, 108, 255);
    private static readonly Color OffCol = new(196, 84, 84, 255);
    private static readonly Color Accent = new(52, 112, 196, 255);
    private static readonly Color Btn = new(64, 68, 78, 255);
    private const int Font = 16;

    private static float HeightOf(PlotAdminRow row) => row switch
    {
        SectionRow => 30f,
        ModuleRow => 30f,
        LimitRow => 36f,
        FeedRow => 20f,
        NoteRow => 22f
    };

    public static float Draw(float x, float y, float width)
    {
        var rows = Game3DPlotAdmin.Controller.BuildRows(RiftWorldAdminSession.CanAdmin, 8);
        Vector2 mouse = Rl.GetMousePosition();
        bool click = Rl.IsMouseButtonPressed(MouseButton.Left);

        float total = 16f;
        foreach (PlotAdminRow r in rows) total += HeightOf(r);
        Rl.DrawRectangleRounded(new Rectangle(x, y, width, total), 0.03f, 8, CardBg);

        float cy = y + 8f;
        foreach (PlotAdminRow row in rows)
        {
            float h = HeightOf(row);
            float left = x + 12f, right = x + width - 12f;

            switch (row)
            {
                case SectionRow s:
                    Rl.DrawText(s.Title.ToUpperInvariant(), (int)left, (int)(cy + 8), Font, Accent);
                    Rl.DrawLine((int)left, (int)(cy + h - 2), (int)right, (int)(cy + h - 2), Line);
                    break;

                case ModuleRow m:
                {
                    Rl.DrawText(m.Name, (int)left, (int)(cy + 6), Font, m.Enabled ? TextCol : DimCol);
                    var pill = new Rectangle(right - 64, cy + 3, 64, h - 6);
                    bool hot = m.Editable && Rl.CheckCollisionPointRec(mouse, pill);
                    Rl.DrawRectangleRounded(pill, 0.5f, 8, Shade(m.Enabled ? OnCol : OffCol, hot));
                    DrawCentered(m.Enabled ? "ON" : "OFF", pill, TextCol);
                    if (hot && click) Game3DPlotAdmin.Act(new ToggleModule(m.Name, !m.Enabled));
                    break;
                }

                case LimitRow l:
                {
                    Rl.DrawText("Data limit  " + l.Bytes + " B", (int)left, (int)(cy + 8), Font, TextCol);
                    var plus = new Rectangle(right - 30, cy + 4, 30, h - 8);
                    var minus = new Rectangle(right - 66, cy + 4, 30, h - 8);
                    var reset = new Rectangle(right - 136, cy + 4, 64, h - 8);
                    if (l.Editable)
                    {
                        if (Button(minus, "-", mouse, click)) Game3DPlotAdmin.Act(new ApplyDataLimit(Math.Max(l.Min, l.Bytes / 2)));
                        if (Button(plus, "+", mouse, click)) Game3DPlotAdmin.Act(new ApplyDataLimit((int)Math.Min(l.Max, (long)l.Bytes * 2)));
                        if (Button(reset, "RESET", mouse, click)) Game3DPlotAdmin.Act(new ResetPlotSettings());
                    }
                    break;
                }

                case FeedRow f:
                    Rl.DrawText(Fit(f.Time + "  " + f.Text, width - 24), (int)left, (int)(cy + 2), 14, f.Ok ? OnCol : OffCol);
                    break;

                case NoteRow n:
                    Rl.DrawText(Fit(n.Text, width - 24), (int)left, (int)(cy + 3), 14, DimCol);
                    break;
            }
            cy += h;
        }

        string status = Game3DPlotAdmin.Status;
        if (status.Length > 0) Rl.DrawText(Fit(status, width - 24), (int)(x + 12), (int)(y + total + 4), 14, DimCol);
        return total + (status.Length > 0 ? 22f : 0f);
    }

    private static bool Button(Rectangle r, string text, Vector2 mouse, bool click)
    {
        bool hot = Rl.CheckCollisionPointRec(mouse, r);
        Rl.DrawRectangleRounded(r, 0.25f, 6, hot ? Accent : Btn);
        DrawCentered(text, r, TextCol);
        return hot && click;
    }

    private static Color Shade(Color c, bool hot) =>
        hot ? new Color((byte)Math.Min(255, c.R + 30), (byte)Math.Min(255, c.G + 30), (byte)Math.Min(255, c.B + 30), c.A) : c;

    private static void DrawCentered(string text, Rectangle r, Color color)
    {
        int w = Rl.MeasureText(text, Font);
        Rl.DrawText(text, (int)(r.X + (r.Width - w) / 2f), (int)(r.Y + (r.Height - Font) / 2f), Font, color);
    }

    private static string Fit(string s, float maxWidth)
    {
        if (Rl.MeasureText(s, 14) <= maxWidth) return s;
        while (s.Length > 1 && Rl.MeasureText(s + "..", 14) > maxWidth) s = s[..^1];
        return s + "..";
    }
}
