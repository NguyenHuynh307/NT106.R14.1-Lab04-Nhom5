using System.Drawing.Drawing2D;

namespace Lab04_Bai04.UI;

public static class Theme
{
    public static readonly Color Accent = ColorTranslator.FromHtml("#7A1F3D");
    public static readonly Color AccentHover = ColorTranslator.FromHtml("#92274A");
    public static readonly Color PageBg = ColorTranslator.FromHtml("#F7F7F8");
    public static readonly Color CardBg = ColorTranslator.FromHtml("#FFFFFF");
    public static readonly Color CardBorder = ColorTranslator.FromHtml("#E6E2E4");
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#1F1F23");
    public static readonly Color TextSecondary = ColorTranslator.FromHtml("#686870");

    public static readonly Color SeatBg = ColorTranslator.FromHtml("#121214");
    public static readonly Color SeatStandard = ColorTranslator.FromHtml("#34343A");
    public static readonly Color SeatVip = ColorTranslator.FromHtml("#C2456B");
    public static readonly Color SeatEconomy = ColorTranslator.FromHtml("#8C6D3F");
    public static readonly Color SeatSelected = ColorTranslator.FromHtml("#E11D48");
    public static readonly Color SeatBooked = ColorTranslator.FromHtml("#8A8A8F");

    public static readonly Font FontTitle = new("Segoe UI", 16f, FontStyle.Bold);
    public static readonly Font FontHeading = new("Segoe UI", 11.5f, FontStyle.Bold);
    public static readonly Font FontBody = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font FontSmall = new("Segoe UI", 8.5f, FontStyle.Regular);
    public static readonly Font FontButton = new("Segoe UI", 9.5f, FontStyle.Bold);

    public static void StylePrimaryButton(Button btn, int radius = 8)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = Accent;
        btn.ForeColor = Color.White;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        ApplyRoundedCorners(btn, radius);
    }

    public static void StyleSecondaryButton(Button btn, int radius = 8)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Accent;
        btn.BackColor = CardBg;
        btn.ForeColor = Accent;
        btn.Font = FontButton;
        btn.Cursor = Cursors.Hand;
        ApplyRoundedCorners(btn, radius);
    }

    public static void ApplyRoundedCorners(Control ctrl, int radius = 10)
    {
        void UpdateRegion()
        {
            if (ctrl.Width <= 0 || ctrl.Height <= 0) return;
            using var path = CreateRoundedRect(new Rectangle(0, 0, ctrl.Width, ctrl.Height), radius);
            ctrl.Region = new Region(path);
        }

        UpdateRegion();
        ctrl.SizeChanged += (_, _) => UpdateRegion();
    }

    public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
