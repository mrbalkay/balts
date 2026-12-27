# Yüzer Ada ve Widget'lar Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows 10/11 için üst ortada duran bir yüzer ada ve dört masaüstü widget'ı içeren tek `.exe`.

**Architecture:** Karar veren her şey (öncelik, zamanlayıcı, yerleşim, ayarlar, hava ayrıştırma) platformdan bağımsız `YuzerAda.Core` içinde ve testli. `YuzerAda.App` (WPF) yalnızca Windows'tan veri okur ve Core'un sonucunu çizer.

**Tech Stack:** .NET 10, C#, WPF, xUnit, H.NotifyIcon.Wpf 2.4.1, NAudio.Wasapi 2.4.0, Open-Meteo (anahtarsız).

**Spec:** `docs/superpowers/specs/2026-12-27-yuzer-ada-widget-design.md`

## Global Constraints

- Core ve testler `net10.0`; App `net10.0-windows10.0.19041.0`, `UseWPF`, `EnableWindowsTargeting=true` (Linux'ta derlenir).
- Tüm projelerde `Nullable` ve `TreatWarningsAsErrors` açık.
- Arayüz metinleri Türkçe; tarih/sayı biçimi `tr-TR`.
- Tek ağ trafiği Open-Meteo'ya (`api.open-meteo.com`, `geocoding-api.open-meteo.com`).
- Veri yeri: `%LocalAppData%\YuzerAda\settings.json`.
- Ada odağı asla almaz (`WS_EX_NOACTIVATE`), görev çubuğunda ve Alt+Tab'da görünmez (`WS_EX_TOOLWINDOW`).
- Test komutu: `dotnet test tests/YuzerAda.Core.Tests`. Derleme: `dotnet build YuzerAda.slnx`.

## Review Focus

1. Monitör çıkarılınca widget ekran dışında kalır: görünür alana geri taşınmalı (Task 3).
2. `settings.json` yarım yazılmış veya bozuk: uygulama varsayılanla açılmalı, bozuk dosya `.bak` olarak saklanmalı (Task 2).
3. Hava servisi kapalı, kota dolu veya internet yok: son değer ve saati kalmalı, çökmemeli (Task 4).
4. Bilgisayar uykudan dönünce zamanlayıcı: süre geçmişse hemen bitmeli, kaldığı yerden saymamalı (Task 1).
5. Çok uzun veya boş şarkı adı: hap taşmamalı; ad boşsa müzik yok sayılmalı (Task 1, kırpma Task 5).

## Dosya Yapısı

```
YuzerAda.slnx, Directory.Build.props, .gitignore, README.md
src/YuzerAda.Core/   Island/{IslandState,CountdownTimer}.cs  Settings/{AppSettings,SettingsStore}.cs
                     Layout/WidgetLayout.cs  Weather/{WeatherClient,WeatherCodes}.cs
src/YuzerAda.App/    App.xaml(.cs)  Island/IslandWindow.xaml(.cs)  Tray/TrayMenu.cs
                     Widgets/{WidgetWindow,ClockWidget,SystemWidget,WeatherWidget,NotesWidget}
                     Services/{MediaService,VolumeService,PowerService,FullscreenService,
                               SystemStatsService,StartupService,MonitorService}.cs
                     Interop/NativeMethods.cs  Themes/{Light,Dark}.xaml
tests/YuzerAda.Core.Tests/
.github/workflows/build.yml
```

---

### Task 1: Ada durumu ve zamanlayıcı

**Files:** Create çözüm dosyaları, `Core/Island/IslandState.cs`, `Core/Island/CountdownTimer.cs`; Test `IslandStateTests.cs`, `CountdownTimerTests.cs`

**Interfaces — Produces:**
```csharp
enum IslandMode { Clock, Media, Timer, Alert }
record MediaInfo(string Title, string Artist, bool IsPlaying);
record IslandAlert(string Icon, string Text, double? Level);          // Level 0..1
class CountdownTimer(TimeProvider time) {
  void Start(TimeSpan duration); void Pause(); void Resume(); void Cancel();
  bool IsActive; bool IsPaused; TimeSpan Remaining;
  bool TryConsumeFinished();                                            // bitişte bir kez true
}
class IslandState(TimeProvider time, CountdownTimer timer) {
  MediaInfo? Media { get; set; }
  void ShowAlert(IslandAlert alert);                                    // 2,5 sn sürer
  IslandAlert? CurrentAlert; IslandMode Mode;
}
```
Öncelik: `Alert > Timer (aktif) > Media (çalıyor ve başlık dolu) > Clock`. Zamanlayıcı duvar saatine göre bitiş anını saklar.

- [ ] **Step 1:** Çözümü ve üç projeyi kur. App bu adımda boş bir WPF penceresidir. `dotnet build` hatasız bitmeli.
- [ ] **Step 2:** Başarısız testleri yaz (`FakeTimeProvider`, paket `Microsoft.Extensions.TimeProvider.Testing`):
```csharp
Idle_ShowsClock                    // Mode == Clock
PlayingMedia_ShowsMedia            // Mode == Media
PausedMedia_ShowsClock
BlankTitle_IsIgnored               // Title "  " => Clock
ActiveTimer_WinsOverMedia
Alert_ExpiresAfter2500ms_ThenReturnsToPrevious
NewAlert_ReplacesOldAndRestartsWindow
Timer_AfterSleepPastEnd_FinishesOnce   // Start(5dk); Advance(8saat): Remaining == 0, TryConsume true, sonra false
Timer_PauseKeepsRemaining          // 5dk, 1dk geçer, Pause, 1saat geçer: Remaining == 4dk
Timer_NonPositiveDuration_Throws   // ArgumentOutOfRangeException
```
- [ ] **Step 3:** Çalıştır, derleme hatasıyla kaldığını gör.
- [ ] **Step 4:** Yukarıdaki imzaları uygula; testler geçmeli.
- [ ] **Step 5:** Commit `feat: add island state and timer`

### Task 2: Ayarlar

**Files:** Create `Core/Settings/AppSettings.cs`, `SettingsStore.cs`; Test `SettingsStoreTests.cs`

**Interfaces — Produces:**
```csharp
enum WidgetKind { Clock, System, Weather, Notes }
enum AppTheme { Dark, Light }
class WidgetSettings { WidgetKind Kind; bool Visible; double X, Y; }
class AppSettings {
  AppTheme Theme = Dark; double Opacity = 0.9; bool WidgetsLocked; string? MonitorId;
  string Notes = ""; string? City; double? Latitude, Longitude; List<WidgetSettings> Widgets; }
class SettingsStore(string path) { AppSettings Load(); void Save(AppSettings s); }
```
Varsayılan: dört tür de listede, yalnızca Clock görünür. `Save` önce `.tmp` yazar, sonra taşır. "Windows ile başlat" burada tutulmaz; tek kaynak kayıt defteridir.

- [ ] **Step 1:** Başarısız testler:
```csharp
Load_MissingFile_ReturnsDefaults
SaveThenLoad_RoundTrips            // Türkçe karakterli not dahil: "çğıöşü İ"
Load_CorruptJson_ReturnsDefaultsAndKeepsBak  // path + ".bak" özgün içerikle durur
Load_OpacityOutOfRange_IsClamped   // 0.3..1.0
Load_MissingWidgetKind_IsAdded
Save_CreatesDirectory
```
- [ ] **Step 2:** Kaldıklarını gör. **Step 3:** Uygula (`System.Text.Json`, enum'lar metin). **Step 4:** Geçtiklerini gör.
- [ ] **Step 5:** Commit `feat: add settings store`

### Task 3: Widget yerleşimi

**Files:** Create `Core/Layout/WidgetLayout.cs`; Test `WidgetLayoutTests.cs`

**Interfaces — Produces:**
```csharp
record struct Box(double X, double Y, double Width, double Height);
static class WidgetLayout {
  static Box Snap(Box widget, IReadOnlyList<Box> workAreas, IReadOnlyList<Box> others, double threshold = 12);
  static Box EnsureVisible(Box widget, IReadOnlyList<Box> workAreas); }
```
`Snap` ekran kenarlarına 12 birim boşlukla, diğer widget'lara aynı kenar hizasıyla veya 12 boşlukla oturtur; eksenler bağımsızdır, en yakın aday kazanır. `EnsureVisible` tamamen görünmeyen widget'ı en yakın çalışma alanının içine taşır.

- [ ] **Step 1:** Başarısız testler (alan 0,0,1920,1040; widget 200x100):
```csharp
Snap_NearLeftEdge_LandsAt12        // X 20 => 12
Snap_FarFromEdges_Unchanged        // 500,500
Snap_AlignsToNeighbourTop          // komşu Y 300, widget Y 306 => 300
EnsureVisible_MonitorRemoved_MovesInside   // X 2500 => 1720
EnsureVisible_NegativeMonitor_IsKept       // alan -1920; X -1500 değişmez
EnsureVisible_LargerThanArea_PinsTopLeft
```
- [ ] **Step 2:** Kaldıklarını gör. **Step 3:** Uygula. **Step 4:** Geçtiklerini gör.
- [ ] **Step 5:** Commit `feat: add widget layout`

### Task 4: Hava durumu istemcisi

**Files:** Create `Core/Weather/WeatherClient.cs`, `WeatherCodes.cs`; Test `WeatherClientTests.cs`

**Interfaces — Produces:**
```csharp
record WeatherReport(double TemperatureC, double HighC, double LowC, string Description, string Icon, DateTimeOffset FetchedAt);
record Place(string Name, double Latitude, double Longitude);
class WeatherClient(HttpClient http, TimeProvider time) {
  WeatherReport? Last { get; }
  Task<bool> RefreshAsync(double lat, double lon, CancellationToken ct = default);  // hata: false, Last korunur
  Task<IReadOnlyList<Place>> SearchAsync(string city, CancellationToken ct = default); } // hata: boş liste
static class WeatherCodes { static (string Text, string Icon) Describe(int wmoCode); }
```
İstek: `current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1`. Arama: `name=…&count=5&language=tr`. Koordinatlar `InvariantCulture`.

- [ ] **Step 1:** Başarısız testler (sahte `HttpMessageHandler`):
```csharp
Refresh_ParsesReport
Refresh_UsesDotDecimals_UnderTrCulture     // URL "latitude=41.01" içerir
Refresh_ServerError_KeepsLast              // 500, 429, HttpRequestException, zaman aşımı, bozuk JSON
Search_EscapesTurkishCity                  // "Şanlıurfa"
Search_NoResults_ReturnsEmpty              // yanıtta "results" alanı yok
Describe_KnownAndUnknown                   // 0 "Açık", 61 "Hafif yağmur", 95 "Gök gürültülü fırtına", 999 "Bilinmiyor"
```
- [ ] **Step 2:** Kaldıklarını gör. **Step 3:** Uygula. **Step 4:** Geçtiklerini gör.
- [ ] **Step 5:** Commit `feat: add weather client`

### Task 5: Ada penceresi ve Windows servisleri

**Files:** Create `App/Interop/NativeMethods.cs`, `App/Services/{Media,Volume,Power,Fullscreen,Monitor}Service.cs`, `App/Island/IslandWindow.xaml(.cs)`; Modify `App.xaml.cs`

**Interfaces**
- Consumes: Task 1 `IslandState`, `CountdownTimer`; Task 2 `AppSettings`.
- Produces:
```csharp
class MediaService    { event Action<MediaInfo?> Changed; Task StartAsync(); Task PlayPauseAsync(); Task NextAsync(); Task PreviousAsync(); }
class VolumeService   { event Action<double, bool> Changed; }            // seviye, sessiz; NAudio
class PowerService    { event Action<IslandAlert> Alert; }               // şarj takıldı/çıktı, %20 ve %10 bir kez
class FullscreenService { bool IsBusy(string monitorId); }               // SHQueryUserNotificationState + ön pencere sınırları
class MonitorService  { IReadOnlyList<MonitorInfo> All(); MonitorInfo Resolve(string? id); event Action Changed; }
record MonitorInfo(string Id, string Name, Box Bounds, Box WorkArea);    // DIP
```
Ölçüler: dar 180x36, geniş 380x150, üstten 8, tam yuvarlak uç (geniş hâlde 28), siyah `#000`. Açılma 250 ms `CubicEase`. Uzun başlık `CharacterEllipsis`. Güncelleme 1 sn; geniş veya uyarıdayken 200 ms. Bilinmeyen monitör birincile düşer.

- [ ] **Step 1:** Servisleri uygula. Olaylar UI iş parçacığına taşınır; servis başlatılamazsa (ses aygıtı yok gibi) o özellik sessizce kapalı kalır.
- [ ] **Step 2:** `IslandWindow`: dört dar görünüm; geniş hâlde müzik düğmeleri ile 5/15/25 dk, duraklat, iptal düğmeleri. Zamanlayıcı bitince "Süre doldu" uyarısı ve sistem sesi.
- [ ] **Step 3:** Meşgul durumda gizle; per-monitor V2 DPI için `app.manifest` ekle.
- [ ] **Step 4:** `dotnet build YuzerAda.slnx`: 0 hata, 0 uyarı.
- [ ] **Step 5:** Commit `feat: add island window`

### Task 6: Widget'lar

**Files:** Create `App/Widgets/*`, `App/Services/SystemStatsService.cs`, `App/Themes/{Light,Dark}.xaml`

**Interfaces**
- Consumes: `WidgetLayout`, `WeatherClient`, `AppSettings`, `MonitorService`.
- Produces:
```csharp
class WidgetWindow : Window { WidgetWindow(WidgetKind kind, UserControl content, AppSettings s, Action save, MonitorService m); }
class WidgetManager { void Apply(); void SetVisible(WidgetKind k, bool on); }   // ayarlara göre açar/kapatır
record SystemStats(double Cpu, double Ram, double Disk, double DownBytesPerSec, double UpBytesPerSec);
class SystemStatsService { SystemStats Read(); }   // GetSystemTimes, GlobalMemoryStatusEx, DriveInfo, NetworkInterface
```
Widget'lar masaüstü katmanındadır (`HWND_BOTTOM`), köşe 16. Yenileme: saat 1 sn, sistem 2 sn, hava 30 dk. Not, yazma durduktan 500 ms sonra ve kapanışta kaydedilir.

- [ ] **Step 1:** `WidgetWindow`: sürükle, bırakınca `Snap`, kaydet. Kilitliyken sürüklenmez. `MonitorService.Changed` gelince `EnsureVisible`.
- [ ] **Step 2:** Dört içerik. Hava: şehir yoksa arama kutusu; veri eskiyse "Son güncelleme SS:dd".
- [ ] **Step 3:** Temalar `DynamicResource` ile, yeniden başlatmadan değişir.
- [ ] **Step 4:** Derle: 0 hata, 0 uyarı.
- [ ] **Step 5:** Commit `feat: add desktop widgets`

### Task 7: Tepsi, başlangıç ve dağıtım

**Files:** Create `App/Tray/TrayMenu.cs`, `App/Services/StartupService.cs`, `.github/workflows/build.yml`, `README.md`; Modify `App.xaml.cs`

**Interfaces**
- Consumes: `WidgetManager`, `SettingsStore`, `MonitorService`.
- Produces: `class StartupService { bool IsEnabled { get; set; } }` (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, değer `YuzerAda`, tırnaklı yol).

- [ ] **Step 1:** Menü: Widget'lar (dört onay), Widget'ları kilitle, Tema (Koyu/Açık), Saydamlık (%60/%75/%90/%100), Monitör, Windows ile başlat, Çıkış.
- [ ] **Step 2:** Tek örnek (`Mutex`); beklenmeyen hatalar `%LocalAppData%\YuzerAda\error.log` dosyasına.
- [ ] **Step 3:** `build.yml` (`windows-latest`): test, `dotnet publish src/YuzerAda.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`, uygulamayı 10 sn açıp çökmediğini doğrula, `.exe` dosyasını artifact olarak yükle.
- [ ] **Step 4:** README: kurulum, kullanım ve Windows'ta elle denetim listesi (müzik, ses, pil, tam ekran, ikinci monitör, %150 ölçek, uyku, kilit, yeniden başlatma, boştayken CPU).
- [ ] **Step 5:** Testler ve publish geçmeli; tek `.exe` oluşmalı.
- [ ] **Step 6:** Commit `feat: add tray, startup and packaging`
