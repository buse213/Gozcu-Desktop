using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>Tarayıcıdan gelen tek bir kaydı puanlayıp Finding'e çevirir.</summary>
public sealed class FindingEvaluator
{
    // Puanlar ScoringWeights.cs dosyasında (tek yer). Burada sadece kısa adlar var.
    // İmza puanları da ScoringWeights'ten, RiskScorer üzerinden gelir.
    private const int RiskyFolderPoints = ScoringWeights.RunsFromUserFolder;
    private const int ImpostorPoints = ScoringWeights.NameSpoofing;
    private const int StartupPoints = ScoringWeights.AutoStart;
    private const int MediaAccessPoints = ScoringWeights.MediaAccessHistory;
    private const int ActiveNowPoints = ScoringWeights.ActiveNow;

    private static readonly string[] RiskyFolders =
        { @"\Temp\", @"\Downloads\", @"\AppData\", @"\Desktop\", @"\ProgramData\", @"\Users\Public\" };

    private static readonly string[] SystemProcessNames =
        { "svchost.exe", "lsass.exe", "csrss.exe", "winlogon.exe", "services.exe", "explorer.exe" };

    private readonly HashSet<string> _trustedPublishers;
    private readonly HashSet<string> _userTrustedHashes;
    private readonly IWindowChecker? _windowChecker;

    /// <param name="trustedPublishers">
    /// Ek güvenilir yayıncı adları. KnownTrustedPublishers listesi her zaman geçerlidir (GOZ-16),
    /// bu parametre yalnızca ona ek olarak kullanılır.
    /// </param>
    /// <param name="userTrustedHashes">
    /// Kullanıcının "Güvenilir İşaretle" dediği dosyaların SHA-256 özetleri (ITrustStore.GetAllAsync'ten).
    /// </param>
    public FindingEvaluator(
        IEnumerable<string>? trustedPublishers = null,
        IEnumerable<string>? userTrustedHashes = null,
        IWindowChecker? windowChecker = null)
    {
        _windowChecker = windowChecker;
        _trustedPublishers = new HashSet<string>(
            trustedPublishers ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
        _userTrustedHashes = new HashSet<string>(
            userTrustedHashes ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
    }

    public Finding EvaluateProcess(ProcessScanResult scan)
    {
        ProcessInfo process = scan.Process;
        string path = process.Path ?? "";

        var card = new ScoreCard();
        AddSignaturePoints(card, process.Name, process.Path, scan.Signature);
        AddKnownPublisherPoints(card, scan.Signature);
        AddRiskyFolderPoints(card, path);

        if (LooksLikeSystemImpostor(process.Name, path))
            card.Add(ImpostorPoints,
                "Windows'un kendi sürecinin adını taşıyor ama sistem klasöründe değil (ad taklidi olabilir).");

        // GOZ-29: klavye dinleme / ekran yakalama sinyali (başka belirtilerle birlikte).
        FindingCategory category = AddInputSignalPoints(card, scan, path);

        return ApplyUserTrust(Build(process.Name, path, category, card, scan.Signature.Publisher));
    }

    public Finding EvaluateStartupItem(StartupScanResult scan)
    {
        StartupItemInfo item = scan.Item;

        var card = new ScoreCard();
        card.Add(StartupPoints, $"Bilgisayar açılınca otomatik başlıyor ({item.LocationType}).");
        AddSignaturePoints(card, item.Name, item.ExePath, scan.Signature);
        AddKnownPublisherPoints(card, scan.Signature);

        // Hem imzasız hem açılışta otomatik başlıyorsa kalıcı yerleşim şüphesi artar.
        if (scan.Signature.Status == SignatureStatus.NotSigned)
            card.Add(ScoringWeights.UnsignedAutoStart,
                "İmzasız bir program olduğu halde bilgisayar açılınca otomatik başlıyor.");

        AddRiskyFolderPoints(card, item.ExePath);

        return ApplyUserTrust(Build(item.Name, item.ExePath, FindingCategory.Persistence, card, scan.Signature.Publisher));
    }

    public Finding EvaluateMediaAccess(MediaAccessScanResult scan)
    {
        ErisimKaydi record = scan.Record;
        bool isDesktopApp = record.Tur == UygulamaTuru.Masaustu;

        // Masaüstü uygulamasında Ad = dosya yolu; Store uygulamasında Ad = paket adı.
        string path = isDesktopApp ? record.Ad : "Microsoft Store uygulaması";
        string name = isDesktopApp ? FileNameOf(record.Ad) : record.Ad;

        var (category, noun, accusative) = record.Cihaz == CihazTuru.Kamera
            ? (FindingCategory.Camera, "Kamera", "kamerayı")
            : (FindingCategory.Audio, "Mikrofon", "mikrofonu");

        var card = new ScoreCard();
        card.Add(MediaAccessPoints, $"{noun} erişim kaydı var.");

        if (record.SuAnAktif)
        {
            card.Add(ActiveNowPoints, $"Şu anda {accusative} kullanıyor.");

            // Penceresi yokken kullanıyorsa daha şüpheli (yalnızca masaüstü uygulamaları, durum "false" ise).
            if (isDesktopApp && _windowChecker?.HasVisibleWindow(record.Ad) == false)
                card.Add(ScoringWeights.HiddenMicOrCamera,
                    $"Ekranda görünen bir penceresi yokken {accusative} kullanıyor.");
        }

        if (isDesktopApp && scan.FileMissing)
        {
            // GOZ-32 (yanlış alarm denemesi): Discord güncellenince eski sürüm klasörü, klasik Teams
            // kaldırılınca Teams.exe silinmişti ama Windows erişim kaydı duruyordu; AppData puanıyla Orta çıkıyordu.
            // Silinmiş bir dosyanın imzası ve konumu değerlendirilemez, şu an çalışan bir program da yoktur.
            // Yalnızca kayıt puanı kalır (Düşük); şu an aktifse "Şu anda kullanıyor" kuralları yine uygulanır.
            card.Add(0, "Program dosyası artık yok (kaldırılmış ya da güncellenmiş olabilir), bu eski bir kayıt.");
        }
        else if (isDesktopApp)
        {
            AddSignaturePoints(card, name, record.Ad, scan.Signature);
            AddKnownPublisherPoints(card, scan.Signature);
            AddRiskyFolderPoints(card, record.Ad);
        }

        string? publisher = isDesktopApp && !scan.FileMissing ? scan.Signature.Publisher : null;
        return ApplyUserTrust(Build(name, path, category, card, publisher));
    }

    /// <summary>Puanı risk seviyesine çevirir. RiskScorer'daki eşiklerle aynı olmalı.</summary>
    public static RiskLevel LevelFromScore(int score) => score switch
    {
        >= ScoringWeights.CriticalMin => RiskLevel.Critical,
        >= ScoringWeights.HighMin => RiskLevel.High,
        >= ScoringWeights.MediumMin => RiskLevel.Medium,
        _ => RiskLevel.Low
    };

    // ---------- yardımcı metotlar ----------

    /// <summary>
    /// İmza GEÇERLİ olmalı ve yayıncı güvenilir listelerden birinde olmalı.
    /// Yalnızca yayıncı adına bakmak yetmez: imzası geçersiz bir dosya da "Microsoft Corporation" adını taşıyabilir.
    /// </summary>
    private bool IsTrusted(SignatureResult signature) =>
        signature.Status == SignatureStatus.Valid
        && !string.IsNullOrWhiteSpace(signature.Publisher)
        && (_trustedPublishers.Contains(signature.Publisher!)
            || KnownTrustedPublishers.IsKnownPublisher(signature.Publisher));

    /// <summary>
    /// Kullanıcı bu dosyayı daha önce "Güvenilir İşaretle" dediyse tekrar uyarı vermeyiz (US-013).
    /// Eşleşme dosya özeti ile yapılır: dosya değişirse (ör. aynı yola başka bir program yazılırsa) güven geçerli olmaz.
    /// Özet yalnızca Orta ve üzeri bulgular için hesaplanır, her süreci hash'lemek taramayı yavaşlatırdı.
    /// </summary>
    private Finding ApplyUserTrust(Finding finding)
    {
        if (_userTrustedHashes.Count == 0 || finding.Level < RiskLevel.Medium)
            return finding;

        string? hash = FileHash.TryComputeSha256(finding.Path);
        if (hash is null || !_userTrustedHashes.Contains(hash))
            return finding;

        return new Finding
        {
            Name = finding.Name,
            Path = finding.Path,
            Category = finding.Category,
            Level = RiskLevel.Low,
            Score = 0,
            Reason = "Bu öğeyi daha önce güvenilir olarak işaretlediniz.",
            RecommendedAction = ActionFor(RiskLevel.Low),
            Publisher = finding.Publisher
        };
    }

    /// <summary>
    /// Tanınan yayıncı ve geçerli imza: puanı düşürür (kart: -3). Puan bir kenara çekilmez,
    /// diğer kurallar da uygulanır; sonuç Düşük kalırsa Build "muhtemelen güvenli" notunu ekler.
    /// </summary>
    private void AddKnownPublisherPoints(ScoreCard card, SignatureResult signature)
    {
        if (!IsTrusted(signature))
            return;

        card.Add(ScoringWeights.TrustedPublisherValidSig,
            $"İmzalı ve tanınan bir yayıncıya ({signature.Publisher}) ait.");
        card.KnownPublisher = true;
    }

    /// <summary>İmza puanını yeniden hesaplamak yerine RiskScorer'a soruyoruz.</summary>
    private static void AddSignaturePoints(ScoreCard card, string name, string? path, SignatureResult signature)
    {
        RiskResult result = RiskScorer.Evaluate(new ProcessInfo(0, name, path), signature);
        if (result.Score > 0)
            card.Add(result.Score, string.Join(" ", result.Reasons));
    }

    private static void AddRiskyFolderPoints(ScoreCard card, string path)
    {
        if (IsInRiskyFolder(path))
            card.Add(RiskyFolderPoints, "Normalde program yüklenmeyen bir klasörde çalışıyor.");
    }

    private static bool IsInRiskyFolder(string path) =>
        RiskyFolders.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// GOZ-29 (US-005, US-008): Import tablosundaki klavye dinleme / ekran yakalama işlevleri.
    /// GOZ-22 kararı: sinyal tek başına kanıt değildir (meşru programlar da kullanır). Yalnızca
    /// imzasız/geçersiz imza ya da riskli klasör ile birlikte puana girer; görünür penceresi yoksa
    /// ek puan alır. Penceresizlik TEK BAŞINA yetmez: geçerli imzalı arka plan servisleri doğal olarak
    /// penceresizdir (ölçüm: Realtek ses servisi RtkAudUService yanlış alarm veriyordu).
    /// Tanınan yayıncı + geçerli imza (ekran klavyesi, yazım denetleyici...) hiç işaretlenmez;
    /// adı aynı ama imzasız bir kopya (ör. AppData'daki sahte osk.exe) işaretlenir.
    /// </summary>
    /// <returns>Bulgunun kategorisi: Klavye, Ekran kaydı ya da (sinyal sayılmadıysa) Diğer.</returns>
    private FindingCategory AddInputSignalPoints(ScoreCard card, ProcessScanResult scan, string path)
    {
        ImportSignals? imports = scan.Imports;
        if (imports is null || (!imports.HasKeyboard && !imports.HasScreenCapture))
            return FindingCategory.Other;

        if (IsTrusted(scan.Signature))
            return FindingCategory.Other;

        bool unsignedOrInvalid = scan.Signature.Status is SignatureStatus.NotSigned or SignatureStatus.Invalid;
        bool riskyFolder = IsInRiskyFolder(path);
        bool hidden = _windowChecker?.HasVisibleWindow(path) == false;   // bilinmiyorsa (null) gizli sayılmaz

        if (!unsignedOrInvalid && !riskyFolder)
            return FindingCategory.Other;   // imza ve konum normal: sinyal (pencere olmasa bile) şüpheli sayılmaz

        if (imports.HasKeyboard)
            card.Add(ScoringWeights.KeyboardHookImports,
                $"Klavyede basılan tuşları dinlemeye yarayan Windows işlevlerini kullanıyor ({string.Join(", ", imports.KeyboardApis)}).");

        if (imports.HasScreenCapture)
            card.Add(ScoringWeights.ScreenCaptureImports,
                $"Ekran görüntüsü almaya yarayan Windows işlevlerini kullanıyor ({string.Join(", ", imports.ScreenCaptureApis)}).");

        if (hidden)
            card.Add(ScoringWeights.HiddenWindowWithInputSignal, "Ekranda görünen bir penceresi yok.");

        return imports.HasKeyboard ? FindingCategory.Keyboard : FindingCategory.ScreenRecording;
    }

    private static bool LooksLikeSystemImpostor(string name, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;   // yol okunamadıysa tahmin yürütme
        bool usesSystemName = SystemProcessNames.Contains(name, StringComparer.OrdinalIgnoreCase);
        return usesSystemName && !IsInSystemFolder(path);
    }

    private static bool IsInSystemFolder(string path) =>
        path.Contains(@"\Windows\System32\", StringComparison.OrdinalIgnoreCase)
        || path.Contains(@"\Windows\SysWOW64\", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(@"\Windows\explorer.exe", StringComparison.OrdinalIgnoreCase);

    private static string FileNameOf(string path)
    {
        string fileName = System.IO.Path.GetFileName(path);
        return string.IsNullOrEmpty(fileName) ? path : fileName;
    }

    private static Finding Build(string name, string path, FindingCategory category, ScoreCard card, string? publisher = null)
    {
        int score = Math.Max(0, card.Score);   // yayıncı indirimi puanı eksiye düşürmesin
        var level = LevelFromScore(score);

        string reason = card.Reasons.Count == 0
            ? "Şüpheli bir belirti bulunmadı; muhtemelen güvenli."
            : string.Join(" ", card.Reasons);

        if (level == RiskLevel.Low && card.KnownPublisher)
            reason += " Bu yüzden muhtemelen güvenli.";
        else if (level == RiskLevel.Low && card.Reasons.Count > 0)
            reason += " Tek başına şüpheli sayılmaz.";

        return new Finding
        {
            Name = name,
            Path = path,
            Category = category,
            Level = level,
            Score = score,
            Reason = reason,
            RecommendedAction = ActionFor(level),
            Publisher = publisher ?? ""
        };
    }

    private static string ActionFor(RiskLevel level) => level switch
    {
        RiskLevel.Low => "İşlem gerekmiyor.",
        RiskLevel.Medium => "Bu yazılımı tanıyıp tanımadığınızı kontrol edin. Tanımıyorsanız yayıncısını araştırın.",
        _ => "Bu yazılımı tanımıyorsanız karantinaya alın ve bir güvenlik uzmanına danışın."
    };

    /// <summary>Puan ve gerekçeleri biriktiren küçük yardımcı sınıf.</summary>
    private sealed class ScoreCard
    {
        public int Score { get; private set; }
        public List<string> Reasons { get; } = new();
        public bool KnownPublisher { get; set; }

        public void Add(int points, string reason)
        {
            Score += points;
            Reasons.Add(reason);
        }
    }
}
