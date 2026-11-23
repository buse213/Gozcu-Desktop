using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Detection;

/// <summary>Tarayıcıdan gelen tek bir kaydı puanlayıp Finding'e çevirir.</summary>
public sealed class FindingEvaluator
{
    // Puanlar tek yerde: ayarlamak gerekince burayı değiştiririz.
    // İmza puanları (2 ve 4) RiskScorer'dan gelir.
    private const int RiskyFolderPoints = 2;
    private const int ImpostorPoints = 5;
    private const int StartupPoints = 1;
    private const int MediaAccessPoints = 1;
    private const int ActiveNowPoints = 1;

    private static readonly string[] RiskyFolders =
        { @"\Temp\", @"\Downloads\", @"\AppData\", @"\ProgramData\", @"\Users\Public\" };

    private static readonly string[] SystemProcessNames =
        { "svchost.exe", "lsass.exe", "csrss.exe", "winlogon.exe", "services.exe", "explorer.exe" };

    private readonly HashSet<string> _trustedPublishers;

    /// <param name="trustedPublishers">Güvenilir yayıncı adları (örn. "Microsoft Corporation").</param>
    public FindingEvaluator(IEnumerable<string>? trustedPublishers = null)
    {
        _trustedPublishers = new HashSet<string>(
            trustedPublishers ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
    }

    public Finding EvaluateProcess(ProcessScanResult scan)
    {
        ProcessInfo process = scan.Process;
        string path = process.Path ?? "";

        if (IsTrusted(scan.Signature))
            return TrustedFinding(process.Name, path, FindingCategory.Other, scan.Signature.Publisher!);

        var card = new ScoreCard();
        AddSignaturePoints(card, process.Name, process.Path, scan.Signature);
        AddRiskyFolderPoints(card, path, scan.Signature);

        if (LooksLikeSystemImpostor(process.Name, path))
            card.Add(ImpostorPoints,
                "Windows'un kendi sürecinin adını taşıyor ama sistem klasöründe değil (ad taklidi olabilir).");

        return Build(process.Name, path, FindingCategory.Other, card);
    }

    public Finding EvaluateStartupItem(StartupScanResult scan)
    {
        StartupItemInfo item = scan.Item;

        if (IsTrusted(scan.Signature))
            return TrustedFinding(item.Name, item.ExePath, FindingCategory.Persistence, scan.Signature.Publisher!);

        var card = new ScoreCard();
        card.Add(StartupPoints, $"Bilgisayar açılınca otomatik başlıyor ({item.LocationType}).");
        AddSignaturePoints(card, item.Name, item.ExePath, scan.Signature);
        AddRiskyFolderPoints(card, item.ExePath, scan.Signature);

        return Build(item.Name, item.ExePath, FindingCategory.Persistence, card);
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

        if (IsTrusted(scan.Signature))
            return TrustedFinding(name, path, category, scan.Signature.Publisher!);

        var card = new ScoreCard();
        card.Add(MediaAccessPoints, $"{noun} erişim kaydı var.");

        if (record.SuAnAktif)
            card.Add(ActiveNowPoints, $"Şu anda {accusative} kullanıyor.");

        if (isDesktopApp)
        {
            AddSignaturePoints(card, name, record.Ad, scan.Signature);
            AddRiskyFolderPoints(card, record.Ad, scan.Signature);
        }

        return Build(name, path, category, card);
    }

    /// <summary>Puanı risk seviyesine çevirir. RiskScorer'daki eşiklerle aynı olmalı.</summary>
    public static RiskLevel LevelFromScore(int score) => score switch
    {
        >= 9 => RiskLevel.Critical,
        >= 6 => RiskLevel.High,
        >= 3 => RiskLevel.Medium,
        _ => RiskLevel.Low
    };

    // ---------- yardımcı metotlar ----------

    private bool IsTrusted(SignatureResult signature) =>
        signature.Status == SignatureStatus.Valid
        && !string.IsNullOrWhiteSpace(signature.Publisher)
        && _trustedPublishers.Contains(signature.Publisher!);

    /// <summary>İmza puanını yeniden hesaplamak yerine RiskScorer'a soruyoruz.</summary>
    private static void AddSignaturePoints(ScoreCard card, string name, string? path, SignatureResult signature)
    {
        RiskResult result = RiskScorer.Evaluate(new ProcessInfo(0, name, path), signature);
        if (result.Score > 0)
            card.Add(result.Score, string.Join(" ", result.Reasons));
        else if (signature.Status == SignatureStatus.Valid)
            card.Add(0, SignedNote(signature.Publisher));
    }

    private static void AddRiskyFolderPoints(ScoreCard card, string path, SignatureResult signature)
    {
        if (signature.Status != SignatureStatus.Valid   // geçerli imzalı program klasörü yüzünden şüpheli sayılmaz
            && !IsStoreManaged(path)
            && RiskyFolders.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase)))
            card.Add(RiskyFolderPoints, "Normalde program yüklenmeyen bir klasörde çalışıyor.");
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

    // Microsoft Store uygulamaları ...\WindowsApps\ altında Windows tarafından yönetilir; bu klasör şüpheli sayılmaz.
    private static bool IsStoreManaged(string path) =>
        path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);

    // Geçerli imzayı puan vermeden gerekçeye yazar: kullanıcı yayıncıyı görür.
    private static string SignedNote(string? publisher) =>
        string.IsNullOrWhiteSpace(publisher)
            ? "Dijital imzası geçerli."
            : $"Dijital imzası geçerli (yayıncı: {publisher}).";

    private static string FileNameOf(string path)
    {
        string fileName = System.IO.Path.GetFileName(path);
        return string.IsNullOrEmpty(fileName) ? path : fileName;
    }

    private static Finding TrustedFinding(string name, string path, FindingCategory category, string publisher) =>
        new()
        {
            Name = name,
            Path = path,
            Category = category,
            Level = RiskLevel.Low,
            Score = 0,
            Reason = $"İmzalı ve güvenilir yayıncıya ({publisher}) ait; muhtemelen güvenli.",
            RecommendedAction = ActionFor(RiskLevel.Low)
        };

    private static Finding Build(string name, string path, FindingCategory category, ScoreCard card)
    {
        var level = LevelFromScore(card.Score);

        string reason = card.Reasons.Count == 0
            ? "Şüpheli bir belirti bulunmadı; muhtemelen güvenli."
            : string.Join(" ", card.Reasons);

        if (level == RiskLevel.Low && card.Reasons.Count > 0)
            reason += " Tek başına şüpheli sayılmaz.";

        return new Finding
        {
            Name = name,
            Path = path,
            Category = category,
            Level = level,
            Score = card.Score,
            Reason = reason,
            RecommendedAction = ActionFor(level)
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

        public void Add(int points, string reason)
        {
            Score += points;
            Reasons.Add(reason);
        }
    }
}