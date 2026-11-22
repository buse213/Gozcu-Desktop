using Gozcu.Detection;
using Gozcu.Scanner;
using Gozcu.Scanner.ConsentStore;
using Gozcu.Scanner.Models;

namespace Gozcu.Tests;

internal static class TestData
{
    public const string MsPublisher = "Microsoft Corporation";
    public const string Zoom = "Zoom Video Communications, Inc.";

    public static readonly string[] TrustedPublishers = { MsPublisher, Zoom };

    public static ProcessScanResult Proc(
        string name, string? path, SignatureStatus status, string? publisher = null) =>
        new(new ProcessInfo(1, name, path), new SignatureResult(status, publisher));

    public static StartupScanResult StartupItem(
        string name, string exePath, SignatureStatus status, string? publisher = null) =>
        new(new StartupItemInfo
        {
            Name = name,
            Command = exePath,
            ExePath = exePath,
            LocationType = "HKCU-Run"
        },
            new SignatureResult(status, publisher));

    public static MediaAccessScanResult Media(
        CihazTuru device, UygulamaTuru type, string ad, SignatureStatus status,
        string? publisher = null, bool activeNow = false) =>
        new(new ErisimKaydi { Cihaz = device, Tur = type, Ad = ad, SuAnAktif = activeNow },
            new SignatureResult(status, publisher));
}