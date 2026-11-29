// =============================================================================
// [FILE 7/7] Models\BookingModels.cs — MODEL SUẤT CHIẾU (LAB 2), CHI TIẾT GHẾ & HÓA ĐƠN
// =============================================================================
// VAI TRÒ: Định nghĩa 8 suất chiếu chuẩn từ Lab02_Bai05.cs (0.80 / 1.00 / 1.15 / 0.85), SeatDetail, BookingReceipt và BookingResult.
// =============================================================================
namespace Lab04_Bai04.Models;

public sealed record ShowtimeOption(string Time, decimal Rate, string Label)
{
    public override string ToString() => $"{Time}  ·  {Label}";

    // Đối chiếu chính xác mảng Showtimes trong Lab02_Bai05.cs
    public static readonly ShowtimeOption[] All =
    {
        new("Không chọn", 1.00m, "Giá vé chuẩn"),
        new("09:15", 0.80m, "Early Bird (-20%)"),
        new("11:30", 0.80m, "Early Bird (-20%)"),
        new("14:00", 1.00m, "Standard (giá gốc)"),
        new("16:30", 1.00m, "Standard (giá gốc)"),
        new("18:45", 1.15m, "Prime Time (+15%)"),
        new("20:15", 1.15m, "Prime Time (+15%)"),
        new("21:45", 0.85m, "Night Owl (-15%)"),
        new("23:15", 0.85m, "Night Owl (-15%)")
    };
}

public sealed class SeatDetail
{
    public string SeatCode { get; set; } = string.Empty;
    public string TierName { get; set; } = string.Empty;
    public decimal Multiplier { get; set; }
    public decimal Price { get; set; }
}

public sealed class BookingReceipt
{
    public long BookingId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string MovieTitle { get; set; } = string.Empty;
    public int RoomNumber { get; set; }
    public string ShowtimeText { get; set; } = string.Empty;
    public decimal BasePrice { get; set; }
    public List<SeatDetail> Seats { get; set; } = new();
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed record BookingResult(bool Success, string Message, BookingReceipt? Receipt = null);
