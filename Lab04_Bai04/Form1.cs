// =============================================================================
// [FILE 1/7] Form1.cs — MÀN HÌNH CHÍNH "PHIM ĐANG CHIẾU" & ĐIỀU PHỐI TOÀN BÀI 4
// =============================================================================
// QUY TRÌNH CHẠY TỔNG THỂ CỦA BÀI 4 (mở file này khi giảng viên hỏi luồng chạy):
//   Bước 1: Program.Main() -> khởi tạo Form1() -> sự kiện Shown tự gọi CrawlMoviesAsync()
//   Bước 2: CrawlMoviesAsync() -> gọi BetaCinemaCrawler.CrawlAndSaveAsync() (HTTP GET + HtmlAgilityPack + lưu Data\movies.json)
//   Bước 3: LoadPostersWithProgressAsync() -> tải ảnh banner từng phim (cập nhật ProgressBar 55% -> 100%, cache theo DetailUrl)
//   Bước 4: Click banner / nút "Chi tiết" -> OpenMovieDetail() -> mở FormChiTietPhim (WebView2)
//   Bước 5: Bấm nút "Đặt vé" -> OpenBookingPlaceholder() -> mở FormDatVe -> gọi BookingRepository.BookSeatsAtomicAsync() -> hiện Hóa đơn
// =============================================================================
using System.Reflection;
using System.Diagnostics;
using Lab04_Bai04.Models;
using Lab04_Bai04.Services;
using Lab04_Bai04.UI;

namespace Lab04_Bai04;

public partial class Form1 : Form
{
    private readonly BetaCinemaCrawler _crawler = new();
    private readonly string _moviesJsonPath;
    private readonly BookingRepository _bookingRepo;
    private readonly List<MovieInfo> _movies = new();
    // Cache ảnh banner theo DetailUrl (ổn định theo từng phim, không phụ thuộc thứ tự M01/M02)
    private readonly Dictionary<string, Image> _posterCache = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _cts;

    private TextBox _txtSearch = null!;
    private Button _btnCrawl = null!;
    private Button _btnOpenJson = null!;
    private FlowLayoutPanel _flowMovies = null!;
    private ProgressBar _progressBar = null!;
    private Label _lblStatus = null!;

    // [KHỞI TẠO] Khai báo đường dẫn Data\movies.json, khởi tạo BookingRepository (bộ nhớ), dựng UI và tự crawl khi mở Form
    public Form1()
    {
        InitializeComponent();
        _moviesJsonPath = Path.Combine(AppContext.BaseDirectory, "Data", "movies.json");
        _bookingRepo = new BookingRepository();
        BuildMinimalistUi();

        Shown += async (_, _) => await CrawlMoviesAsync();
        FormClosing += (_, _) => _cts?.Cancel();
    }

    // Mọi kích thước pixel đều đi qua Px() để co giãn theo DPI màn hình (125%, 150%...),
    // tránh chữ bị cắt khi Windows phóng to giao diện.
    private int Px(int logicalPixels) => LogicalToDeviceUnits(logicalPixels);

    // Chiều cao tối thiểu để vẽ trọn một dòng chữ với font đã cho
    private static int TextHeight(Font font) => TextRenderer.MeasureText("Ag", font).Height;

    private void BuildMinimalistUi()
    {
        Controls.Clear();
        Text = "Lab 4 - Bài 4: Quản lý phòng vé (Phim Đang Chiếu)";
        Size = new Size(Px(920), Px(720));
        MinimumSize = new Size(Px(760), Px(560));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.PageBg;
        Font = Theme.FontBody;

        // ---------- 1. Header ----------
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(96),
            BackColor = Theme.CardBg,
            Padding = new Padding(Px(20), Px(10), Px(20), Px(10))
        };

