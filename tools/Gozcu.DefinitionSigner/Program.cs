using System.Security.Cryptography;

// Gözcü tanım dosyası imzalama aracı (GOZ-21).
// keygen <klasör>          : anahtar çifti üretir (depo DIŞINDA bir klasöre!)
// sign <json> <özel.pem>   : <json>.sig dosyasını üretir
// verify <json> <açık.pem> : imzayı kontrol eder

if (args.Length == 0) return Usage();

switch (args[0])
{
    case "keygen" when args.Length == 2:
    {
        string dir = Path.GetFullPath(args[1]);
        if (IsInsideGitRepo(dir))
        {
            Console.WriteLine("HATA: Özel anahtar bir Git deposunun içine yazılamaz. Depo dışında bir klasör seçin.");
            return 1;
        }

        Directory.CreateDirectory(dir);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        File.WriteAllText(Path.Combine(dir, "definitions-private.pem"), key.ExportPkcs8PrivateKeyPem());
        string publicPem = key.ExportSubjectPublicKeyInfoPem();
        File.WriteAllText(Path.Combine(dir, "definitions-public.pem"), publicPem);

        Console.WriteLine($"Anahtarlar yazıldı: {dir}");
        Console.WriteLine("Açık anahtar (koda gömülecek):");
        Console.WriteLine(publicPem);
        return 0;
    }

    case "sign" when args.Length == 3:
    {
        byte[] data = File.ReadAllBytes(args[1]);
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(args[2]));
        byte[] signature = key.SignData(data, HashAlgorithmName.SHA256);
        File.WriteAllText(args[1] + ".sig", Convert.ToBase64String(signature));
        Console.WriteLine($"İmza yazıldı: {args[1]}.sig");
        return 0;
    }

    case "verify" when args.Length == 3:
    {
        byte[] data = File.ReadAllBytes(args[1]);
        byte[] signature = Convert.FromBase64String(File.ReadAllText(args[1] + ".sig").Trim());
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(args[2]));
        bool ok = key.VerifyData(data, signature, HashAlgorithmName.SHA256);
        Console.WriteLine(ok ? "İmza GEÇERLİ" : "İmza GEÇERSİZ");
        return ok ? 0 : 1;
    }

    default:
        return Usage();
}

static int Usage()
{
    Console.WriteLine("Kullanım:");
    Console.WriteLine("  keygen <klasör>");
    Console.WriteLine("  sign   <definitions.json> <definitions-private.pem>");
    Console.WriteLine("  verify <definitions.json> <definitions-public.pem>");
    return 1;
}

static bool IsInsideGitRepo(string dir)
{
    for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, ".git")))
            return true;
    return false;
}