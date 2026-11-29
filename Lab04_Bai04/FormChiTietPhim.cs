// =============================================================================
// [FILE 3/7] FormChiTietPhim.cs — XEM CHI TIẾT PHIM BẰNG WEBVIEW2 (EDGE CHROMIUM)
// =============================================================================
// VAI TRÒ: Được gọi từ Form1.OpenMovieDetail() khi click vào banner/nút Chi tiết.
// - Nhúng control Microsoft.Web.WebView2 để mở trực tiếp trang chi tiết phim trên betacinemas.vn.
// =============================================================================
using Lab04_Bai04.UI;
using Microsoft.Web.WebView2.WinForms;

namespace Lab04_Bai04;

/// <summary>
/// Hiển thị trang chi tiết phim trên betacinemas.vn bằng WebView2 (nhân Edge Chromium).
/// </summary>
public class FormChiTietPhim : Form
{
    private readonly string _detailUrl;
    private readonly WebView2 _webView;
    private readonly Label _lblStatus;

    private int Px(int logicalPixels) => LogicalToDeviceUnits(logicalPixels);

    public FormChiTietPhim(string movieTitle, string detailUrl)
    {
        _detailUrl = detailUrl;

        Text = $"{movieTitle} — Chi tiết phim";
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.PageBg;

        // Không để cửa sổ lớn hơn vùng làm việc của màn hình
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
        Size = new Size(
            Math.Min(Px(1060), area.Width - Px(40)),
            Math.Min(Px(740), area.Height - Px(40)));

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(52),
            BackColor = Theme.CardBg,
            Padding = new Padding(Px(14), 0, Px(14), 0)
        };

        // Tiêu đề chiếm phần còn lại, tự rút gọn "..." nếu quá dài
        var lblTitle = new Label
        {
            Text = movieTitle,
            Font = Theme.FontHeading,
            ForeColor = Theme.Accent,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Địa chỉ trang: 1 dòng, căn phải, rút gọn "..." (rê chuột sẽ hiện đầy đủ)
        _lblStatus = new Label
        {
            Text = detailUrl,
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Right,
            Width = Px(420),
            TextAlign = ContentAlignment.MiddleRight
        };

        var borderBottom = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = Theme.CardBorder
        };

        // Control thêm đầu tiên (Fill) được xếp bố cục sau cùng
        header.Controls.Add(lblTitle);
        header.Controls.Add(_lblStatus);
        header.Controls.Add(borderBottom);

        _webView = new WebView2
        {
            Dock = DockStyle.Fill
        };

        Controls.Add(_webView);
        Controls.Add(header);

        Shown += FormChiTietPhim_Shown;
    }

    // [KHỞI TẠO WEBVIEW2] Chờ EnsureCoreWebView2Async() sẵn sàng rồi gọi Navigate(_detailUrl) để tải trang chi tiết phim
    private async void FormChiTietPhim_Shown(object? sender, EventArgs e)
    {
        try
        {
            _lblStatus.Text = "Đang tải trang chi tiết...";
            await _webView.EnsureCoreWebView2Async();
            _webView.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                _lblStatus.Text = args.IsSuccess ? _detailUrl : "Không thể tải hoàn chỉnh trang web.";
            };
            _webView.CoreWebView2.Navigate(_detailUrl);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Không thể khởi tạo WebView2.\nChi tiết: {ex.Message}",
                "Lỗi hiển thị chi tiết phim",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}
