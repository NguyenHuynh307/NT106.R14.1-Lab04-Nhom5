using Microsoft.Data.Sqlite;
using Lab04_Bai04.Models;

namespace Lab04_Bai04.Services;

/// <summary>
/// Lưu trữ khách hàng và vé đã đặt bằng SQLite.
/// Dùng Transaction (BEGIN IMMEDIATE) + ràng buộc UNIQUE(MovieUrl, RoomNumber, Showtime, SeatCode)
/// để chống đặt trùng ghế ở tầng CSDL và giữ nguyên trạng thái ghế sau khi tắt/mở lại ứng dụng.
/// </summary>
public sealed class BookingRepository
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public BookingRepository(string dbPath)
    {
        DatabasePath = dbPath;
        string? dir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = 5
        }.ToString();

        EnsureSchema();
    }

    // Quy tắc hệ số ghế chuẩn từ Lab02_Bai05.cs (SeatMultiplier)
    public static (string TierName, decimal Multiplier) GetSeatTier(string seatCode)
    {
        string code = seatCode.Trim().ToUpperInvariant();
        if (code is "A1" or "A5" or "C1" or "C5")
            return ("Ghế rìa", 0.25m);
        if (code is "B2" or "B3" or "B4")
            return ("Ghế VIP", 2.00m);
        return ("Ghế thường", 1.00m);
    }

    public static decimal CalculateSeatPrice(string seatCode, decimal basePrice, decimal showtimeRate)
    {
        var (_, mult) = GetSeatTier(seatCode);
        return Math.Round(basePrice * showtimeRate * mult, MidpointRounding.AwayFromZero);
    }

    private void EnsureSchema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Bookings (
    BookingId    INTEGER PRIMARY KEY AUTOINCREMENT,
    CustomerName TEXT    NOT NULL,
    MovieUrl     TEXT    NOT NULL,
    MovieTitle   TEXT    NOT NULL,
    RoomNumber   INTEGER NOT NULL,
    Showtime     TEXT    NOT NULL,
    BasePrice    REAL    NOT NULL,
    TotalAmount  REAL    NOT NULL,
    CreatedAt    TEXT    NOT NULL
);

