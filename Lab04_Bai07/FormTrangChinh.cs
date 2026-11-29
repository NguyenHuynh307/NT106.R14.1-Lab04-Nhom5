using System; // Cung cấp các kiểu cơ bản của .NET như String, Math, Uri, EventArgs, StringComparison.
using System.Collections.Generic; // Cung cấp IEnumerable<T>, List<T> và Dictionary<TKey, TValue>.
using System.ComponentModel; // Hỗ trợ các thuộc tính thiết kế của WinForms.
using System.Data; // Cung cấp các kiểu dữ liệu cơ bản của Data.
using System.Drawing; // Cung cấp Color, Font, Point, Image, Bitmap, SystemColors cho giao diện.
using System.Linq; // Cung cấp các phương thức mở rộng LINQ như ToList(), OfType<T>(), Any().
using System.Threading.Tasks; // Cung cấp Task và async/await cho các thao tác bất đồng bộ.
using System.Windows.Forms; // Nạp thư viện giao diện WinForms (Form, Panel, Button, ComboBox, MessageBox...).

using Lab04_Bai07.Services; // Nạp FoodApiClient, SessionContext và các DTO (PagedFoodsDto, FoodDto, UserDto...).

namespace Lab04_Bai07; // Khai báo namespace thuộc ứng dụng WinForms Lab04_Bai07.

public partial class FormTrangChinh : Form // Form màn hình chính hiển thị danh sách món ăn, phân trang và điều hướng chức năng.
{
    // Địa chỉ gốc mặc định của Web API chạy ở local.
    private const string DefaultApiBaseUrl = "http://localhost:5167";

    // Màu nền mặc định của card và màu nền highlight khi món ăn được chọn.
    private static readonly Color CardDefaultBackColor = SystemColors.Control; // Màu nền chuẩn của card chưa chọn.
    private static readonly Color CardSelectedBackColor = Color.FromArgb(255, 250, 235); // Màu vàng kem nhạt đánh dấu card đang chọn.

    // Cờ chặn sự kiện SelectedIndexChanged của ComboBox chạy chồng chéo khi code đang nạp lại danh sách trang.
    private bool _isUpdatingPagination;

    // Lưu danh sách các món đang được chọn trên tab "Tôi đóng góp" theo Food.Id để xóa nhiều món một lần.
    private readonly Dictionary<string, FoodDto> _selectedMyFoods = new(StringComparer.Ordinal); // Map Food.Id -> FoodDto đang chọn.
    private readonly Dictionary<string, Panel> _selectedMyCards = new(StringComparer.Ordinal); // Map Food.Id -> Panel card đang chọn.

    public FormTrangChinh() // Constructor khởi tạo form chính.
    {
        InitializeComponent(); // Khởi tạo toàn bộ control trên giao diện theo FormTrangChinh.Designer.cs.
        InitializePageSizeDefault(); // Nạp các mức kích thước trang mặc định (5, 10, 20) vào cboPageSize.
        UpdateWelcomeLabel(); // Cập nhật lời chào trên lblWelcome theo người dùng hiện tại.
        UpdateDeleteButtonState(); // Cập nhật trạng thái bật/tắt ban đầu của nút btnXoaMonAn.

        this.Load += async (_, _) => await LoadCurrentTabAsync(page: 1); // Khi form load xong thì tải trang 1 của tab đang mở.
        tabMain.SelectedIndexChanged += async (_, _) => // Khi người dùng chuyển giữa tab "All" và tab "Tôi đóng góp".
        {
            ClearMySelection(); // Bỏ chọn tất cả món khi chuyển tab.
            UpdateDeleteButtonState(); // Cập nhật lại trạng thái nút xóa theo tab mới.
            await LoadCurrentTabAsync(page: 1); // Tải lại danh sách từ trang 1 của tab vừa chọn.
        };
        cboPage.SelectedIndexChanged += async (_, _) => // Khi người dùng chọn một số trang khác trên cboPage.
        {
            if (!_isUpdatingPagination && cboPage.SelectedItem is int page) // Chỉ tải khi không đang cập nhật combobox và giá trị là số nguyên trang.
            {
                await LoadCurrentTabAsync(page); // Tải danh sách món ăn ở trang được chọn.
            }
        };
        cboPageSize.SelectedIndexChanged += async (_, _) => // Khi người dùng đổi số bản ghi mỗi trang (5/10/20).
        {
            if (!_isUpdatingPagination) // Chỉ chạy khi người dùng chủ động thay đổi lựa chọn.
            {
                await LoadCurrentTabAsync(page: 1); // Quay về trang 1 và tải lại theo pageSize mới.
            }
        };
    }

