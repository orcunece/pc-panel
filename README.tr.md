# PC Panel

[English](README.md) | **Türkçe**

Windows masaüstü için bir panel: saat, hava durumu, işlemci, ekran kartı, güç, bellek, pil, ağlar ve diskler. Küçük bir maskot da
bilgisayarın nasıl olduğunu gösterir. Panel ekranın kenarında, pencerelerin arkasında durur.

![Panel ve ayarları](docs/panel.png)

- Kurulumdan sonra hemen çalışır, başka program gerekmez.
- **Güç** hangi parçanın ne kadar harcadığını gösterir: işlemci çekirdekleri, ekran kartı ve çipin kalanı. "Bugün" değeri panel
  çalıştığı sürece bunları toplar. Bu, bütün bilgisayarın tüketimi değildir: diskler, fanlar ve ekran harcadıkları gücü
  bildirmez.
- Dizüstünde **Pil** kalan süreyi ve bütün bilgisayarın watt değerini gösterir, azalınca uyarır.
- Dizüstünde iki ekran kartı varsa panel çalışanı gösterir: çoğu zaman işlemcinin içindekini, oyun kullandığı sürece harici kartı. İşi
  olmayan harici karta dokunmaz, böylece kart uyuyabilir. Donanım'da tek bir kart seçebilirsin.
- Dört tema var: Grafit, Alacakaranlık, Antrasit ve Gün ışığı. Renklerin anlamı var: sarı ve kırmızı aşılan bir sınırı, mavi ve
  yeşil indirme ile yüklemeyi gösterir.
- Uyarı neyin, ne kadar süredir sorunlu olduğunu ve en çok hangi programın kullandığını söyler. Grafik, sorunun başladığı andan itibaren renklenir.
- Bir disk yıprandığını veya arızalandığını bildirirse panel uyarır, o diski panelde gizlemiş olsan da. Bunun için sensör parçası gerekir (aşağıda).
- **Ayrıntılar** kartların yerinde açılır, panelin boyu değişmez. En üstte işlemcinin ve ekran kartının son bir saati vardır, böylece
  sen bakmazken bilgisayarın ne kadar ısındığını görürsün. Altında son yedi günün enerjisi ve PC Panel'in kendi kullanımı
  bulunur. Yeniden başlatınca panel yine kartlarla açılır.
- Bilgisayarı yormaz: paneli pencereler örterken, bilgisayar kilitliyken veya ekran kapalıyken hiçbir şey çizmez. Değerleri
  okumaya devam eder, bu yüzden grafiklerde boşluk olmaz.
- Panel yönetici izni olmadan çalışır. İzin yalnız kurulumda istenir.
- İngilizce ve Türkçe.

## Kurulum

64 bit Windows 11 ya da Windows 10 sürüm 1809 veya üstü (denenmedi) ve Intel veya AMD işlemci gerekir.

