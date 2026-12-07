# Device Pulse

Windows için canlı PnP / USB izleyici. Aygıt Yöneticisi listesini yeniler; Device Pulse **ne takıldı** ve **ne çıkarıldı** sorusunu net cevaplar.

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/platform-Windows-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/license-MIT-green)

## Neden?

Windows Aygıt Yöneticisi’nde bir hub veya cihaz taktığınızda liste değişir ama farkı görmek zordur. Özellikle USB hub üzerinden gelen **asıl port / çocuk cihaz** kaybolup kaybolmadığı belli olmaz.

Device Pulse:

- her değişiklikte önceki envanterle **diff** alır
- olayı **TAKILDI / ÇIKARILDI** olarak zaman damgasıyla yazar
- istediğiniz cihazı **İzle** listesine alıp yeniden gir-çık yaptığınızda vurgular

## Özellikler

- **Canlı olay günlüğü** — yeşil takıldı, turuncu çıkarıldı
- **Donanım envanteri** — PnP sınıfına göre accordion kategoriler
- **İzle / İzlemeyi bırak** — sağ tık menüsü (olay + cihaz listesi)
- **İzlenen chip’ler** — alt barda online/offline durumu, tek tıkla bırakma
- **Orta paneli gizle** — olay günlüğü ve ayrıntı paneli alanı paylaşır
- **Tümünü aç / Tümünü kapat** — accordion toplu kontrol
- **Çift dinleyici** — `WM_DEVICECHANGE` + WMI `Win32_DeviceChangeEvent`
- **VID/PID** ve Device ID ayrıntıları

## Ekran düzeni

| Sol | Orta | Sağ |
| --- | --- | --- |
| Canlı olay günlüğü | Donanım listesi (accordion) | Seçili olay / cihaz ayrıntısı |

Alt şerit: izlediğiniz cihazlar chip olarak durur.

## Gereksinimler

- Windows 10 / 11
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (geliştirme / `dotnet run` için)
- Yayınlanmış `DevicePulse.exe` ile çalıştırmak için .NET 9 Desktop Runtime yeterli

## Kurulum ve çalıştırma

```powershell
git clone https://github.com/sefatunckanat/device-pulse.git
cd device-pulse
dotnet restore
dotnet run -c Release
```

Release çıktısı:

```text
bin\Release\net9.0-windows\DevicePulse.exe
```

Masaüstü kısayolu isterseniz bu exe’ye kısayol oluşturmanız yeterli.

## Tipik kullanım

1. Uygulamayı açın, mevcut PnP envanteri taransın.
2. USB hub / cihaz takıp çıkarın — solda olaylar aksın.
3. Asıl takip etmek istediğiniz satıra **sağ tık → İzle**.
4. Cihazı tekrar söküp takın — olay **★ İZLENEN** olarak vurgulanır.
5. İzlemeyi chip üzerinden **×** ile veya sağ tık **İzlemeyi bırak** ile kaldırın.

## Mimari (kısa)

```text
DevicePulse/
├── Models/          # DeviceInfo, olay kayıtları, izlenen hedefler
├── Services/        # WMI enumerator, monitör, WM_DEVICECHANGE, eşleştirme
├── ViewModels/      # MVVM (CommunityToolkit.Mvvm)
├── Converters/      # WPF value converters
├── MainWindow.xaml  # Arayüz
└── App.xaml
```

- **DeviceEnumerator** — `Win32_PnPEntity` snapshot
- **DeviceMonitorService** — cihaz değişiminde debounce + diff
- **NativeDeviceListener** — pencere mesajı `WM_DEVICECHANGE`
- **DeviceWatchMatcher** — Device ID / VID-PID / port kuyruğu ile yeniden eşleşme

## Geliştirme

```powershell
dotnet build -c Release
dotnet run -c Debug
```

Bağımlılıklar:

- `CommunityToolkit.Mvvm`
- `System.Management`

## Lisans

[MIT](LICENSE)