        var leftHeader = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = "Phim Đang Chiếu",
            Font = Theme.FontTitle,
            ForeColor = Theme.Accent,
            AutoSize = false,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontTitle) + Px(6),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var lblSub = new Label
        {
            Text = "Nguồn: betacinemas.vn/phim.htm • Click vào banner để xem chi tiết phim",
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontSmall) + Px(4),
            TextAlign = ContentAlignment.MiddleLeft
        };

        // Dock Top: control thêm sau nằm trên => thêm lblSub trước, lblTitle sau
        leftHeader.Controls.Add(lblSub);
        leftHeader.Controls.Add(lblTitle);

        var rightHeader = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, Px(16), 0, 0),
            BackColor = Color.Transparent
        };

        _txtSearch = new TextBox
        {
            PlaceholderText = "Tìm tên phim...",
            Font = Theme.FontBody,
            Width = Px(190),
            Margin = new Padding(0, Px(3), Px(10), 0)
        };
        _txtSearch.TextChanged += (_, _) => RenderMovieList(_txtSearch.Text);

        // AutoSize: nút tự giãn theo chữ, không bao giờ bị cắt "Tải lại Web" thành "Tải lại"
        _btnCrawl = new Button
        {
            Text = "Tải lại Web",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(Px(104), Px(34)),
            Padding = new Padding(Px(8), 0, Px(8), 0),
            Margin = new Padding(0, 0, Px(8), 0)
        };
        Theme.StylePrimaryButton(_btnCrawl, 8);
        _btnCrawl.Click += async (_, _) => await CrawlMoviesAsync();

        _btnOpenJson = new Button
        {
            Text = "Mở JSON",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(Px(96), Px(34)),
            Padding = new Padding(Px(8), 0, Px(8), 0),
            Margin = new Padding(0)
        };
        StyleSoftButton(_btnOpenJson);
        _btnOpenJson.Click += BtnOpenJson_Click;

        rightHeader.Controls.AddRange(new Control[] { _txtSearch, _btnCrawl, _btnOpenJson });

        var headerBorder = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = Theme.CardBorder
        };

        // Control thêm đầu tiên (Fill) được xếp bố cục sau cùng
        header.Controls.Add(leftHeader);
        header.Controls.Add(rightHeader);
        header.Controls.Add(headerBorder);

        // ---------- 2. Footer: trạng thái + ProgressBar ----------
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = Px(56),
            BackColor = Theme.CardBg,
            Padding = new Padding(Px(20), Px(4), Px(20), Px(8))
        };

        var footerBorder = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Theme.CardBorder
        };

        _lblStatus = new Label
        {
            Text = "Sẵn sàng trích xuất danh sách phim...",
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontSmall) + Px(4),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _progressBar = new ProgressBar
        {
            Dock = DockStyle.Bottom,
            Height = Px(10),
            Minimum = 0,
            Maximum = 100,
            Style = ProgressBarStyle.Continuous
        };

        footer.Controls.Add(_progressBar);
        footer.Controls.Add(_lblStatus);
        footer.Controls.Add(footerBorder);

        // ---------- 3. Danh sách thẻ phim ----------
        _flowMovies = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(Px(20), Px(14), Px(20), Px(14)),
            BackColor = Theme.PageBg
        };
        EnableDoubleBuffer(_flowMovies);
        _flowMovies.SizeChanged += (_, _) => ResizeMovieCards();

        Controls.Add(_flowMovies);
        Controls.Add(footer);
        Controls.Add(header);
    }

    /// <summary>Nút phụ: nền hồng nhạt, không viền (viền 1px bị cắt khi bo góc).</summary>
    private static void StyleSoftButton(Button btn)
    {
        Theme.StyleSecondaryButton(btn, 8);
        btn.FlatAppearance.BorderSize = 0;
        btn.BackColor = ColorTranslator.FromHtml("#F6E9EE");
    }

    private int CurrentCardWidth()
    {
        int usable = _flowMovies.ClientSize.Width - _flowMovies.Padding.Horizontal - Px(4);
        return Math.Max(Px(520), usable);
    }

    // [LUỒNG CRAWL CHÍNH] Gọi BetaCinemaCrawler lấy 12 phim -> vẽ danh sách -> tải ảnh banner; mất mạng thì nạp dự phòng từ movies.json
    private async Task CrawlMoviesAsync()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _btnCrawl.Enabled = false;
        _progressBar.Value = 0;

        // Progress<T> tạo trên luồng UI => callback luôn chạy lại trên luồng UI (an toàn cập nhật control)
        var progress = new Progress<(int Percent, string Message)>(p =>
        {
            if (IsDisposed) return;
            _progressBar.Value = Math.Clamp(p.Percent, 0, 100);
            _lblStatus.Text = p.Message;
        });

        try
        {
            var list = await _crawler.CrawlAndSaveAsync(
                BetaCinemaCrawler.DefaultUrl,
                _moviesJsonPath,
                progress,
                ct);

            _movies.Clear();
            _movies.AddRange(list);
            RenderMovieList(_txtSearch.Text);

            // Tải ảnh banner từng phim và cập nhật ProgressBar từ 55% -> 100%
            await LoadPostersWithProgressAsync(list, progress, ct);
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed) _lblStatus.Text = "Đã hủy tải dữ liệu.";
        }
        catch (Exception ex)
        {
            // Dự phòng offline: mất mạng / web đổi cấu trúc => nạp lại movies.json đã lưu
            var cached = await _crawler.LoadFromJsonAsync(_moviesJsonPath, CancellationToken.None);
            if (cached.Count > 0)
            {
                _movies.Clear();
                _movies.AddRange(cached);
                RenderMovieList(_txtSearch.Text);
                _progressBar.Value = 100;
                _lblStatus.Text = $"Không thể kết nối web ({ex.Message}). Đã nạp {cached.Count} phim từ movies.json dự phòng.";
            }
            else
            {
                _lblStatus.Text = "Lỗi trích xuất dữ liệu từ website.";
                MessageBox.Show(
                    $"Không thể tải danh sách phim từ Beta Cinemas.\nChi tiết: {ex.Message}",
                    "Lỗi kết nối",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (!IsDisposed) _btnCrawl.Enabled = true;
        }
    }

    // [TẢI ẢNH BANNER + PROGRESSBAR] Tải từng ảnh bất đồng bộ qua HttpClient, cache theo DetailUrl, đẩy ProgressBar từ 55% -> 100%
    private async Task LoadPostersWithProgressAsync(
        List<MovieInfo> movies,
        IProgress<(int Percent, string Message)> progress,
        CancellationToken ct)
    {
        if (movies.Count == 0)
        {
            progress.Report((100, "Không có phim để tải ảnh banner."));
            return;
        }

        int done = 0;
        foreach (var movie in movies)
        {
            ct.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(movie.PosterUrl) && !_posterCache.ContainsKey(movie.DetailUrl))
            {
                var img = await _crawler.DownloadImageAsync(movie.PosterUrl, ct);
                if (img != null && !IsDisposed)
                {
                    _posterCache[movie.DetailUrl] = img;
                    UpdateCardPoster(movie.DetailUrl, img);
                }
            }

            done++;
            int pct = 55 + (int)(done * 45.0 / movies.Count);
            progress.Report((pct, $"Đang tải ảnh banner ({done}/{movies.Count}): {movie.Title}"));
        }

        progress.Report((100, $"Hoàn tất! Đã tải {movies.Count} phim và lưu tại Data\\movies.json."));
    }

    private void RenderMovieList(string keyword)
    {
        _flowMovies.SuspendLayout();
        _flowMovies.Controls.Clear();

        string kw = (keyword ?? "").Trim();
        var filtered = string.IsNullOrEmpty(kw)
            ? _movies
            : _movies.Where(m => m.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();

        int cardWidth = CurrentCardWidth();
        foreach (var movie in filtered)
        {
            _flowMovies.Controls.Add(CreateMovieCard(movie, cardWidth));
        }

        _flowMovies.ResumeLayout();
    }

    /// <summary>
    /// Thẻ phim dựng bằng Dock thay cho toạ độ cứng: ảnh bên trái, 2 nút bên phải,
    /// phần chữ ở giữa tự co giãn và rút gọn "..." khi quá dài.
    /// </summary>
    private Panel CreateMovieCard(MovieInfo movie, int width)
    {
        var card = new Panel
        {
            Width = width,
            Height = Px(140),
            BackColor = Theme.CardBg,
            Margin = new Padding(0, 0, 0, Px(12)),
            Padding = new Padding(Px(12)),
            Tag = movie.DetailUrl
        };
        Theme.ApplyRoundedCorners(card, 12);

        EnableDoubleBuffer(card);
        card.SizeChanged += (_, _) => card.Invalidate();
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = Theme.CreateRoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), 12);
            using var pen = new Pen(Theme.CardBorder, 1);
            e.Graphics.DrawPath(pen, path);
        };

        // --- Ảnh banner (trái) ---
        var picBanner = new PictureBox
        {
            Dock = DockStyle.Left,
            Width = Px(84),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Theme.PageBg,
            Cursor = Cursors.Hand,
            Name = "picBanner"
        };
        if (_posterCache.TryGetValue(movie.DetailUrl, out var cachedImg))
            picBanner.Image = cachedImg;
        picBanner.Click += (_, _) => OpenMovieDetail(movie);

        // --- Hai nút (phải) ---
        var pnlButtons = new Panel
        {
            Dock = DockStyle.Right,
            Width = Px(132),
            Padding = new Padding(Px(12), 0, 0, 0),
            BackColor = Color.Transparent
        };

        var btnDetail = new Button
        {
            Text = "Chi tiết",
            Dock = DockStyle.Top,
            Height = Px(36)
        };
        StyleSoftButton(btnDetail);
        btnDetail.Click += (_, _) => OpenMovieDetail(movie);

        var spacer = new Panel
        {
            Dock = DockStyle.Top,
            Height = Px(10),
            BackColor = Color.Transparent
        };

        var btnBook = new Button
        {
            Text = "Đặt vé",
            Dock = DockStyle.Top,
            Height = Px(36)
        };
        Theme.StylePrimaryButton(btnBook, 8);
        btnBook.Click += (_, _) => OpenBookingPlaceholder(movie);

        // Dock Top: thêm sau nằm trên => btnBook, spacer, btnDetail cho thứ tự Chi tiết / khoảng cách / Đặt vé
        pnlButtons.Controls.Add(btnBook);
        pnlButtons.Controls.Add(spacer);
        pnlButtons.Controls.Add(btnDetail);

        // --- Khối chữ (giữa) ---
        var pnlInfo = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(Px(12), 0, Px(4), 0),
            BackColor = Color.Transparent
        };

        var lblTitle = new Label
        {
            Text = movie.Title,
            Font = Theme.FontHeading,
            ForeColor = Theme.Accent,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontHeading) + Px(6),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand
        };
        lblTitle.Click += (_, _) => OpenMovieDetail(movie);

        string meta = string.Join("  •  ", new[]
        {
            string.IsNullOrWhiteSpace(movie.Genre) ? null : $"Thể loại: {movie.Genre}",
            string.IsNullOrWhiteSpace(movie.Duration) ? null : $"Thời lượng: {movie.Duration}"
        }.Where(s => !string.IsNullOrWhiteSpace(s)));

        var lblMeta = new Label
        {
            Text = string.IsNullOrWhiteSpace(meta) ? "Phim đang chiếu tại Beta Cinemas" : meta,
            Font = Theme.FontBody,
            ForeColor = Theme.TextPrimary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontBody) + Px(6),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var lblUrl = new Label
        {
            Text = movie.DetailUrl,
            Font = Theme.FontSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            UseMnemonic = false,
            Dock = DockStyle.Top,
            Height = TextHeight(Theme.FontSmall) + Px(6),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand
        };
        lblUrl.Click += (_, _) => OpenMovieDetail(movie);

        pnlInfo.Controls.Add(lblUrl);
        pnlInfo.Controls.Add(lblMeta);
        pnlInfo.Controls.Add(lblTitle);

        // Control thêm đầu tiên (Fill) được xếp bố cục sau cùng
        card.Controls.Add(pnlInfo);
        card.Controls.Add(pnlButtons);
        card.Controls.Add(picBanner);
        return card;
    }

    private void UpdateCardPoster(string detailUrl, Image img)
    {
        foreach (Control ctrl in _flowMovies.Controls)
        {
            if (ctrl is Panel card && Equals(card.Tag, detailUrl))
            {
                if (card.Controls["picBanner"] is PictureBox pic)
                    pic.Image = img;
                break;
            }
        }
    }

    private void ResizeMovieCards()
    {
        int cardWidth = CurrentCardWidth();
        _flowMovies.SuspendLayout();
        foreach (Control ctrl in _flowMovies.Controls)
        {
            if (ctrl is Panel card)
            {
                card.Width = cardWidth;
                card.Invalidate();
            }
        }
        _flowMovies.ResumeLayout();
    }

    // [MỞ CHI TIẾT PHIM] Gọi khi click banner / tên phim / nút Chi tiết -> mở FormChiTietPhim (WebView2)
    private void OpenMovieDetail(MovieInfo movie)
    {
        if (string.IsNullOrWhiteSpace(movie.DetailUrl)) return;
        using var frm = new FormChiTietPhim(movie.Title, movie.DetailUrl);
        frm.ShowDialog(this);
    }

    // [MỞ FORM ĐẶT VÉ] Gọi khi bấm nút "Đặt vé" trên thẻ phim -> truyền MovieInfo & BookingRepository sang FormDatVe
    private void OpenBookingPlaceholder(MovieInfo movie)
    {
        using var frm = new FormDatVe(movie, _bookingRepo);
        frm.ShowDialog(this);
    }

    private static void EnableDoubleBuffer(Control control)
    {
        var prop = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
        prop?.SetValue(control, true, null);
    }

    // [XEM FILE JSON] Mở trực tiếp Data\movies.json bằng trình mặc định của Windows để kiểm chứng dữ liệu đã trích xuất
    private void BtnOpenJson_Click(object? sender, EventArgs e)
    {
        if (!File.Exists(_moviesJsonPath))
        {
            MessageBox.Show("Chưa có file Data\\movies.json. Hãy bấm Tải lại Web trước.", "Thông báo");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = _moviesJsonPath,
            UseShellExecute = true
        });
    }
}
