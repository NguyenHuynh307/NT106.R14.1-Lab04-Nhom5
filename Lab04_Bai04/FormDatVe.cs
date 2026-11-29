// =============================================================================
// [FILE 4/7] FormDatVe.cs — GIAO DIỆN CHỌN GHẾ (NỀN TỐI) & HIỂN THỊ HÓA ĐƠN ĐẶT VÉ
// =============================================================================
// VAI TRÒ: Được gọi từ Form1.OpenBookingPlaceholder() khi nhân viên bấm "Đặt vé".
// LUỒNG CHẠY:
//   1. Mở Form -> Shown gọi ReloadSoldSeatsAsync() nạp các ghế đã bán từ BookingRepository (khóa & hiện dấu ×).
//   2. Nhân viên chọn ghế -> SeatButton_Click() thêm/bỏ ghế -> UpdateSummary() tính tổng tiền tạm tính.
//   3. Bấm "Đặt vé" -> BtnBook_Click() gọi BookingRepository.BookSeatsAtomicAsync() -> ShowReceiptDialog() hiện hóa đơn ngay.
// =============================================================================
using System.Globalization;
using System.Text;
using Lab04_Bai04.Models;
using Lab04_Bai04.Services;
using Lab04_Bai04.UI;

namespace Lab04_Bai04;

/// <summary>
/// Màn hình Chọn ghế & Đặt vé theo phong cách Cineplex tối giản (sơ đồ ghế nền tối #121214).
/// Áp dụng đúng công thức Lab 2 Bài 5: Tiền ghế = Giá vé chuẩn × Hệ số suất chiếu × Hệ số ghế.
/// </summary>
public class FormDatVe : Form
{
    private static readonly CultureInfo ViCulture = new("vi-VN");

    private readonly MovieInfo _movie;
    private readonly BookingRepository _repo;
    private readonly Dictionary<string, Button> _seatButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _selectedSeats = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _soldSeats = new(StringComparer.OrdinalIgnoreCase);

    private TextBox _txtCustomer = null!;
    private ComboBox _cboRoom = null!;
    private ComboBox _cboShowtime = null!;
    private NumericUpDown _numBasePrice = null!;
    private Label _lblSelectedSummary = null!;
    private Label _lblTotalAmount = null!;
    private Button _btnBook = null!;

    private int Px(int logicalPixels) => LogicalToDeviceUnits(logicalPixels);
    private static int TextHeight(Font font) => TextRenderer.MeasureText("Ag", font).Height;

    public FormDatVe(MovieInfo movie, BookingRepository repo)
    {
        _movie = movie;
        _repo = repo;

        BuildUi();
        Shown += async (_, _) => await ReloadSoldSeatsAsync();
    }

    private void BuildUi()
    {
        Text = $"Đặt vé — {_movie.Title}";
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.PageBg;
        Font = Theme.FontBody;

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
        Size = new Size(
            Math.Min(Px(820), area.Width - Px(40)),
            Math.Min(Px(700), area.Height - Px(40)));
        MinimumSize = new Size(Px(680), Px(600));

        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(176),
            BackColor = Theme.CardBg,
            Padding = new Padding(Px(20), Px(12), Px(20), Px(12))
        };

