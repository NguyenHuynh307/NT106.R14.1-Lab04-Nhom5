// =============================================================================
// [FILE 5/7] Services\BookingRepository.cs — XỬ LÝ NGHIỆP VỤ ĐẶT VÉ & TÍNH TIỀN
// =============================================================================
// VAI TRÒ: Trái tim xử lý đặt vé của Bài 4 (lưu trong bộ nhớ, KHÔNG dùng SQLite vì đề chỉ yêu cầu thông báo khi đặt vé).
// - Công thức giá kế thừa Lab 2 Bài 5: Tiền ghế = Giá vé chuẩn × Hệ số suất chiếu × Hệ số ghế.
// - Đồng bộ chống đặt trùng ghế bằng SemaphoreSlim(1, 1) + nguyên tắc All-or-Nothing (chỉ cần 1 ghế trùng -> hủy cả đơn).
// =============================================================================
using Lab04_Bai04.Models;

namespace Lab04_Bai04.Services;

/// <summary>
/// Quản lý trạng thái ghế và tính tiền đặt vé trong bộ nhớ (kế thừa Lab 2 Bài 5, không dùng SQLite).
/// Dùng SemaphoreSlim(1, 1) chống đặt trùng ghế theo nguyên tắc All-or-Nothing.
/// </summary>
public sealed class BookingRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly HashSet<string> _soldSeats = new(StringComparer.OrdinalIgnoreCase);
    private long _nextBookingId = 1;

    // [HÀM PHÂN HẠNG GHẾ - LAB 2 BÀI 5] A1, A5, C1, C5 = Ghế rìa (×0.25); B2, B3, B4 = Ghế VIP (×2); còn lại = Ghế thường (×1)
    public static (string TierName, decimal Multiplier) GetSeatTier(string seatCode)
    {
        string code = seatCode.Trim().ToUpperInvariant();
        if (code is "A1" or "A5" or "C1" or "C5")
            return ("Ghế rìa", 0.25m);
        if (code is "B2" or "B3" or "B4")
            return ("Ghế VIP", 2.00m);
        return ("Ghế thường", 1.00m);
    }

    // [HÀM TÍNH TIỀN 1 GHẾ] Công thức chuẩn Lab 2: BasePrice * ShowtimeRate * SeatMultiplier
    public static decimal CalculateSeatPrice(string seatCode, decimal basePrice, decimal showtimeRate)
    {
        var (_, mult) = GetSeatTier(seatCode);
        return Math.Round(basePrice * showtimeRate * mult, MidpointRounding.AwayFromZero);
    }

    private static string SeatKey(string movieUrl, int roomNumber, string showtimeTime, string seatCode)
        => $"{movieUrl}|{roomNumber}|{showtimeTime}|{seatCode.Trim().ToUpperInvariant()}";

    // [HÀM LẤY GHẾ ĐÃ BÁN] Trả về tập mã ghế đã bán của đúng (Phim + Phòng + Suất chiếu) hiện tại
    public async Task<HashSet<string>> GetSoldSeatsAsync(
        string movieUrl, int roomNumber, string showtimeTime, CancellationToken ct = default)
    {
        string prefix = $"{movieUrl}|{roomNumber}|{showtimeTime}|";
        var sold = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await _lock.WaitAsync(ct);
        try
        {
            foreach (string key in _soldSeats)
            {
                if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    sold.Add(key[prefix.Length..]);
            }
        }
        finally
        {
            _lock.Release();
        }

        return sold;
    }

    // [HÀM ĐẶT VÉ CHÍNH - ALL-OR-NOTHING] Validate -> khóa SemaphoreSlim -> kiểm tra trùng toàn bộ ghế -> ghi nhận & trả BookingReceipt
    public async Task<BookingResult> BookSeatsAtomicAsync(
        string customerName,
        MovieInfo movie,
        int roomNumber,
        ShowtimeOption showtime,
        decimal basePrice,
        IEnumerable<string> requestedSeats,
        CancellationToken ct = default)
    {
        string cleanName = (customerName ?? string.Empty).Trim();
        if (cleanName.Length == 0)
            return new BookingResult(false, "Vui lòng nhập họ và tên khách hàng.");
        if (basePrice <= 0)
            return new BookingResult(false, "Giá vé chuẩn phải lớn hơn 0.");

        var seats = requestedSeats
            .Select(s => s.Trim().ToUpperInvariant())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        if (seats.Count == 0)
            return new BookingResult(false, "Vui lòng chọn ít nhất 1 ghế trên sơ đồ.");

        await _lock.WaitAsync(ct);
        try
        {
            var conflicts = seats
                .Where(code => _soldSeats.Contains(SeatKey(movie.DetailUrl, roomNumber, showtime.Time, code)))
                .ToList();

            if (conflicts.Count > 0)
            {
                return new BookingResult(
                    false,
                    $"Đặt vé thất bại! Các ghế sau đã có người đặt: {string.Join(", ", conflicts)}.");
            }

            var details = new List<SeatDetail>(seats.Count);
            decimal total = 0m;
            foreach (string code in seats)
            {
                _soldSeats.Add(SeatKey(movie.DetailUrl, roomNumber, showtime.Time, code));
                var (tier, mult) = GetSeatTier(code);
                decimal price = CalculateSeatPrice(code, basePrice, showtime.Rate);
                details.Add(new SeatDetail
                {
                    SeatCode = code,
                    TierName = tier,
                    Multiplier = mult,
                    Price = price
                });
                total += price;
            }

            var receipt = new BookingReceipt
            {
                BookingId = _nextBookingId++,
                CustomerName = cleanName,
                MovieTitle = movie.Title,
                RoomNumber = roomNumber,
                ShowtimeText = showtime.ToString(),
                BasePrice = basePrice,
                Seats = details,
                TotalAmount = total,
                CreatedAt = DateTime.Now
            };

            return new BookingResult(true, "Đặt vé thành công!", receipt);
        }
        finally
        {
            _lock.Release();
        }
    }
}