    private void InitializePageSizeDefault() // Thiết lập danh sách lựa chọn số món/trang mặc định.
    {
        if (cboPageSize.Items.Count == 0) // Chỉ thêm nếu cboPageSize chưa có phần tử nào.
        {
            cboPageSize.Items.AddRange([5, 10, 20]); // Thêm các lựa chọn 5, 10, 20 món trên mỗi trang.
        }

        if (cboPageSize.SelectedIndex < 0) // Nếu chưa có mục nào được chọn.
        {
            cboPageSize.SelectedIndex = 0; // Mặc định chọn mục đầu tiên (5 món/trang).
        }
    }

    private void UpdateWelcomeLabel() // Hiển thị lời chào kèm tên người dùng hoặc "User" nếu chưa có thông tin user.
    {
        var user = SessionContext.CurrentUser; // Lấy thông tin tài khoản hiện tại từ SessionContext.
        if (user is null) // Nếu chưa có user đăng nhập.
        {
            lblWelcome.Text = "Welcome, User"; // Gán lời chào mặc định.
            return; // Kết thúc hàm.
        }

        string fullName = $"{user.LastName} {user.FirstName}".Trim(); // Ghép Họ và Tên và xóa khoảng trắng dư thừa.
        string displayName = !string.IsNullOrWhiteSpace(fullName) ? fullName : user.Username; // Dùng họ tên nếu có, ngược lại dùng username.
        lblWelcome.Text = $"Welcome, {displayName}"; // Hiển thị lời chào lên lblWelcome.
    }

    private bool IsMineTabSelected() // Kiểm tra xem tab hiện tại có phải tab "Tôi đóng góp" hay không.
    {
        return tabMain.SelectedTab == tabMyContributions; // Trả về true nếu đang ở tabMyContributions.
    }

    private void UpdateDeleteButtonState() // Bật hoặc tắt btnXoaMonAn tùy theo điều kiện hợp lệ.
    {
        btnXoaMonAn.Enabled = IsMineTabSelected() // Phải đang ở tab "Tôi đóng góp".
            && !string.IsNullOrWhiteSpace(SessionContext.AccessToken) // Phải đã đăng nhập (có token).
            && _selectedMyFoods.Count > 0; // Phải có ít nhất một món đang được chọn.
    }

    private void ClearMySelection() // Bỏ chọn toàn bộ món ăn đang chọn trên tab "Tôi đóng góp".
    {
        foreach (Panel card in _selectedMyCards.Values) // Duyệt qua tất cả các card đang được highlight.
        {
            if (!card.IsDisposed) // Kiểm tra card chưa bị hủy.
            {
                card.BackColor = CardDefaultBackColor; // Trả màu nền card về mặc định.
            }
        }

        _selectedMyCards.Clear(); // Xóa danh sách card đang chọn.
        _selectedMyFoods.Clear(); // Xóa danh sách món đang chọn.
        UpdateDeleteButtonState(); // Cập nhật lại trạng thái nút btnXoaMonAn.
    }