        var lblMovie = new Label
        {
            Text = _movie.Title,
            Font = Theme.FontTitle,
            ForeColor = Theme.Accent,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontTitle) + Px(6)
        };

        var tblInputs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 2,
            Padding = new Padding(0, Px(8), 0, 0),
            BackColor = Color.Transparent
        };
        tblInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28f));
        tblInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        tblInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        tblInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        tblInputs.RowStyles.Add(new RowStyle(SizeType.Absolute, TextHeight(Theme.FontSmall) + Px(6)));
        tblInputs.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        tblInputs.Controls.Add(MakeFieldLabel("Họ tên khách hàng *"), 0, 0);
        tblInputs.Controls.Add(MakeFieldLabel("Phòng chiếu"), 1, 0);
        tblInputs.Controls.Add(MakeFieldLabel("Suất chiếu (Lab 2)"), 2, 0);
        tblInputs.Controls.Add(MakeFieldLabel("Giá vé chuẩn (VNĐ)"), 3, 0);

        _txtCustomer = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "Nhập tên khách hàng...",
            Font = Theme.FontBody,
            Margin = new Padding(0, Px(2), Px(10), 0)
        };

        _cboRoom = new ComboBox
        {
            Dock = DockStyle.Top,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = Theme.FontBody,
            Margin = new Padding(0, Px(2), Px(10), 0)
        };
        _cboRoom.Items.AddRange(new object[] { "Phòng 1", "Phòng 2", "Phòng 3" });
        _cboRoom.SelectedIndex = 0;
        _cboRoom.SelectedIndexChanged += async (_, _) => await ReloadSoldSeatsAsync();

        _cboShowtime = new ComboBox
        {
            Dock = DockStyle.Top,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = Theme.FontBody,
            Margin = new Padding(0, Px(2), Px(10), 0)
        };
        foreach (var st in ShowtimeOption.All)
            _cboShowtime.Items.Add(st);
        _cboShowtime.SelectedIndex = 0;
        _cboShowtime.SelectedIndexChanged += async (_, _) => await ReloadSoldSeatsAsync();

        _numBasePrice = new NumericUpDown
        {
            Dock = DockStyle.Top,
            Minimum = 10000,
            Maximum = 500000,
            Increment = 5000,
            ThousandsSeparator = true,
            Value = 70000,
            Font = Theme.FontBody,
            Margin = new Padding(0, Px(2), 0, 0)
        };
        _numBasePrice.ValueChanged += (_, _) => UpdateSummary();

        tblInputs.Controls.Add(_txtCustomer, 0, 1);
        tblInputs.Controls.Add(_cboRoom, 1, 1);
        tblInputs.Controls.Add(_cboShowtime, 2, 1);
        tblInputs.Controls.Add(_numBasePrice, 3, 1);

        var topBorder = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = Theme.CardBorder
        };

        topPanel.Controls.Add(tblInputs);
        topPanel.Controls.Add(lblMovie);
        topPanel.Controls.Add(topBorder);

        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = Px(92),
            BackColor = Theme.CardBg,
            Padding = new Padding(Px(20), Px(12), Px(20), Px(12))
        };

        var bottomBorder = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Theme.CardBorder
        };

        var leftSummary = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };

        _lblSelectedSummary = new Label
        {
            Text = "Chưa chọn ghế nào",
            Font = Theme.FontBody,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontBody) + Px(4)
        };

        _lblTotalAmount = new Label
        {
            Text = "0 đ",
            Font = Theme.FontTitle,
            ForeColor = Theme.Accent,
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontTitle) + Px(4)
        };

        leftSummary.Controls.Add(_lblTotalAmount);
        leftSummary.Controls.Add(_lblSelectedSummary);

        _btnBook = new Button
        {
            Text = "Đặt vé",
            Dock = DockStyle.Right,
            Width = Px(160),
            Enabled = false
        };
        Theme.StylePrimaryButton(_btnBook, 10);
        _btnBook.Click += BtnBook_Click;

        bottomPanel.Controls.Add(leftSummary);
        bottomPanel.Controls.Add(_btnBook);
        bottomPanel.Controls.Add(bottomBorder);

        var darkStage = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.SeatBg,
            Padding = new Padding(Px(28), Px(18), Px(28), Px(14))
        };

        var screenBar = new Label
        {
            Text = "M À N   H Ì N H",
            Dock = DockStyle.Top,
            Height = Px(30),
            Font = Theme.FontButton,
            ForeColor = Color.Silver,
            BackColor = ColorTranslator.FromHtml("#26262C"),
            TextAlign = ContentAlignment.MiddleCenter
        };
        Theme.ApplyRoundedCorners(screenBar, 6);

        var legendPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = Px(44),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, Px(6), 0, 0)
        };
        legendPanel.Controls.Add(MakeLegendItem("Ghế thường (×1)", Theme.SeatStandard));
        legendPanel.Controls.Add(MakeLegendItem("Ghế VIP (×2)", Theme.SeatVip));
        legendPanel.Controls.Add(MakeLegendItem("Ghế rìa (×0,25)", Theme.SeatEconomy));
        legendPanel.Controls.Add(MakeLegendItem("Đang chọn", Theme.SeatSelected));
        legendPanel.Controls.Add(MakeLegendItem("Đã đặt (×)", Theme.SeatBooked));

        var seatGrid = BuildSeatGrid();

        darkStage.Controls.Add(seatGrid);
        darkStage.Controls.Add(legendPanel);
        darkStage.Controls.Add(screenBar);

        Controls.Add(darkStage);
        Controls.Add(bottomPanel);
        Controls.Add(topPanel);
    }

    // [DỰNG SƠ ĐỒ 15 GHẾ] Tạo lưới 3 hàng (A, B, C) x 5 cột (1..5) trên nền tối #121214
    private TableLayoutPanel BuildSeatGrid()
    {
        string[] rows = { "A", "B", "C" };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 3,
            Padding = new Padding(Px(10), Px(20), Px(10), Px(14)),
            BackColor = Color.Transparent
        };

        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
        for (int c = 0; c < 5; c++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        for (int r = 0; r < 3; r++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));

        int gap = Px(8);
        for (int r = 0; r < rows.Length; r++)
        {
            var rowLabel = new Label
            {
                Text = rows[r],
                Font = Theme.FontHeading,
                ForeColor = Color.Gainsboro,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            grid.Controls.Add(rowLabel, 0, r);

            for (int c = 1; c <= 5; c++)
            {
                string code = rows[r] + c;
                var btn = new Button
                {
                    Text = code,
                    Tag = code,
                    Dock = DockStyle.Fill,
                    Margin = new Padding(gap),
                    FlatStyle = FlatStyle.Flat,
                    Font = Theme.FontHeading,
                    ForeColor = Color.White,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                Theme.ApplyRoundedCorners(btn, 8);
                btn.Click += SeatButton_Click;

                grid.Controls.Add(btn, c, r);
                _seatButtons[code] = btn;
            }
        }

        return grid;
    }

    private Label MakeFieldLabel(string text) => new()
    {
        Text = text,
        Font = Theme.FontSmall,
        ForeColor = Theme.TextSecondary,
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.BottomLeft
    };

    private Control MakeLegendItem(string text, Color color)
    {
        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, Px(14), 0),
            BackColor = Color.Transparent
        };

        var box = new Panel
        {
            Size = new Size(Px(14), Px(14)),
            BackColor = color,
            Margin = new Padding(0, Px(3), Px(6), 0)
        };
        Theme.ApplyRoundedCorners(box, 3);

        var lbl = new Label
        {
            Text = text,
            Font = Theme.FontSmall,
            ForeColor = Color.Gainsboro,
            AutoSize = true
        };

        panel.Controls.Add(box);
        panel.Controls.Add(lbl);
        return panel;
    }

    private int SelectedRoom() => _cboRoom.SelectedIndex + 1;
    private ShowtimeOption SelectedShowtime() => (_cboShowtime.SelectedItem as ShowtimeOption) ?? ShowtimeOption.All[0];

    // [NẠP GHẾ ĐÃ BÁN] Gọi mỗi khi mở Form hoặc đổi Phòng/Suất chiếu để khóa các ghế đã đặt trước đó
    private async Task ReloadSoldSeatsAsync()
    {
        _selectedSeats.Clear();
        _soldSeats = await _repo.GetSoldSeatsAsync(_movie.DetailUrl, SelectedRoom(), SelectedShowtime().Time);
        RefreshSeatButtons();
        UpdateSummary();
    }

    // [CHỌN / BỎ CHỌN GHẾ] Cho phép chọn 1 hoặc cùng lúc nhiều ghế trống, sau đó cập nhật màu và tổng tiền
    private void SeatButton_Click(object? sender, EventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string code) return;
        if (_soldSeats.Contains(code)) return;

        if (!_selectedSeats.Remove(code))
            _selectedSeats.Add(code);

        RefreshSeatButtons();
        UpdateSummary();
    }

    private void RefreshSeatButtons()
    {
        foreach (var (code, btn) in _seatButtons)
        {
            bool isSold = _soldSeats.Contains(code);
            bool isSelected = _selectedSeats.Contains(code);

            if (isSold)
            {
                btn.Text = $"{code}\n×";
                btn.BackColor = Theme.SeatBooked;
                btn.ForeColor = Color.FromArgb(40, 40, 44);
                btn.Enabled = false;
            }
            else if (isSelected)
            {
                btn.Text = code;
                btn.BackColor = Theme.SeatSelected;
                btn.ForeColor = Color.White;
                btn.Enabled = true;
            }
            else
            {
                var (_, mult) = BookingRepository.GetSeatTier(code);
                btn.Text = code;
                btn.BackColor = mult == 2.00m
                    ? Theme.SeatVip
                    : mult == 0.25m ? Theme.SeatEconomy : Theme.SeatStandard;
                btn.ForeColor = Color.White;
                btn.Enabled = true;
            }
        }
    }

    // [TÍNH TỔNG TIỀN TẠM TÍNH] Gọi BookingRepository.CalculateSeatPrice() cho từng ghế đang chọn và bật/tắt nút Đặt vé
    private void UpdateSummary()
    {
        var showtime = SelectedShowtime();
        decimal basePrice = _numBasePrice.Value;

        if (_selectedSeats.Count == 0)
        {
            _lblSelectedSummary.Text = "Chưa chọn ghế nào";
            _lblTotalAmount.Text = "0 đ";
            _btnBook.Enabled = false;
            _btnBook.BackColor = Theme.SeatBooked;
            return;
        }

        var ordered = _selectedSeats.OrderBy(s => s, StringComparer.Ordinal).ToList();
        decimal total = ordered.Sum(s => BookingRepository.CalculateSeatPrice(s, basePrice, showtime.Rate));

        _lblSelectedSummary.Text = $"{ordered.Count} ghế: {string.Join(", ", ordered)}";
        _lblTotalAmount.Text = $"{total.ToString("#,##0", ViCulture)} đ";
        _btnBook.Enabled = true;
        _btnBook.BackColor = Theme.Accent;
    }

    // [XÁC NHẬN ĐẶT VÉ] Khóa nút chống bấm đúp -> gọi BookSeatsAtomicAsync() -> thành công thì mở hóa đơn ngay
    private async void BtnBook_Click(object? sender, EventArgs e)
    {
        _btnBook.Enabled = false;
        try
        {
            var result = await _repo.BookSeatsAtomicAsync(
                _txtCustomer.Text,
                _movie,
                SelectedRoom(),
                SelectedShowtime(),
                _numBasePrice.Value,
                _selectedSeats);

            if (!result.Success || result.Receipt == null)
            {
                MessageBox.Show(result.Message, "Không thể đặt vé", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                await ReloadSoldSeatsAsync();
                return;
            }

            ShowReceiptDialog(result.Receipt);
            await ReloadSoldSeatsAsync();
        }
        finally
        {
            if (!IsDisposed) UpdateSummary();
        }
    }

    // [THÔNG BÁO HÓA ĐƠN NGAY] Hiển thị đầy đủ Khách hàng, Phim, Phòng, Suất, từng ghế & Tổng tiền theo yêu cầu đề Lab 4
    private void ShowReceiptDialog(BookingReceipt r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("HÓA ĐƠN ĐẶT VÉ THÀNH CÔNG");
        sb.AppendLine("──────────────────────────────");
        sb.AppendLine($"Mã đơn     : #{r.BookingId}");
        sb.AppendLine($"Khách hàng : {r.CustomerName}");
        sb.AppendLine($"Phim       : {r.MovieTitle}");
        sb.AppendLine($"Phòng      : Phòng {r.RoomNumber}");
        sb.AppendLine($"Suất chiếu : {r.ShowtimeText}");
        sb.AppendLine($"Thời gian  : {r.CreatedAt:dd/MM/yyyy HH:mm:ss}");
        sb.AppendLine("──────────────────────────────");
        foreach (var s in r.Seats)
            sb.AppendLine($"  • Ghế {s.SeatCode} ({s.TierName} ×{s.Multiplier:0.##}): {s.Price.ToString("#,##0", ViCulture)} đ");
        sb.AppendLine("──────────────────────────────");
        sb.AppendLine($"TỔNG THANH TOÁN: {r.TotalAmount.ToString("#,##0", ViCulture)} VNĐ");

        MessageBox.Show(this, sb.ToString(), "Thông báo đặt vé", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
