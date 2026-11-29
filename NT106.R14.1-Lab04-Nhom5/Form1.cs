using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace NT106.R14._1_Lab04_Nhom5;

public partial class Form1 : Form
{
    private static readonly Color Accent = ColorTranslator.FromHtml("#7A1F3D");
    private static readonly Color SoftAccentBg = ColorTranslator.FromHtml("#F6E9EE");
    private static readonly Color PageBg = ColorTranslator.FromHtml("#F7F7F8");
    private static readonly Color CardBg = ColorTranslator.FromHtml("#FFFFFF");
    private static readonly Color CardBorder = ColorTranslator.FromHtml("#E6E2E4");
    private static readonly Color TextPrimary = ColorTranslator.FromHtml("#1F1F23");
    private static readonly Color TextSecondary = ColorTranslator.FromHtml("#686870");

    private int Px(int logicalPixels) => LogicalToDeviceUnits(logicalPixels);

    public Form1()
    {
        InitializeComponent();
        BuildMenuUi();
    }

    private void BuildMenuUi()
    {
        Controls.Clear();
        Text = "NT106.R14.1 - Lab 4 - Nhóm 5 (Menu điều hướng)";
        Size = new Size(Px(700), Px(640));
        MinimumSize = new Size(Px(620), Px(560));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = PageBg;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(96),
            BackColor = CardBg,
            Padding = new Padding(Px(24), Px(14), Px(24), Px(12))
        };

        var lblTitle = new Label
        {
            Text = "Lab 4 — Truyền thông với Web Server trong C#",
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Accent,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = Px(36)
        };

        var lblSub = new Label
        {
            Text = "Lớp NT106.R14.1 • Nhóm 5 • Chọn bài tập cần chạy (miễn Bài 5, Bài 6)",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = Px(24)
        };

        var headerBorder = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = CardBorder };
        header.Controls.Add(lblSub);
        header.Controls.Add(lblTitle);
        header.Controls.Add(headerBorder);

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(Px(24), Px(16), Px(24), Px(16)),
            BackColor = PageBg
        };

        var items = new (string Code, string Title, string Desc, Action OnOpen)[]
        {
            ("Bài 01", "Hiển thị nội dung HTML (WebRequest)", "HTTP GET bằng WebRequest / WebResponse + StreamReader UTF-8", () => new Lab04_Bai01.Form1().Show(this)),
            ("Bài 02", "Download nội dung trang web thành file HTML", "Tải file HTML cục bộ và hiển thị lên Form bằng WebClient", () => new Lab04_Bai02.Bai2().Show(this)),
            ("Bài 03", "Web Browser cơ bản (WebView2 + HtmlAgilityPack)", "Duyệt web, Down Files HTML, Down Resources ảnh, View Source", () => new Lab04_Bai03.Form1().Show(this)),
            ("Bài 04", "Quản lý phòng vé v4 (Crawl + JSON + WebView2)", "Crawl betacinemas.vn, ProgressBar, xem chi tiết, chọn ghế & đặt vé", () => new Lab04_Bai04.Form1().Show(this)),
            ("Bài 07", "Hôm nay ăn gì? v4 (REST API + Auth + Random)", "Đăng ký, Đăng nhập Bearer Token, Thêm/Xóa món, phân trang & Random", OpenBai07Flow)
        };

        foreach (var item in items)
            flow.Controls.Add(CreateItemCard(item.Code, item.Title, item.Desc, item.OnOpen));

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = Px(62),
            BackColor = CardBg,
            Padding = new Padding(Px(24), Px(12), Px(24), Px(12))
        };
        var footerBorder = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = CardBorder };

        var btnApi = new Button
        {
            Text = "Khởi chạy Backend API Bài 7 (Lab04_Bai07_Api)",
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = SoftAccentBg,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnApi.FlatAppearance.BorderSize = 0;
        ApplyRounded(btnApi, 8);
        btnApi.Click += (_, _) => StartBai07Api();

        footer.Controls.Add(btnApi);
        footer.Controls.Add(footerBorder);

        flow.SizeChanged += (_, _) =>
        {
            int w = Math.Max(Px(520), flow.ClientSize.Width - flow.Padding.Horizontal - Px(6));
            foreach (Control c in flow.Controls) c.Width = w;
        };

        Controls.Add(flow);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private Panel CreateItemCard(string code, string title, string desc, Action onOpen)
    {
        var card = new Panel
        {
            Width = Px(620),
            Height = Px(76),
            BackColor = CardBg,
            Margin = new Padding(0, 0, 0, Px(10)),
            Padding = new Padding(Px(14), Px(10), Px(14), Px(10))
        };
        ApplyRounded(card, 10);

        var btnOpen = new Button
        {
            Text = $"Mở {code}",
            Dock = DockStyle.Right,
            Width = Px(112),
            FlatStyle = FlatStyle.Flat,
            BackColor = Accent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOpen.FlatAppearance.BorderSize = 0;
        ApplyRounded(btnOpen, 8);
        btnOpen.Click += (_, _) =>
        {
            try { onOpen(); }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể mở {code}:\n{ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        var info = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 0, Px(12), 0),
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = $"{code} — {title}",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = Px(26)
        };

        var lblDesc = new Label
        {
            Text = desc,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Regular),
            ForeColor = TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = Px(22)
        };

        info.Controls.Add(lblDesc);
        info.Controls.Add(lblTitle);

        card.Controls.Add(info);
        card.Controls.Add(btnOpen);
        return card;
    }

    private void OpenBai07Flow()
    {
        while (true)
        {
            DialogResult loginResult;
            using (var loginForm = new Lab04_Bai07.FormDangNhap())
            {
                loginResult = loginForm.ShowDialog(this);
            }

            if (loginResult != DialogResult.OK || string.IsNullOrWhiteSpace(Lab04_Bai07.Services.SessionContext.AccessToken))
                break;

            string? tagAfterClose;
            using (var mainForm = new Lab04_Bai07.FormTrangChinh())
            {
                mainForm.ShowDialog(this);
                tagAfterClose = mainForm.Tag as string;
            }

            if (tagAfterClose == "REOPEN_LOGIN")
                continue;

            break;
        }
    }

    private void StartBai07Api()
    {
        string? dir = AppContext.BaseDirectory;
        string? apiProj = null;
        for (int i = 0; i < 6 && dir != null; i++)
        {
            string candidate = Path.Combine(dir, "Lab04_Bai07_Api", "Lab04_Bai07_Api.csproj");
            if (File.Exists(candidate))
            {
                apiProj = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }

        if (apiProj == null)
        {
            MessageBox.Show("Không tìm thấy Lab04_Bai07_Api.csproj. Hãy chạy `dotnet run --project Lab04_Bai07_Api` từ thư mục Solution.", "Thông báo");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/k dotnet run --project \"{apiProj}\"",
            UseShellExecute = true
        });
    }

    private static void ApplyRounded(Control ctrl, int radius)
    {
        void UpdateRegion()
        {
            if (ctrl.Width <= 0 || ctrl.Height <= 0) return;
            int d = radius * 2;
            using var path = new GraphicsPath();
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(ctrl.Width - d, 0, d, d, 270, 90);
            path.AddArc(ctrl.Width - d, ctrl.Height - d, d, d, 0, 90);
            path.AddArc(0, ctrl.Height - d, d, d, 90, 90);
            path.CloseFigure();
            ctrl.Region = new Region(path);
        }
        UpdateRegion();
        ctrl.SizeChanged += (_, _) => UpdateRegion();
    }
}