    private void ToggleCardSelection(FoodDto food, Panel card) // Bật/tắt trạng thái chọn của một món ăn khi click vào card hoặc nội dung bên trong.
    {
        if (string.IsNullOrEmpty(food.Id)) // Đảm bảo món có Id hợp lệ.
        {
            return; // Bỏ qua nếu không có Id.
        }

        if (_selectedMyFoods.Remove(food.Id)) // Nếu món đã nằm trong danh sách đang chọn thì gỡ ra (bỏ chọn).
        {
            _selectedMyCards.Remove(food.Id); // Gỡ card khỏi danh sách đang chọn.
            if (!card.IsDisposed) // Nếu card còn tồn tại.
            {
                card.BackColor = CardDefaultBackColor; // Trả lại màu nền mặc định để báo đã bỏ chọn.
            }
        }
        else // Nếu món chưa được chọn thì thêm vào danh sách đang chọn.
        {
            _selectedMyFoods[food.Id] = food; // Lưu FoodDto vào dictionary món đang chọn.
            _selectedMyCards[food.Id] = card; // Lưu Panel vào dictionary card đang chọn.
            if (!card.IsDisposed) // Nếu card còn tồn tại.
            {
                card.BackColor = CardSelectedBackColor; // Đổi màu nền card để báo đang chọn.
            }
        }

        UpdateDeleteButtonState(); // Cập nhật lại trạng thái Enabled của nút btnXoaMonAn.
    }

    private async Task LoadCurrentTabAsync(int page = 1) // Điều phối tải dữ liệu theo tab đang chọn.
    {
        if (IsMineTabSelected()) // Nếu đang ở tab "Tôi đóng góp".
        {
            await LoadMyFoodsAsync(page); // Tải danh sách món do người dùng hiện tại tạo.
        }
        else // Ngược lại là tab "All".
        {
            await LoadAllFoodsAsync(page); // Tải danh sách món chung của cộng đồng.
        }
    }

    private void btnAnGiGio_Click(object sender, EventArgs e) // Mở form chọn món ngẫu nhiên "Ăn gì giờ?".
    {
        using var randomForm = new FormCNAnGiGio(); // Khởi tạo form chọn ngẫu nhiên.
        randomForm.ShowDialog(this); // Mở form dạng modal gắn với FormTrangChinh.
    }

    private async void btnThemMonAn_Click(object sender, EventArgs e) // Mở form thêm món ăn và tải lại danh sách nếu thêm thành công.
    {
        using var addForm = new FormCNThemMonAn(); // Khởi tạo form thêm món ăn.
        if (addForm.ShowDialog(this) == DialogResult.OK) // Nếu người dùng lưu món mới thành công (DialogResult.OK).
        {
            ClearMySelection(); // Reset lựa chọn cũ.
            await LoadCurrentTabAsync(page: 1); // Tải lại danh sách từ trang 1 để hiển thị món mới.
        }
    }

