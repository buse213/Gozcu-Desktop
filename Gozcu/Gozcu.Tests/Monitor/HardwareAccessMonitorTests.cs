using System;
using System.Collections.Generic;
using Gozcu.Monitor;
using Gozcu.Scanner.ConsentStore;
using Xunit;

namespace Gozcu.Tests.MonitorTests;

/// <summary>
/// Her test 3 aşamalıdır (AAA kuralı):
///   Arrange = hazırlık,  Act = eylemi yap,  Assert = sonucu doğrula.
/// Testler gerçek kayıt defterine DOKUNMAZ; sahte nesneler kullanır.
/// </summary>
public class HardwareAccessMonitorTests
{
    private readonly FakeConsentStoreReader _reader = new();
    private readonly FakeRegistryChangeWatcher _watcher = new();
    private readonly SeenAppCache _cache = new();
    private readonly List<HardwareAccessEventArgs> _events = new();
    private readonly HardwareAccessMonitor _monitor;

    public HardwareAccessMonitorTests()
    {
        _monitor = new HardwareAccessMonitor(_reader, _watcher, _cache);
        _monitor.HardwareAccessDetected += (_, e) => _events.Add(e);
    }

    // Kontrol listesi: "Mikrofon/kamera yeni kullanım olayı çıkıyor" + "uygulama adı ve donanım bilgisi var"
    [Fact]
    public void NewApp_AfterStart_RaisesEvent_WithAppNameAndDevice()
    {
        _monitor.Start(); // başlangıçta kayıt yok

        _reader.Entries.Add(TestData.InUse(CihazTuru.Mikrofon, @"C:\Tools\Spy.exe"));
        _watcher.RaiseChanged();

        HardwareAccessEventArgs e = Assert.Single(_events);
        Assert.Equal("Spy.exe", e.AppName);
        Assert.Equal(@"C:\Tools\Spy.exe", e.AppPath);
        Assert.False(e.IsPackagedApp);
        Assert.Equal(CihazTuru.Mikrofon, e.Device);
        Assert.Equal("Mikrofon", e.DeviceDisplayName);
        Assert.True(e.IsCurrentlyInUse);
    }

    // GOZ-34: kamera da mikrofonla aynı kuralla çalışır.
    [Fact]
    public void Camera_Event_HasCameraDisplayName()
    {
        _monitor.Start();

        _reader.Entries.Add(TestData.InUse(CihazTuru.Kamera));
        _watcher.RaiseChanged();

        HardwareAccessEventArgs e = Assert.Single(_events);
        Assert.Equal(CihazTuru.Kamera, e.Device);
        Assert.Equal("Kamera", e.DeviceDisplayName);
    }

    [Fact]
    public void StoreApp_Event_HasPackageName_AndNoPath()
    {
        _monitor.Start();

        _reader.Entries.Add(TestData.StoreInUse(CihazTuru.Kamera, "Microsoft.WindowsCamera_8wekyb3d8bbwe"));
        _watcher.RaiseChanged();

        HardwareAccessEventArgs e = Assert.Single(_events);
        Assert.Equal("Microsoft.WindowsCamera", e.AppName);
        Assert.Null(e.AppPath);
        Assert.True(e.IsPackagedApp);
    }

    // Kontrol listesi: "Aynı uygulama için tekrar tekrar olay çıkmıyor"
    [Fact]
    public void SameApp_ManyChanges_RaisesOnlyOnce()
    {
        _monitor.Start();
        _reader.Entries.Add(TestData.InUse(CihazTuru.Kamera));

        _watcher.RaiseChanged();
        _watcher.RaiseChanged();
        _watcher.RaiseChanged();

        Assert.Single(_events);
    }

    [Fact]
    public void SameApp_DifferentDevices_RaisesOncePerDevice()
    {
        _monitor.Start();
        _reader.Entries.Add(TestData.InUse(CihazTuru.Kamera, @"C:\Tools\Spy.exe"));
        _reader.Entries.Add(TestData.InUse(CihazTuru.Mikrofon, @"C:\Tools\Spy.exe"));

        _watcher.RaiseChanged();

        Assert.Equal(2, _events.Count);
    }

    // Kısa süreli kullanım (açıp hemen kapatma) kaçırılmamalı.
    [Fact]
    public void ShortUse_AlreadyFinishedBeforeCheck_StillRaises()
    {
        _monitor.Start();

        _reader.Entries.Add(TestData.Finished(CihazTuru.Kamera, @"C:\Tools\Blink.exe"));
        _watcher.RaiseChanged();

        HardwareAccessEventArgs e = Assert.Single(_events);
        Assert.False(e.IsCurrentlyInUse);
    }

    // Kontrol listesi: "Önbelleğe bakılarak filtreleniyor"
    [Fact]
    public void Start_OldAppsNotInUse_AreCachedSilently_AndNeverRaise()
    {
        _reader.Entries.Add(TestData.Finished(CihazTuru.Kamera, @"C:\Tools\Old.exe"));

        _monitor.Start();
        _watcher.RaiseChanged();

        Assert.Empty(_events);
        Assert.Equal(1, _monitor.KnownAppCount);
    }

    [Fact]
    public void Start_AppAlreadyInUse_RaisesOnce()
    {
        _reader.Entries.Add(TestData.InUse(CihazTuru.Mikrofon));

        _monitor.Start();

        Assert.Single(_events);
    }

    [Fact]
    public void AppAlreadyInCache_IsFilteredOut()
    {
        ErisimKaydi trusted = TestData.InUse(CihazTuru.Kamera, @"C:\Tools\Trusted.exe");
        _cache.TryAdd(trusted.GetCacheKey()); // daha önce görülmüş / güvenli bulunmuş gibi
        _monitor.Start();

        _reader.Entries.Add(trusted);
        _watcher.RaiseChanged();

        Assert.Empty(_events);
    }

    [Fact]
    public void NeverUsedEntries_AreIgnored()
    {
        _monitor.Start();

        _reader.Entries.Add(TestData.NeverUsed(CihazTuru.Kamera));
        _watcher.RaiseChanged();

        Assert.Empty(_events);
        Assert.Equal(0, _monitor.KnownAppCount);
    }

    // Kontrol listesi: "İzlemeyi başlatıp durdurabiliyor"
    [Fact]
    public void Start_And_Stop_ChangeIsRunning_AndControlWatcher()
    {
        Assert.False(_monitor.IsRunning);

        _monitor.Start();
        Assert.True(_monitor.IsRunning);
        Assert.True(_watcher.IsStarted);

        _monitor.Stop();
        Assert.False(_monitor.IsRunning);
        Assert.False(_watcher.IsStarted);
    }

    [Fact]
    public void Start_CalledTwice_StartsWatcherOnlyOnce()
    {
        _monitor.Start();
        _monitor.Start();

        Assert.Equal(1, _watcher.StartCount);
    }

    [Fact]
    public void AfterStop_NoMoreEvents()
    {
        _monitor.Start();
        _monitor.Stop();

        _reader.Entries.Add(TestData.InUse(CihazTuru.Kamera));
        _watcher.RaiseChanged();

        Assert.Empty(_events);
    }

    [Fact]
    public void Stop_WhenNotRunning_DoesNothing()
    {
        _monitor.Stop();

        Assert.Equal(0, _watcher.StopCount);
    }

    [Fact]
    public void WatcherError_IsForwardedAsErrorOccurred()
    {
        Exception? received = null;
        _monitor.ErrorOccurred += (_, ex) => received = ex;
        _monitor.Start();

        var error = new InvalidOperationException("deneme");
        _watcher.RaiseError(error);

        Assert.Same(error, received);
    }
}