CREATE TABLE IF NOT EXISTS BookingSeats (
    BookingSeatId INTEGER PRIMARY KEY AUTOINCREMENT,
    BookingId     INTEGER NOT NULL,
    MovieUrl      TEXT    NOT NULL,
    RoomNumber    INTEGER NOT NULL,
    Showtime      TEXT    NOT NULL,
    SeatCode      TEXT    NOT NULL,
    TierName      TEXT    NOT NULL,
    SeatPrice     REAL    NOT NULL,
    FOREIGN KEY (BookingId) REFERENCES Bookings(BookingId) ON DELETE CASCADE,
    CONSTRAINT UQ_Movie_Room_Showtime_Seat UNIQUE (MovieUrl, RoomNumber, Showtime, SeatCode)
);";
        cmd.ExecuteNonQuery();
    }

    public async Task<HashSet<string>> GetSoldSeatsAsync(
        string movieUrl, int roomNumber, string showtimeTime, CancellationToken ct = default)
    {
        var sold = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
SELECT SeatCode
FROM BookingSeats
WHERE MovieUrl = $url AND RoomNumber = $room AND Showtime = $showtime;";
        cmd.Parameters.AddWithValue("$url", movieUrl);
        cmd.Parameters.AddWithValue("$room", roomNumber);
        cmd.Parameters.AddWithValue("$showtime", showtimeTime);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            sold.Add(reader.GetString(0));

        return sold;
    }

    /// <summary>
    /// Đặt đơn lẻ hoặc đặt cùng lúc nhiều vé theo nguyên tắc All-or-Nothing trong 1 SQLite Transaction.
    /// Chỉ cần 1 ghế đã được đặt trước -> Rollback toàn bộ đơn và trả danh sách ghế trùng.
    /// </summary>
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

        var details = new List<SeatDetail>(seats.Count);
        decimal total = 0m;
        foreach (string code in seats)
        {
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

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var beginCmd = conn.CreateCommand();
        beginCmd.CommandText = "BEGIN IMMEDIATE;";
        await beginCmd.ExecuteNonQueryAsync(ct);

        try
        {
            var conflicts = new List<string>();
            foreach (string code in seats)
            {
                await using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = @"
SELECT 1 FROM BookingSeats
WHERE MovieUrl = $url AND RoomNumber = $room AND Showtime = $showtime AND SeatCode = $seat
LIMIT 1;";
                checkCmd.Parameters.AddWithValue("$url", movie.DetailUrl);
                checkCmd.Parameters.AddWithValue("$room", roomNumber);
                checkCmd.Parameters.AddWithValue("$showtime", showtime.Time);
                checkCmd.Parameters.AddWithValue("$seat", code);

                object? exists = await checkCmd.ExecuteScalarAsync(ct);
                if (exists != null)
                    conflicts.Add(code);
            }

            if (conflicts.Count > 0)
            {
                await ExecuteSqlAsync(conn, "ROLLBACK;", ct);
                return new BookingResult(
                    false,
                    $"Đặt vé thất bại! Các ghế sau đã có người đặt: {string.Join(", ", conflicts)}.");
            }

            DateTime now = DateTime.Now;
            await using var insertBooking = conn.CreateCommand();
            insertBooking.CommandText = @"
INSERT INTO Bookings (CustomerName, MovieUrl, MovieTitle, RoomNumber, Showtime, BasePrice, TotalAmount, CreatedAt)
VALUES ($name, $url, $title, $room, $showtime, $basePrice, $total, $created);
SELECT last_insert_rowid();";
            insertBooking.Parameters.AddWithValue("$name", cleanName);
            insertBooking.Parameters.AddWithValue("$url", movie.DetailUrl);
            insertBooking.Parameters.AddWithValue("$title", movie.Title);
            insertBooking.Parameters.AddWithValue("$room", roomNumber);
            insertBooking.Parameters.AddWithValue("$showtime", showtime.Time);
            insertBooking.Parameters.AddWithValue("$basePrice", (double)basePrice);
            insertBooking.Parameters.AddWithValue("$total", (double)total);
            insertBooking.Parameters.AddWithValue("$created", now.ToString("yyyy-MM-dd HH:mm:ss"));

            long bookingId = (long)(await insertBooking.ExecuteScalarAsync(ct) ?? 0L);

            foreach (var item in details)
            {
                await using var insertSeat = conn.CreateCommand();
                insertSeat.CommandText = @"
INSERT INTO BookingSeats (BookingId, MovieUrl, RoomNumber, Showtime, SeatCode, TierName, SeatPrice)
VALUES ($bid, $url, $room, $showtime, $seat, $tier, $price);";
                insertSeat.Parameters.AddWithValue("$bid", bookingId);
                insertSeat.Parameters.AddWithValue("$url", movie.DetailUrl);
                insertSeat.Parameters.AddWithValue("$room", roomNumber);
                insertSeat.Parameters.AddWithValue("$showtime", showtime.Time);
                insertSeat.Parameters.AddWithValue("$seat", item.SeatCode);
                insertSeat.Parameters.AddWithValue("$tier", item.TierName);
                insertSeat.Parameters.AddWithValue("$price", (double)item.Price);
                await insertSeat.ExecuteNonQueryAsync(ct);
            }

            await ExecuteSqlAsync(conn, "COMMIT;", ct);

            var receipt = new BookingReceipt
            {
                BookingId = bookingId,
                CustomerName = cleanName,
                MovieTitle = movie.Title,
                RoomNumber = roomNumber,
                ShowtimeText = showtime.ToString(),
                BasePrice = basePrice,
                Seats = details,
                TotalAmount = total,
                CreatedAt = now
            };

            return new BookingResult(true, "Đặt vé thành công!", receipt);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            await ExecuteSqlAsync(conn, "ROLLBACK;", ct);
            return new BookingResult(false, "Đặt vé thất bại: một hoặc nhiều ghế vừa được người khác đặt trước.");
        }
        catch (Exception ex)
        {
            await ExecuteSqlAsync(conn, "ROLLBACK;", ct);
            return new BookingResult(false, $"Lỗi lưu cơ sở dữ liệu: {ex.Message}");
        }
    }

    private static async Task ExecuteSqlAsync(SqliteConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