1. `PcPanel-Setup-….exe` dosyasını [en yeni sürümün sayfasından](https://github.com/orcunece/pc-panel/releases/latest) indir.
2. Doğru dosya olduğunu kontrol et, aşağıdaki "Doğru dosya mı?" bölümüne bak. Henüz imzası yok, bu yüzden Windows bunu senin yerine yapamaz.
3. Dosyayı başlat. Windows "Windows bilgisayarınızı korudu" ("Windows protected your PC") uyarısını gösterebilir: **Ek bilgi**'ye (More info), sonra
   **Yine de çalıştır**'a (Run anyway) bas. Ardından Windows yönetici izni ister.
4. PC Panel'in bilgisayarın sensörlerini okuyup okumayacağını seç (aşağıda) ve **Kur**'a bas.
5. İlk açılışta dili ve şehrini seç ya da hava durumu olmadan devam et.

Panel bundan sonra Windows ile birlikte başlar. Bunu ayarlardan kapatabilirsin.

**Doğru dosya mı?** Dosyayı yalnız yukarıdaki sayfadan indir. Orada her sürümün yanında dosyanın SHA-256 değeri yazar. PowerShell'de şu komut,
indirdiğin dosyanın değerini gösterir. İkisi farklıysa dosyayı başlatma:

```powershell
Get-FileHash "$HOME\Downloads\PcPanel-Setup-*.exe"
```

Bu, bozulmuş veya değiştirilmiş bir indirmeyi yakalar. Sayfanın kendisi başkasının eline geçerse işe yaramaz, ona karşı yalnız bir imza yardım eder.

**Akıllı Uygulama Denetimi (Smart App Control).** Windows 11'in bu parçası açıksa imzasız programları engelleyebilir ve "Yine de çalıştır" seçeneği sunmaz. O zaman PC Panel
şimdilik kurulamaz. Tek bir program için bunu kapatmanı önermeyiz. Yeri: Windows Güvenliği, **Uygulama ve tarayıcı denetimi** (Windows Security, App & browser control).

## Sensör parçası

Windows işlemcinin sıcaklığını ve fan hızını yalnız bir sürücüye verir. Kurulumdaki kutu bunun için iki şey
ekler:

- **PC Panel sensors**, küçük bir Windows servisi. Sensörleri yalnız panel çalışırken okur, sayıları bu bilgisayardaki panele
  gönderir ve komut almaz.
- [**PawnIO**](https://pawnio.eu), başka donanım programlarının da kullandığı imzalı bir sürücü. Kurulum onu
  [resmî sayfasından](https://github.com/namazso/PawnIO.Setup/releases) indirir ve dosyayı kontrol eder, ama yalnız bilgisayarında
  PawnIO yoksa. Kurulu bir PawnIO'ya hiç dokunmaz.

Bu parça olmadan geri kalan her şey çalışır. Onu istediğin zaman ekleyebilir veya kaldırabilirsin: panele sağ tıkla, **Ayarlar**,
**Donanım**. Parçayı kaldırınca PawnIO kalır, çünkü başka programlar kullanıyor olabilir. Onu Windows
Ayarları'nda Uygulamalar bölümünden kaldırabilirsin.

## Kendine göre ayarla

Panele veya Windows saatinin yanındaki simgesine sağ tıkla ve **Ayarlar**'ı seç.

| Sayfa | İlk yapılacaklar |
|---|---|
| Hava durumu | Beşe kadar şehir ekle |
| Donanım | Her seçimin yanında şu an okunan değer yazar. "Otomatik" yanlış işlemci sıcaklığını, fanı veya ağı gösteriyorsa başkasını seç. İki ekran kartın varsa hangisinin gösterileceğini seç |
| Donanım, Diskler | Sıcaklık kendiliğinden bulunur. USB diskte elle seçmen gerekebilir |
| Görünüm | Temayı, yazı boyutunu ve grafik türünü seç: ince çizgi veya dolu. "İnce ayar" içinde %50'ye kadar saydamlaşabilen arka plan ve tek tek renkler var |
| Uyarılar | Sarı ve kırmızı sınırlarını ve değer düzeldikten sonra uyarının ne kadar kalacağını ayarla. Disk sınırlarını değiştirmediğin sürece kendi sınırını bildiren NVMe diskte o geçerlidir |
| Bölümler | İstemediklerini kapat, kalanları sürükleyerek sırala. Bir bölüme tıklayınca kendi seçenekleri açılır: kartın boyu, tıklayınca ne açılacağı, işlemci ve ekran kartında ayrıca karttaki değerler ve sıraları |
| Genel | Dil, Windows ile başlatma, panelin ekranı ve kenarı, birimler: 12 veya 24 saat, °C veya °F, MB/sn veya Mbit/sn |
| Hakkında | Yeni sürüme bak, onu kur ve her sürümde neyin değiştiğini gör |

"Varsayılana dön" görünümü, bölümleri, uyarıları ve genel seçimleri ilk hâline getirir. Dilin, birimlerin, ekranın, şehirlerin, sensörlerin, ağların, disklerin ve tıklayınca açılanlar kalır.

Bilgisayarında olmayan değerler, örneğin eksik bir fan sensörü, kendiliğinden gösterilmez.

## Güncelleme

Yeni bir sürüm çıkınca panel bunu en altta söyler. Ona, sonra **Şimdi güncelle** düğmesine tıkla: panel yeni sürümü indirir, imzamızı
kontrol eder ve kurar. Windows bir kez `PcPanel.Sensors.exe` için izin ister. Panel kapanıp geri gelir, ayarların kalır.
Panel dosyada imzamızın olmadığını söylerse o sürümü elle de kurma.

0.14.6 ve öncesi bunu yapamaz: yeni kurulum dosyasını indirip başlat, eskisinin yerine geçer. 0.6.0 veya daha eski bir sürümden güncellersen eski görünümün ayarları `settings.json.before-0.7` olarak saklanır. `install.ps1` ile kurulmuş bir sürümün de yerine geçer.

## Kaldırma

Windows Ayarları, **Uygulamalar**, **PC Panel**, **Kaldır**. Bu, paneli ve sensör servisini kaldırır. Ayarların
`%LOCALAPPDATA%\PcPanel` klasöründe kalır; gerekmiyorsa o klasörü sil. PawnIO aynı listede ayrı bir satırdır.

## Bir sorun varsa

| Gördüğün | Dene |
|---|---|
| İşlemci sıcaklığı veya fan yok | Donanım: oradaki ilk satır neyin eksik olduğunu söyler, yanında düğmesi vardır |
| "PawnIO indirilemedi" | Bağlantıyı kontrol et ve Donanım'daki düğmeye yeniden bas |
| "Sensör servisi çalışmıyor" | Donanım'da **Onar**'a bas. Ayrıntılar `C:\Program Files\PC Panel\install.log` dosyasında ve Olay Görüntüleyicisi'nde: Windows Günlükleri, Uygulama, kaynak PcPanelSensors |
| Ekran kartında "Veri yok" yazıyor, gerisi çalışıyor | Ekran kartının sürücüsünü güncelle veya Donanım'da başka bir kart seç |
| "Güç" bölümü yok ya da "Ekran kartı gücü" yazıyor | Bu bilgisayar işlemcisinin gücünü Windows'a bildirmiyor. Sensör parçası çoğu bilgisayarda okuyabilir |
| VPN kopunca uyarı gelmiyor | Uyarılar: "VPN kopunca uyar" seçeneğini aç |
| İşlemci sıcaklığı yanlış | Donanım |
| Bir diskin sıcaklığı yok | Donanım, Diskler. Sanal ve bulut disklerinde sıcaklık olmaz |
| Ağın görünmüyor | Donanım, Ağlar |
| Başka bir şey var ve yardım istiyorsun | Ayarlar, Hakkında, "Tanı bilgisi" yanındaki **Kopyala**, sonra mesajına yapıştır. Sensörleri, kaynaklarını ve hataları listeler; bilgisayar adı, adres, şehir ve program adı içermez |
| Panel açılmıyor | `%LOCALAPPDATA%\PcPanel\panel.log` dosyasına bak |
| Bazı kartlar küçük ya da tahmin yok | Ekran hepsine yetecek kadar yüksek değil, bu yüzden kartlar kendiliğinden küçülür. Bölümler'de senin için en önemli kartı **Büyük** yap, başka biri yer açar |

## AIDA64 (isteğe bağlı)

[AIDA64](https://www.aida64.com) kullanıyorsan panel, başka kaynakta olmayan değerleri ondan alabilir, örneğin bellek
zamanlamalarını. AIDA64'te **File > Preferences > Hardware Monitoring > External Applications** sayfasını aç, **Enable writing sensor
values to Registry** seçeneğini işaretle ve **Select All**'a bas. **Time** seçili olmalı. AIDA64'ü artık kullanmıyorsan
Donanım'da kapat.

## Gizlilik

Her şey bilgisayarında kalır, şunlar dışında:

- Hava durumu: panel, şehirlerinin koordinatlarını ve şehir aramasına yazdığın metni [Open-Meteo](https://open-meteo.com) servisine
  gönderir. Hava durumu kapalıysa hiçbir şey gönderilmez. Hava durumuna tıklayınca aynı koordinatların tahmini tarayıcında
  [yr.no](https://www.yr.no) sitesinde açılır; bunu Bölümler'de değiştirebilirsin.
- Yeni sürüm: panel günde bir kez GitHub'daki en yeni sürümün sayfasını açar. Bilgisayarın hakkında bilgi göndermez. Bunu
  ilk açılışta ve ayarlarda Hakkında sayfasından kapatabilirsin. Yeni sürümün kendisi ancak **Şimdi güncelle** düğmesine tıklayınca GitHub'dan indirilir.
- PawnIO, sensör parçasını kurarken bilgisayarda yoksa bir kez GitHub'dan indirilir.

Kurulum programı da bunu **Gizlilik** bağlantısında gösterir.

Açtığın her sayfada olduğu gibi bu servisler de IP adresini görür. Open-Meteo, kayıtlarında koordinat bulunabileceğini ve kayıtların 90 gün sonra silindiğini
[yazıyor](https://open-meteo.com/en/terms). Bir program çökerse Windows'un kendisi Microsoft'a rapor gönderebilir; bunu Windows ayarlarında sen seçersin.

Ayarlar ve kayıt dosyası `%LOCALAPPDATA%\PcPanel` klasöründedir.

## Yardım ve lisans

- Bir şey çalışmıyorsa ya da bir fikrin varsa [issue](https://github.com/orcunece/pc-panel/issues) aç, Türkçe yazabilirsin. Yazdığını herkes görür.
- Güvenlik açığını lütfen [gizli olarak](SECURITY.md) bildir.
- PC Panel ücretsizdir ve [MIT lisansına](LICENSE) sahiptir. Garantisi yoktur. Başkalarına ait parçalar ve lisansları: [THIRD-PARTY.md](THIRD-PARTY.md).
- Hava durumu verisi: [Open-Meteo.com](https://open-meteo.com), CC BY 4.0; şehir araması [GeoNames](https://www.geonames.org) verisiyle, CC BY 4.0.

## Geliştiriciler için

Bu bölüm yalnız İngilizce: [For developers](README.md#for-developers).