    private async void btnXoaMonAn_Click(object? sender, EventArgs e) // Xử lý khi bấm nút "Xóa món đã chọn" để xóa một hoặc nhiều món cùng lúc.
    {
        if (!IsMineTabSelected()) // Nếu đang không ở tab "Tôi đóng góp".
        {
            MessageBox.Show( // Nhắc người dùng chuyển sang tab "Tôi đóng góp".
                "Vui lòng chuyển sang tab \"Tôi đóng góp\" để xóa món ăn do bạn tạo.",
                "Thông báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return; // Dừng xử lý.
        }

        if (_selectedMyFoods.Count == 0) // Nếu chưa chọn món nào.
        {
            MessageBox.Show( // Hướng dẫn người dùng click chọn món (có thể chọn nhiều món).
                "Vui lòng click chọn ít nhất một món ăn trong tab \"Tôi đóng góp\" (click lại để bỏ chọn).",
                "Thông báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return; // Dừng xử lý.
        }

        List<FoodDto> foodsToDelete = _selectedMyFoods.Values.ToList(); // Chụp bản sao danh sách các món cần xóa.
        await DeleteMultipleFoodsWithConfirmAsync(foodsToDelete, triggerControl: btnXoaMonAn); // Thực hiện xóa hàng loạt có xác nhận.
    }

    private async Task DeleteMultipleFoodsWithConfirmAsync(List<FoodDto> foodsToDelete, Control? triggerControl = null) // Xác nhận và xóa 1 hoặc nhiều món ăn.
    {
        if (foodsToDelete.Count == 0) // Nếu danh sách rỗng thì không làm gì.
        {
            return; // Kết thúc hàm.
        }

        if (string.IsNullOrWhiteSpace(SessionContext.AccessToken)) // Kiểm tra lại token trước khi gọi API xóa.
        {
            MessageBox.Show( // Báo chưa đăng nhập.
                "Bạn cần đăng nhập để xóa món ăn.",
                "Thông báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return; // Dừng xử lý.
        }

        string confirmMessage = foodsToDelete.Count == 1 // Soạn nội dung xác nhận phù hợp cho 1 món hoặc nhiều món.
            ? $"Bạn có chắc chắn muốn xóa món \"{foodsToDelete[0].Name}\" không?"
            : $"Bạn có chắc chắn muốn xóa {foodsToDelete.Count} món ăn đã chọn không?";

        DialogResult confirm = MessageBox.Show( // Hiển thị hộp thoại xác nhận Yes/No.
            confirmMessage,
            "Xác nhận xóa món ăn",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) // Nếu người dùng không chọn Yes.
        {
            return; // Hủy thao tác xóa.
        }

        if (triggerControl is not null) // Nếu có control kích hoạt (nút Xóa trên card hoặc btnXoaMonAn).
        {
            triggerControl.Enabled = false; // Khóa tạm control đó khi đang gửi request.
        }
        btnXoaMonAn.Enabled = false; // Khóa tạm nút btnXoaMonAn khi đang xử lý.

        int deletedCount = 0; // Đếm số món đã xóa thành công.
        List<string> failedMessages = []; // Lưu thông báo lỗi nếu có món nào xóa thất bại.

        try
        {
            using var api = new FoodApiClient(DefaultApiBaseUrl); // Khởi tạo client gọi Web API.

            foreach (FoodDto food in foodsToDelete) // Duyệt xóa từng món ăn đã chọn.
            {
                try
                {
                    await api.DeleteFoodAsync(food.Id); // Gửi yêu cầu DELETE /api/v1/foods/{id} kèm Bearer token.
                    deletedCount++; // Tăng số lượng xóa thành công.
                    _selectedMyFoods.Remove(food.Id); // Gỡ món đã xóa khỏi danh sách chọn.
                    _selectedMyCards.Remove(food.Id); // Gỡ card đã xóa khỏi danh sách chọn.
                }
                catch (ApiException ex) // Bắt lỗi riêng cho từng món (ví dụ 403, 404, 408, 503).
                {
                    failedMessages.Add($"- {food.Name}: {ex.Message}"); // Ghi nhận lỗi của món đó để báo sau.
                }
            }

            if (deletedCount > 0) // Nếu có ít nhất 1 món được xóa thành công.
            {
                int currentPage = cboPage.SelectedItem is int p ? p : 1; // Lấy số trang hiện tại.
                await LoadCurrentTabAsync(currentPage); // Tải lại danh sách món ăn để cập nhật giao diện.
            }

            if (failedMessages.Count == 0) // Trường hợp tất cả món đều xóa thành công.
            {
                string successText = deletedCount == 1
                    ? $"Đã xóa món \"{foodsToDelete[0].Name}\"."
                    : $"Đã xóa {deletedCount} món ăn đã chọn.";

                MessageBox.Show( // Thông báo xóa thành công.
                    successText,
                    "Thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else // Trường hợp xóa một phần hoặc toàn bộ gặp lỗi.
            {
                string summary = $"Đã xóa {deletedCount}/{foodsToDelete.Count} món.\n\nChi tiết lỗi:\n"
                    + string.Join("\n", failedMessages);

                MessageBox.Show( // Hiển thị tổng kết kết quả và lỗi chi tiết.
                    summary,
                    "Kết quả xóa món ăn",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
        finally // Luôn chạy dù thành công hay gặp lỗi.
        {
            if (triggerControl is not null && !triggerControl.IsDisposed) // Nếu control kích hoạt chưa bị hủy.
            {
                triggerControl.Enabled = true; // Bật lại control kích hoạt.
            }
            UpdateDeleteButtonState(); // Đồng bộ lại trạng thái Enabled của btnXoaMonAn.
        }
    }

    private async Task LoadAllFoodsAsync(int page = 1) // Gọi API lấy danh sách món ăn cộng đồng (mine: false).
    {
        int pageSize = GetSelectedPageSize(); // Lấy kích thước trang hiện tại.

        try
        {
            using var api = new FoodApiClient(DefaultApiBaseUrl); // Khởi tạo client gọi API.
            PagedFoodsDto result = await api.GetFoodsAsync(page, pageSize, mine: false); // Gọi GET /api/v1/foods với mine = false.

            RenderFoodsIntoPanel(pnlAllItems, result.Items, isAllTab: true); // Render các card món ăn vào pnlAllItems.
            UpdatePageComboBox(result.Page, result.TotalPages); // Cập nhật số trang và tổng số trang lên cboPage.
        }
        catch (ApiException ex) // Bắt lỗi gọi API hoặc lỗi kết nối.
        {
            MessageBox.Show(ex.Message, "Lỗi tải danh sách món ăn", // Hiển thị thông báo lỗi.
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadMyFoodsAsync(int page = 1) // Gọi API lấy danh sách món ăn của người dùng hiện tại (mine: true).
    {
        int pageSize = GetSelectedPageSize(); // Lấy kích thước trang hiện tại.

        if (string.IsNullOrWhiteSpace(SessionContext.AccessToken)) // Nếu chưa có token đăng nhập.
        {
            DisposeCardImages(pnlMyItems); // Giải phóng ảnh cũ nếu có trên pnlMyItems.
            pnlMyItems.Controls.Clear(); // Xóa các control đang hiển thị trên pnlMyItems.
            ClearMySelection(); // Reset danh sách món đang chọn và cập nhật nút xóa.
            MessageBox.Show("Bạn cần đăng nhập để xem các món bạn đã đóng góp.", // Thông báo yêu cầu đăng nhập.
                "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return; // Dừng không gọi API.
        }

        try
        {
            using var api = new FoodApiClient(DefaultApiBaseUrl); // Khởi tạo client gọi API.
            PagedFoodsDto result = await api.GetFoodsAsync(page, pageSize, mine: true); // Gọi GET /api/v1/foods với mine = true.

            RenderFoodsIntoPanel(pnlMyItems, result.Items, isAllTab: false); // Render các card món của user vào pnlMyItems.
            UpdatePageComboBox(result.Page, result.TotalPages); // Cập nhật ComboBox phân trang.
        }
        catch (ApiException ex) // Bắt lỗi từ API hoặc lỗi mạng.
        {
            MessageBox.Show(ex.Message, "Lỗi tải món ăn đã đóng góp", // Báo lỗi cho người dùng.
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RenderFoodsIntoPanel(FlowLayoutPanel targetPanel, IEnumerable<FoodDto> items, bool isAllTab) // Tạo và hiển thị các card món ăn trong FlowLayoutPanel.
    {
        if (!isAllTab) // Nếu đang render tab "Tôi đóng góp".
        {
            _selectedMyCards.Clear(); // Xóa tham chiếu các card cũ vì sắp xóa toàn bộ control trong panel.
            _selectedMyFoods.Clear(); // Xóa danh sách món đang chọn cũ trước khi render trang mới.
            UpdateDeleteButtonState(); // Cập nhật lại trạng thái nút btnXoaMonAn.
        }

        DisposeCardImages(targetPanel); // Giải phóng ảnh cũ trước khi xóa control để tránh rò rỉ bộ nhớ GDI+.
        targetPanel.SuspendLayout(); // Tạm dừng tính toán layout để thêm nhiều control nhanh và mượt hơn.
        targetPanel.Controls.Clear(); // Xóa toàn bộ control cũ bên trong targetPanel.

        List<FoodDto> foodList = items.ToList(); // Chuyển IEnumerable sang List để kiểm tra số lượng và duyệt.
        if (foodList.Count == 0) // Nếu không có món ăn nào trong trang hiện tại.
        {
            var lblEmpty = new Label // Tạo Label thông báo rỗng.
            {
                Text = isAllTab // Chọn nội dung thông báo tương ứng từng tab.
                    ? "Chưa có món ăn nào trong cộng đồng."
                    : "Bạn chưa đóng góp món ăn nào.",
                AutoSize = true, // Tự động co giãn theo độ dài chữ.
                Margin = new Padding(10) // Khoảng cách lề ngoài 10px.
            };
            targetPanel.Controls.Add(lblEmpty); // Thêm Label thông báo vào panel.
            targetPanel.ResumeLayout(); // Khôi phục tính toán layout của panel.
            return; // Kết thúc hàm.
        }

        int cardWidth = Math.Max(300, targetPanel.ClientSize.Width - 28); // Tính chiều rộng card theo panel (trừ chừa lề/scrollbar, tối thiểu 300px).
        const int cardHeight = 104; // Chiều cao cố định của mỗi card món ăn.
        const int imgSize = 80; // Kích thước ảnh vuông (80x80) trên card.
        const int textLeft = 100; // Tọa độ X của các label chữ nằm bên phải ảnh.

        foreach (FoodDto food in foodList) // Duyệt từng món ăn để tạo một card hiển thị.
        {
            var card = new Panel // Tạo Panel làm khung card cho một món ăn.
            {
                Width = cardWidth, // Gán chiều rộng card.
                Height = cardHeight, // Gán chiều cao card.
                BackColor = CardDefaultBackColor, // Đặt màu nền mặc định ban đầu cho card.
                BorderStyle = BorderStyle.FixedSingle, // Vẽ viền mảnh quanh card.
                Margin = new Padding(4), // Khoảng cách giữa các card.
                Padding = new Padding(8) // Khoảng cách đệm bên trong card.
            };

            var picFood = CreateFoodPictureBox(food.Image, imgSize, left: 10, top: 11); // Tạo PictureBox hiển thị ảnh món ăn bên trái card.

            string contributorsText = food.Contributors.Count > 0 // Nếu có danh sách Contributors thì ghép bằng dấu phẩy.
                ? string.Join(", ", food.Contributors)
                : food.CreatedByUsername; // Ngược lại dùng username người tạo ban đầu.

            string titleText = isAllTab // Ở tab "All" hiện thêm số người đóng góp; ở tab "Tôi đóng góp" hiện tên món và giá.
                ? $"{food.Name}  —  {food.Price:N0} đ  ({food.ContributorCount} người đóng góp)"
                : $"{food.Name}  —  {food.Price:N0} đ";

            var lblTitle = new Label // Label hiển thị tên món, giá (và số người đóng góp nếu ở tab All).
            {
                Text = titleText, // Gán nội dung tiêu đề.
                Font = new Font(Font, FontStyle.Bold), // In đậm chữ tiêu đề dựa trên font của form.
                AutoSize = true, // Tự động co giãn theo nội dung.
                Location = new Point(textLeft, 10) // Đặt ở dòng trên cùng bên phải ảnh.
            };

            var lblAddress = new Label // Label hiển thị địa chỉ quán.
            {
                Text = $"Địa chỉ: {food.Address}", // Gán chuỗi địa chỉ.
                AutoSize = true, // Tự động co giãn.
                Location = new Point(textLeft, 36) // Đặt ở dòng giữa bên phải ảnh.
            };

            var lblContributors = new Label // Label hiển thị người đóng góp.
            {
                Text = $"Đóng góp: {contributorsText}", // Gán danh sách người đóng góp.
                AutoSize = true, // Tự động co giãn.
                Location = new Point(textLeft, 62) // Đặt ở dòng dưới bên phải ảnh.
            };

            card.Controls.Add(picFood); // Thêm PictureBox vào card.
            card.Controls.Add(lblTitle); // Thêm label tiêu đề vào card.
            card.Controls.Add(lblAddress); // Thêm label địa chỉ vào card.
            card.Controls.Add(lblContributors); // Thêm label người đóng góp vào card.

            if (!isAllTab) // Chỉ hỗ trợ chọn nhiều món/bỏ chọn và nút Xóa khi đang ở tab "Tôi đóng góp".
            {
                var btnDelete = new Button // Tạo nút Xóa nhanh trên card món ăn.
                {
                    Text = "Xóa", // Nhãn nút.
                    Width = 68, // Chiều rộng nút.
                    Height = 28, // Chiều cao nút.
                    Location = new Point(cardWidth - 84, 10), // Đặt ở góc trên bên phải card.
                    Anchor = AnchorStyles.Top | AnchorStyles.Right, // Neo theo cạnh trên và phải khi đổi kích thước.
                    BackColor = Color.FromArgb(255, 232, 232), // Màu nền đỏ nhạt.
                    ForeColor = Color.FromArgb(160, 35, 35), // Màu chữ đỏ sẫm.
                    FlatStyle = FlatStyle.Flat, // Kiểu nút phẳng.
                    UseVisualStyleBackColor = false, // Cho phép áp dụng BackColor tùy chỉnh.
                    Tag = food // Gắn đối tượng FoodDto vào Tag để biết cần xóa món nào khi bấm.
                };

                btnDelete.Click += async (s, _) => // Gắn sự kiện click cho nút Xóa trên card.
                {
                    if (s is Button btn && btn.Tag is FoodDto targetFood) // Lấy đúng Button và FoodDto từ Tag.
                    {
                        await DeleteMultipleFoodsWithConfirmAsync([targetFood], btn); // Xóa ngay món ăn tương ứng với nút Xóa này.
                    }
                };

                card.Click += (_, _) => ToggleCardSelection(food, card); // Click vào vùng trống của card để chọn/bỏ chọn món.
                lblTitle.Click += (_, _) => ToggleCardSelection(food, card); // Click vào tiêu đề món cũng chọn/bỏ chọn món.
                lblAddress.Click += (_, _) => ToggleCardSelection(food, card); // Click vào địa chỉ cũng chọn/bỏ chọn món.
                lblContributors.Click += (_, _) => ToggleCardSelection(food, card); // Click vào người đóng góp cũng chọn/bỏ chọn món.
                picFood.Click += (_, _) => ToggleCardSelection(food, card); // Click vào ảnh món cũng chọn/bỏ chọn món.

                card.Controls.Add(btnDelete); // Thêm nút Xóa vào card.
            }

            targetPanel.Controls.Add(card); // Thêm card hoàn chỉnh vào FlowLayoutPanel.
        }

        targetPanel.ResumeLayout(); // Bật lại layout và hiển thị các card vừa thêm.
    }

    private static PictureBox CreateFoodPictureBox(string? imagePathOrUrl, int size, int left, int top) // Khởi tạo PictureBox và tải ảnh từ URL hoặc file local.
    {
        var pic = new PictureBox // Tạo control PictureBox.
        {
            Width = size, // Chiều rộng khung ảnh.
            Height = size, // Chiều cao khung ảnh.
            Location = new Point(left, top), // Vị trí của PictureBox bên trong card.
            SizeMode = PictureBoxSizeMode.Zoom, // Co giãn ảnh giữ nguyên tỷ lệ khung hình.
            BorderStyle = BorderStyle.FixedSingle, // Vẽ viền mảnh quanh khung ảnh.
            BackColor = Color.FromArgb(245, 245, 245) // Màu nền xám nhạt khi chưa có ảnh hoặc đang tải.
        };

        if (string.IsNullOrWhiteSpace(imagePathOrUrl)) // Nếu không có đường dẫn/URL ảnh.
        {
            return pic; // Trả về PictureBox trống.
        }

        try
        {
            // Kiểm tra xem chuỗi có phải URL tuyệt đối dùng http hoặc https hay không.
            if (Uri.TryCreate(imagePathOrUrl, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                pic.LoadAsync(uri.ToString()); // Tải ảnh bất đồng bộ từ URL.
                return pic; // Trả về PictureBox.
            }

            if (System.IO.File.Exists(imagePathOrUrl)) // Nếu là đường dẫn file trên máy và file tồn tại.
            {
                using var stream = new System.IO.FileStream(imagePathOrUrl, System.IO.FileMode.Open, System.IO.FileAccess.Read); // Mở file ở chế độ chỉ đọc.
                using var tempImage = Image.FromStream(stream); // Đọc Image tạm từ stream.
                pic.Image = new Bitmap(tempImage); // Tạo bản sao Bitmap độc lập để an toàn khi đóng stream.
            }
        }
        catch
        {
            // Bỏ qua lỗi và giữ khung ảnh trống nếu đường dẫn sai hoặc ảnh lỗi.
        }

        return pic; // Trả về PictureBox đã xử lý.
    }

    private static void DisposeCardImages(FlowLayoutPanel panel) // Giải phóng toàn bộ Image của các PictureBox trong panel để tránh rò rỉ bộ nhớ.
    {
        foreach (Control ctrl in panel.Controls) // Duyệt từng control con trong panel (các card).
        {
            foreach (PictureBox pic in ctrl.Controls.OfType<PictureBox>()) // Tìm tất cả PictureBox bên trong control đó.
            {
                if (pic.Image is not null) // Nếu PictureBox đang giữ đối tượng Image.
                {
                    var img = pic.Image; // Lưu tham chiếu ảnh hiện tại.
                    pic.Image = null; // Gỡ ảnh khỏi PictureBox.
                    img.Dispose(); // Giải phóng tài nguyên GDI+ của ảnh.
                }
            }
        }
    }

    private int GetSelectedPageSize() // Lấy số lượng món/trang đang chọn từ cboPageSize.
    {
        return int.TryParse(cboPageSize.SelectedItem?.ToString(), out int size) && size > 0 // Ép kiểu sang int và kiểm tra > 0.
            ? size // Trả về pageSize hợp lệ.
            : 5; // Mặc định 5 nếu chưa parse được.
    }

    private void UpdatePageComboBox(int currentPage, int totalPages) // Cập nhật danh sách trang (1..totalPages) và trang hiện tại vào cboPage.
    {
        _isUpdatingPagination = true; // Bật cờ để chặn SelectedIndexChanged gọi LoadCurrentTabAsync ngoài ý muốn.
        try
        {
            int safeTotalPages = Math.Max(1, totalPages); // Đảm bảo luôn có ít nhất 1 trang.
            cboPage.Items.Clear(); // Xóa danh sách trang cũ.
            for (int i = 1; i <= safeTotalPages; i++) // Thêm các số trang từ 1 đến safeTotalPages.
            {
                cboPage.Items.Add(i); // Thêm số trang i vào cboPage.
            }
            cboPage.SelectedItem = Math.Clamp(currentPage, 1, safeTotalPages); // Chọn trang hiện tại trong phạm vi hợp lệ.
        }
        finally // Luôn tắt cờ sau khi cập nhật xong.
        {
            _isUpdatingPagination = false; // Mở lại phản ứng của SelectedIndexChanged.
        }
    }

    private void lnkLogout_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) // Xử lý khi người dùng bấm liên kết "Logout".
    {
        DialogResult confirm = MessageBox.Show( // Hỏi xác nhận đăng xuất.
            "Bạn có chắc chắn muốn đăng xuất không?",
            "Xác nhận đăng xuất",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes) // Nếu người dùng không đồng ý.
        {
            return; // Hủy đăng xuất.
        }

        SessionContext.Clear(); // Xóa AccessToken và CurrentUser khỏi phiên hiện tại.
        ClearMySelection(); // Reset lựa chọn món ăn hiện tại.

        DisposeCardImages(pnlAllItems); // Giải phóng ảnh ở tab cộng đồng trước khi đóng form.
        DisposeCardImages(pnlMyItems); // Giải phóng ảnh ở tab của tôi trước khi đóng form.

        this.Tag = "REOPEN_LOGIN"; // Gắn cờ tín hiệu cho Program.cs biết để mở lại form đăng nhập.
        this.Close(); // Đóng FormTrangChinh.
    }
}