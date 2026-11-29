// =============================================================================
// [FILE 6/7] Models\MovieInfo.cs — MODEL DỮ LIỆU PHIM CRAWL TỪ BETACINEMAS.VN
// =============================================================================
// VAI TRÒ: Chứa đúng 6 trường dữ liệu thật trích xuất từ HTML và tuần tự hóa xuống Data\movies.json.
// =============================================================================
namespace Lab04_Bai04.Models;

public class MovieInfo
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string DetailUrl { get; set; } = string.Empty;
    public string PosterUrl { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
}
