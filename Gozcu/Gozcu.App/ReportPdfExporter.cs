using Gozcu.Detection;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace Gozcu.App
{
    /// <summary>
    /// GOZ-19 (US-014): Tarama raporunu PDF olarak kaydeder (PDFsharp 6.2.4, MIT lisanslı).
    /// Yalnızca yazılım bilgisi yazılır (program adı, dosya konumu, risk değerlendirmesi);
    /// kişisel dosya içeriği yoktur. Dosya yalnızca kullanıcının seçtiği yere yazılır, hiçbir yere gönderilmez.
    /// </summary>
    internal static class ReportPdfExporter
    {
        private const double Margin = 40;
        private const string FontFamily = "Arial";   // Windows'ta her zaman var, Türkçe karakterleri (ğ, ş, ı, İ) içerir

        // Fontlar statik yapıcıda, Windows font ayarından SONRA oluşturulur (önce oluşturulursa font bulunamaz).
        private static readonly XFont TitleFont;
        private static readonly XFont ResultFont;
        private static readonly XFont HeaderFont;
        private static readonly XFont BodyFont;
        private static readonly XFont BoldFont;
        private static readonly XFont SmallFont;

        static ReportPdfExporter()
        {
            // PDFsharp 6'nın çekirdek sürümü fontları kendisi bulmaz. Arial dosyalarını doğrudan
            // Windows'un Fonts klasöründen veren küçük bir çözücü kullanıyoruz (en güvenilir yol).
            if (GlobalFontSettings.FontResolver is null)
                GlobalFontSettings.FontResolver = new WindowsArialFontResolver();

            // Unicode: ğ, ş, ı, İ gibi karakterler PDF'e doğru gömülsün.
            var unicode = new XPdfFontOptions(PdfFontEncoding.Unicode);
            TitleFont = new XFont(FontFamily, 18, XFontStyleEx.Bold, unicode);
            ResultFont = new XFont(FontFamily, 14, XFontStyleEx.Bold, unicode);
            HeaderFont = new XFont(FontFamily, 12, XFontStyleEx.Bold, unicode);
            BodyFont = new XFont(FontFamily, 10, XFontStyleEx.Regular, unicode);
            BoldFont = new XFont(FontFamily, 10, XFontStyleEx.Bold, unicode);
            SmallFont = new XFont(FontFamily, 8, XFontStyleEx.Italic, unicode);
        }

        /// <summary>Her yazı tipi isteğine Windows'taki Arial dosyalarını verir (arial, arialbd, ariali, arialbi).</summary>
        private sealed class WindowsArialFontResolver : IFontResolver
        {
            public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) =>
                new((bold, italic) switch
                {
                    (true, true) => "arialbi",
                    (true, false) => "arialbd",
                    (false, true) => "ariali",
                    _ => "arial"
                });

            public byte[] GetFont(string faceName) =>
                System.IO.File.ReadAllBytes(System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Fonts), faceName + ".ttf"));
        }

        public static void Export(ScanReport report, TimeSpan duration, string path)
        {
            using var document = new PdfDocument();
            document.Info.Title = "Gözcü Tarama Raporu";
            document.Info.Creator = "Gözcü";

            var writer = new PageWriter(document);

            // ---------- Başlık ve genel sonuç ----------
            writer.Line("Gözcü Tarama Raporu", TitleFont);
            writer.Space(4);

            var (resultText, resultColor) = MainWindow.ResultStyle(report.Result);
            if (report.WasCancelled && report.Result == OverallResult.Clean)
                (resultText, resultColor) = ("Tarama yarıda kesildi", "#64748B");
            writer.Line(resultText, ResultFont, XColor.FromArgb(ParseRgb(resultColor)));
            writer.Space(6);

            // ---------- Tarama bilgileri ----------
            writer.Wrapped($"Tarih: {report.StartedAt.LocalDateTime:dd.MM.yyyy HH:mm}   ·   " +
                           $"Tür: {(report.ScanType == ScanType.Full ? "Tam tarama" : "Hızlı tarama")}   ·   " +
                           $"Süre: {(int)duration.TotalMinutes:00}:{duration.Seconds:00}", BodyFont);
            writer.Wrapped($"İncelenen: {report.ReviewedCount}   ·   Temiz: {report.CleanCount}   ·   " +
                           $"Bulgu: {report.Findings.Count}   ·   Tanım sürümü: {report.DefinitionVersion}", BodyFont);
            if (report.ScanType == ScanType.Full)
                writer.Wrapped($"Taranan dosya: {report.ScannedFileCount}   ·   Atlanan klasör: {report.SkippedDirectoryCount}", BodyFont);

            var orange = XColor.FromArgb(0xB4, 0x53, 0x09);
            if (report.WasCancelled)
                writer.Wrapped("Tarama iptal edildi; yalnızca o ana kadar incelenenler gösteriliyor.", BodyFont, orange);
            if (report.IsLimitedScan)
                writer.Wrapped("Sınırlı tarama: yönetici izni olmadan bazı sistem süreçleri okunamadı.", BodyFont, orange);

            writer.Space(10);

            // ---------- Bulgular (kategoriye göre) ----------
            if (report.Findings.Count == 0)
            {
                writer.Wrapped(report.WasCancelled
                    ? "Tarama iptal edildi; o ana kadar incelenenlerde izleme yazılımı bulunamadı."
                    : "Tarama tamamlandı, izleme yazılımı bulunamadı.",
                    HeaderFont, XColor.FromArgb(0x16, 0xA3, 0x4A));
            }
            else
            {
                foreach (var group in report.Findings.OrderBy(f => f.Category).GroupBy(f => f.Category))
                {
                    writer.Space(6);
                    writer.Line($"{MainWindow.CategoryText(group.Key)} ({group.Count()})", HeaderFont);
                    writer.Rule();

                    foreach (var finding in group.OrderByDescending(f => f.Level))
                    {
                        writer.KeepTogether(70);   // bulgunun başlığı sayfa sonunda yalnız kalmasın
                        writer.Wrapped($"{finding.Name}   —   Risk seviyesi: {MainWindow.LevelText(finding.Level)}", BoldFont);
                        writer.Wrapped("Konum: " + finding.Path, BodyFont);
                        writer.Wrapped("Neden: " + finding.Reason, BodyFont);
                        writer.Wrapped("Önerilen aksiyon: " + finding.RecommendedAction, BodyFont);
                        writer.Space(6);
                    }
                }
            }

            // ---------- Gizlilik notu ----------
            writer.Space(12);
            writer.Wrapped("Bu rapor yalnızca yazılım bilgisi içerir (program adı, dosya konumu, risk değerlendirmesi). " +
                           "Kişisel dosyalarınızın içeriği rapora eklenmez. Rapor yalnızca sizin seçtiğiniz yere kaydedildi, " +
                           "Gözcü hiçbir yere göndermez.", SmallFont, XColors.Gray);

            writer.Finish();
            document.Save(path);
        }

        private static int ParseRgb(string hex) =>
            unchecked((int)(0xFF000000 | Convert.ToUInt32(hex.TrimStart('#'), 16)));

        /// <summary>Satır satır yazan, taşınca yeni sayfaya geçen küçük yardımcı.</summary>
        private sealed class PageWriter
        {
            private readonly PdfDocument _document;
            private PdfPage _page = null!;
            private XGraphics _gfx = null!;
            private double _y;
            private double _width;
            private double _bottom;
            private int _pageNumber;

            public PageWriter(PdfDocument document)
            {
                _document = document;
                NewPage();
            }

            private void NewPage()
            {
                _gfx?.Dispose();
                _page = _document.AddPage();
                _gfx = XGraphics.FromPdfPage(_page);
                _pageNumber++;
                _width = _page.Width.Point - 2 * Margin;
                _bottom = _page.Height.Point - Margin;
                _y = Margin;

                _gfx.DrawString($"Gözcü · Sayfa {_pageNumber}", SmallFont, XBrushes.Gray,
                    new XPoint(Margin, _page.Height.Point - Margin / 2), XStringFormats.BottomLeft);
            }

            private void EnsureRoom(double height)
            {
                if (_y + height > _bottom)
                    NewPage();
            }

            public void KeepTogether(double height) => EnsureRoom(height);

            public void Space(double points) => _y += points;

            public void Line(string text, XFont font, XColor? color = null)
            {
                double height = font.GetHeight();
                EnsureRoom(height);
                _gfx.DrawString(text, font, new XSolidBrush(color ?? XColors.Black),
                    new XPoint(Margin, _y), XStringFormats.TopLeft);
                _y += height + 2;
            }

            /// <summary>Uzun metni sayfa genişliğine göre satırlara böler (uzun dosya yolları da bölünür).</summary>
            public void Wrapped(string text, XFont font, XColor? color = null)
            {
                foreach (string line in WrapText(text, font))
                    Line(line, font, color);
            }

            public void Rule()
            {
                EnsureRoom(6);
                _gfx.DrawLine(XPens.LightGray, Margin, _y, Margin + _width, _y);
                _y += 6;
            }

            public void Finish() => _gfx.Dispose();

            private IEnumerable<string> WrapText(string text, XFont font)
            {
                var current = "";
                foreach (string word in text.Split(' '))
                {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (_gfx.MeasureString(candidate, font).Width <= _width)
                    {
                        current = candidate;
                        continue;
                    }

                    if (current.Length > 0)
                        yield return current;

                    // Tek başına sığmayan kelime (ör. uzun dosya yolu): karakter karakter böl.
                    current = "";
                    foreach (char ch in word)
                    {
                        if (_gfx.MeasureString(current + ch, font).Width > _width && current.Length > 0)
                        {
                            yield return current;
                            current = "";
                        }
                        current += ch;
                    }
                }

                if (current.Length > 0)
                    yield return current;
            }
        }
    }
}