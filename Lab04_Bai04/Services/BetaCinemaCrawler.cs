// =============================================================================
// [FILE 2/7] Services\BetaCinemaCrawler.cs — TẦNG MẠNG HTTP GET, PARSE HTML & JSON
// =============================================================================
// VAI TRÒ: Giao tiếp Web Server (https://betacinemas.vn/phim.htm) qua HTTPS (TCP+TLS cổng 443).
// - Dùng 1 static readonly HttpClient duy nhất (Connection Pool 2 phút, Timeout 15s) -> tránh cạn cổng tạm.
// - Dùng HtmlAgilityPack (XPath) bóc tách 12 phim -> lưu ra Data\movies.json (UTF-8 giữ nguyên dấu tiếng Việt).
// - Không gọi REST API JSON (đó là Bài 7); Bài 4 lấy HTML trang web thật rồi phân tích DOM.
// =============================================================================
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Lab04_Bai04.Models;

namespace Lab04_Bai04.Services;

public class BetaCinemaCrawler
{
    public const string DefaultUrl = "https://betacinemas.vn/phim.htm";
    private static readonly Uri BaseUri = new("https://betacinemas.vn/");

    // Dùng duy nhất 1 HttpClient suốt đời ứng dụng (tránh cạn cổng tạm & tận dụng Connection Pool)
    private static readonly HttpClient _http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // [HÀM CRAWL CHÍNH] Gửi HTTP GET (kèm User-Agent) -> LoadHtml -> XPath lọc film-info -> chuẩn hóa URL -> lưu Data\movies.json
    public async Task<List<MovieInfo>> CrawlAndSaveAsync(
        string url,
        string jsonSavePath,
        IProgress<(int Percent, string Message)>? progress,
        CancellationToken ct = default)
    {
        progress?.Report((5, "Đang gửi HTTP GET tới Beta Cinemas..."));

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

        using var res = await _http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        string html = await res.Content.ReadAsStringAsync(ct);

        progress?.Report((20, "Đã nhận HTML. Đang phân tích DOM bằng HtmlAgilityPack..."));

        var doc = new HtmlAgilityPack.HtmlDocument();
        doc.LoadHtml(html);

        // Ưu tiên lấy đúng tab "Phim Đang Chiếu" (tab-pane active); dự phòng lấy toàn bộ film-info
        var filmInfoNodes = doc.DocumentNode.SelectNodes(
            "//div[contains(@class,'tab-pane') and contains(@class,'active')]//div[contains(@class,'film-info')]")
            ?? doc.DocumentNode.SelectNodes("//div[contains(@class,'film-info')]");

        if (filmInfoNodes == null || filmInfoNodes.Count == 0)
            throw new InvalidOperationException("Không tìm thấy danh sách phim trên trang web.");

        var results = new List<MovieInfo>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int total = filmInfoNodes.Count;

        for (int i = 0; i < total; i++)
        {
            ct.ThrowIfCancellationRequested();
            var infoNode = filmInfoNodes[i];

            var h3Node = infoNode.SelectSingleNode(".//h3");
            var aNode = infoNode.SelectSingleNode(".//h3//a[@href]");

            // Thuộc tính title của <h3> chứa tên phim đầy đủ không bị cắt "..."
            string rawTitle = h3Node?.GetAttributeValue("title", "") ?? "";
            if (string.IsNullOrWhiteSpace(rawTitle))
                rawTitle = aNode?.InnerText ?? "";
            string title = CleanText(HtmlEntity.DeEntitize(rawTitle));

            string rawHref = aNode?.GetAttributeValue("href", "") ?? "";
            string detailUrl = ToAbsoluteUrl(rawHref);

            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(detailUrl))
                continue;
            if (!seenUrls.Add(detailUrl))
                continue;

            // Tìm ảnh banner ở khối cha chứa thẻ phim
            var cardNode = infoNode.ParentNode?.ParentNode ?? infoNode.ParentNode;
            var imgNodes = cardNode?.SelectNodes(".//img[@src]");
            string rawImg = "";
            if (imgNodes != null)
            {
                foreach (var img in imgNodes)
                {
                    string src = img.GetAttributeValue("src", "");
                    if (!string.IsNullOrWhiteSpace(src) && !src.Contains("icon", StringComparison.OrdinalIgnoreCase))
                    {
                        rawImg = src;
                        break;
                    }
                }
            }

            string genre = "";
            string duration = "";
            var liNodes = infoNode.SelectNodes(".//ul//li");
            if (liNodes != null)
            {
                foreach (var li in liNodes)
                {
                    string text = CleanText(HtmlEntity.DeEntitize(li.InnerText));
                    if (text.StartsWith("Thể loại:", StringComparison.OrdinalIgnoreCase))
                        genre = text["Thể loại:".Length..].Trim();
                    else if (text.StartsWith("Thời lượng:", StringComparison.OrdinalIgnoreCase))
                        duration = text["Thời lượng:".Length..].Trim();
                }
            }

            results.Add(new MovieInfo
            {
                Id = $"M{results.Count + 1:D2}",
                Title = title,
                DetailUrl = detailUrl,
                PosterUrl = ToAbsoluteUrl(rawImg),
                Genre = genre,
                Duration = duration
            });

            int percent = 20 + (int)((i + 1) * 30.0 / total);
            progress?.Report((percent, $"Đã bóc tách ({i + 1}/{total}): {title}"));
        }

        string? dir = Path.GetDirectoryName(jsonSavePath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(results, JsonOpts);
        await File.WriteAllTextAsync(jsonSavePath, json, new UTF8Encoding(false), ct);

        progress?.Report((55, $"Đã lưu {results.Count} phim vào movies.json. Đang tải ảnh banner..."));
        return results;
    }

    // [DỰ PHÒNG OFFLINE] Đọc lại danh sách phim từ Data\movies.json khi mất mạng hoặc web thay đổi cấu trúc
    public async Task<List<MovieInfo>> LoadFromJsonAsync(string jsonPath, CancellationToken ct = default)
    {
        if (!File.Exists(jsonPath))
            return new List<MovieInfo>();

        string json = await File.ReadAllTextAsync(jsonPath, Encoding.UTF8, ct);
        return JsonSerializer.Deserialize<List<MovieInfo>>(json, JsonOpts) ?? new List<MovieInfo>();
    }

    // [TẢI ẢNH BANNER] Dùng chung _http tải mảng byte ảnh poster và chuyển thành Bitmap hiển thị lên PictureBox
    public async Task<Image?> DownloadImageAsync(string url, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
                return null;

            byte[] bytes = await res.Content.ReadAsByteArrayAsync(ct);
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch
        {
            return null;
        }
    }

    // [CHUẨN HÓA URL] Đổi đường dẫn tương đối (/chi-tiet-phim.htm?...) thành URL tuyệt đối hợp lệ cho WebView2
    private static string ToAbsoluteUrl(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            return string.Empty;
        return Uri.TryCreate(BaseUri, rawUrl.Trim(), out var uri) ? uri.AbsoluteUri : rawUrl.Trim();
    }

    private static string CleanText(string input)
    {
        return Regex.Replace(input ?? "", @"\s+", " ").Trim();
    }
}
