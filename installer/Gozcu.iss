; GOZ-25: Gözcü kurulum betiği (Inno Setup 6)
; Derleme: installer\build-installer.ps1 (önce self-contained yayın, sonra imzalama, sonra bu betik)

#define AppName      "Gözcü"
#define AppVersion   "1.0.0"
#define AppPublisher "NDM Software"
#define AppExe       "Gozcu.App.exe"
#define PublishDir   "publish"

[Setup]
; AppId değişmemeli: güncelleme ve kaldırma bu kimlikle eşleşir.
AppId={{6103DADA-8CB2-4241-8C85-1A77EE225FEE}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\Gozcu
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\Gozcu\Gozcu.App\Assets\gozcu.ico
OutputDir=output
OutputBaseFilename=Gozcu-Kurulum-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Program Files'a kurulur (yönetici izni). Kullanıcı klasörüne (AppData) kurmuyoruz:
; Gözcü'nün kendi kuralı AppData'dan çalışan programa puan veriyor.
PrivilegesRequired=admin
; Açılış kaydı (HKCU) bilerek kullanılıyor (GOZ-10). Kurulumu onaylayan kullanıcı kendi hesabında çalıştığı için kayıt doğru yere yazılır.
UsedUserAreasWarning=no
; Gözcü açıksa kurulum/kaldırma kapatmayı ister (App.xaml.cs'teki tek örnek kilidi).
AppMutex=Local\Gozcu.App.SingleInstance
CloseApplications=yes
MinVersion=10.0.17763

#ifdef SIGN
; build-installer.ps1 imzalama komutunu /Ssigntool=... ile verir.
SignTool=signtool
SignedUninstaller=yes
#endif

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "Masaüstü kısayolu oluştur"; GroupDescription: "Kısayollar:"
; GOZ-10 ile aynı kayıt: HKCU\...\Run, değer adı "Gozcu", parametre -tray
Name: "autostart"; Description: "Windows ile başlat (arka planda izleme)"; GroupDescription: "Başlangıç:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{#AppName} Kaldır"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Gozcu"; ValueData: """{app}\{#AppExe}"" -tray"; Tasks: autostart

[Run]
; Yönetici olarak değil, kurulumu başlatan kullanıcı olarak açılsın.
Filename: "{app}\{#AppExe}"; Description: "Gözcü'yü şimdi başlat"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
; GOZ-18'in zamanlanmış görevi kaldırılır (yoksa hata vermez).
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""Gozcu Zamanlanmis Tarama"" /F"; Flags: runhidden; RunOnceId: "DeleteScheduledScan"

[Code]
// Açılış kaydını, kurulum yazmamış olsa bile (kullanıcı Ayarlar'dan açtıysa) kaldırırken sil.
// Kullanıcı verileri (%LocalAppData%\Gozcu: veritabanı, karantina, log) bilerek silinmez:
// karantinadaki dosyalar kaybolmasın.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Gozcu');
end;
