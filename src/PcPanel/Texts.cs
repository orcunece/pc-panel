namespace PcPanel;

/// <summary>Texts of the panel. English is the key; Turkish is looked up.</summary>
internal static class Texts
{
    private static string language = "en";

    public static string Language { get => language; set => PcPanel.Core.Format.PercentFirst = (language = value) == "tr"; }

    public static string T(string english) => Language == "tr" && Turkish.TryGetValue(english, out string? t) ? t : english;

    private static readonly Dictionary<string, string> Turkish = new()
    {
        ["Processor"] = "İşlemci", ["Graphics"] = "Ekran kartı", ["Memory"] = "Bellek", ["Video memory"] = "Ekran belleği", ["Network"] = "Ağ", ["Drives"] = "Diskler", ["Details"] = "Ayrıntılar",
        ["Weather"] = "Hava durumu", ["Clock and mascot"] = "Saat ve maskot", ["Board"] = "Anakart", ["Download"] = "İndirme", ["Upload"] = "Yükleme", ["Background"] = "Arka plan",
        ["Speed"] = "Hız", ["Chip"] = "Çip", ["Fan"] = "Fan", ["Humidity"] = "Nem", ["Wind"] = "Rüzgâr", ["Rain today"] = "Yağış", ["Today"] = "Bugün",
        ["Feels like {0}, sunset {1}"] = "Hissedilen {0}, gün batımı {1}", ["Feels like {0}"] = "Hissedilen {0}", ["Updated {0}"] = "Güncelleme {0}", ["Offline, {0}"] = "Bağlantı yok, {0}", ["Weather is not available"] = "Hava durumu alınamadı", ["Weather is not available, last try {0}"] = "Hava durumu alınamadı, son deneme {0}", ["Loading the weather"] = "Hava durumu alınıyor",
        ["up {0}"] = "{0} açık", ["{0}d {1}h {2}m"] = "{0}g {1}s {2}dk", ["{0}h {1}m"] = "{0}s {1}dk", ["Disconnected"] = "Bağlı değil", ["includes VPN"] = "VPN dahil", ["Peak"] = "En çok", ["Peak {0}"] = "En çok {0}", ["now"] = "şimdi", ["{0} s ago"] = "{0} sn önce",
        ["Sunny"] = "Güneşli", ["Clear"] = "Açık", ["Partly cloudy"] = "Parçalı bulutlu", ["Cloudy"] = "Bulutlu", ["Fog"] = "Sisli", ["Rain"] = "Yağmurlu", ["Snow"] = "Karlı", ["Thunderstorm"] = "Fırtınalı",
        ["Drive {0}"] = "{0} sürücüsü", ["Drive {0} is {1} full, {2} left"] = "{0} sürücüsü {1} dolu, {2} kaldı", ["{0} is {1} full"] = "{0} {1} dolu",
        ["{0} is disconnected"] = "{0} bağlı değil", ["No sensor data. Open AIDA64"] = "Sensör verisi yok. AIDA64'ü aç",
        ["Open Task Manager"] = "Görev Yöneticisi'ni aç", ["Open the graphics software"] = "Ekran kartı yazılımını aç", ["Open AIDA64"] = "AIDA64'ü aç", ["Open Network and Sharing Center"] = "Ağ ve Paylaşım Merkezi'ni aç", ["Open the detailed forecast"] = "Ayrıntılı tahmini aç", ["{0}, open in Explorer"] = "{0}, Explorer'da aç",
        ["Settings"] = "Ayarlar", ["Update the weather"] = "Hava durumunu güncelle", ["Hide the panel"] = "Paneli gizle", ["Show or hide"] = "Göster veya gizle", ["Exit"] = "Çıkış",
        ["Board sensor"] = "Kart sensörü", ["Multiplier"] = "Çarpan", ["Core voltage"] = "Çekirdek voltajı", ["Power"] = "Güç", ["Shared memory"] = "Paylaşılan bellek", ["Free memory"] = "Boş bellek", ["Virtual memory"] = "Sanal bellek", ["Type"] = "Tür", ["DRAM:FSB ratio"] = "DRAM:FSB oranı", ["Timings"] = "Zamanlamalar",
        ["Link speed"] = "Bağlantı hızı", ["External IP"] = "Dış IP", ["Second drive sensor"] = "İkinci disk sensörü", ["{0}, sensor 2"] = "{0}, 2. sensör", ["Activity"] = "Etkinlik", ["Hot spot"] = "En sıcak nokta", ["Motherboard"] = "Anakart",
        ["PC Panel settings"] = "PC Panel ayarları", ["Changes apply right away"] = "Değişiklikler hemen uygulanır", ["Undo theme change"] = "Temayı geri al", ["Undo reset"] = "Sıfırlamayı geri al", ["Reset to defaults"] = "Varsayılana dön", ["Close"] = "Kapat", ["Version {0}"] = "Sürüm {0}",
        ["Appearance"] = "Görünüm", ["Show and hide"] = "Göster ve gizle", ["Warnings"] = "Uyarılar", ["General"] = "Genel", ["Theme"] = "Tema", ["Colors"] = "Renkler", ["Font size"] = "Yazı boyutu", ["Graph height"] = "Grafik yüksekliği", ["Panel width"] = "Panel genişliği", ["Spacing"] = "Boşluk", ["Background opacity"] = "Arka plan opaklığı", ["Corner rounding"] = "Köşe yuvarlaklığı",
        ["Font"] = "Yazı tipi", ["Graph style"] = "Grafik türü", ["Show section icons"] = "Bölüm ikonlarını göster",
        ["Choose what the panel shows. Drag the dotted handle to change the order, or focus it and press Alt with an arrow key."] = "Panelde ne görüneceğini seç. Sırayı değiştirmek için noktalı tutamacı sürükle ya da seçip Alt ve ok tuşuna bas.",
        ["{0} of {1} shown"] = "{1} satırdan {0} görünüyor", ["Hidden"] = "Gizli", ["Graph"] = "Grafik", ["Graphs"] = "Grafikler", ["Chip power"] = "Çip gücü", ["Top programs"] = "En çok kullanan programlar", ["SoC temperature"] = "SoC sıcaklığı", ["Address"] = "Adres", ["Free space"] = "Boş alan", ["Temperatures"] = "Sıcaklıklar",
        ["Clock"] = "Saat", ["Date"] = "Tarih", ["Uptime"] = "Açık kalma süresi", ["Mascot"] = "Maskot", ["Feels like, sunset"] = "Hissedilen, gün batımı", ["Humidity and wind"] = "Nem ve rüzgâr", ["Forecast"] = "Tahmin", ["Number of programs"] = "Program sayısı", ["{0} (only while connected)"] = "{0} (yalnızca bağlıyken)",
        ["3 days"] = "3 gün", ["5 days"] = "5 gün", ["Cities"] = "Şehirler", ["Up to five. The first one opens by default; the short name goes on its tab."] = "En fazla beş. İlk şehir açılışta görünür, kısa ad sekmede yazar.", ["Remove"] = "Kaldır", ["Add a city"] = "Şehir ekle", ["Search"] = "Ara", ["No city found"] = "Şehir bulunamadı", ["The search did not work. Check the connection."] = "Arama yapılamadı. Bağlantıyı kontrol et.",
        ["A value turns yellow at the first limit and red at the second. A temperature must stay over the limit for 5 seconds, so short peaks do not flicker."] = "Değer ilk sınırda sarı, ikincide kırmızı olur. Sıcaklık 5 saniye sınırın üstünde kalmalı, kısa sıçramalar uyarı vermez.",
        ["Temperature"] = "Sıcaklık", ["Space in use"] = "Doluluk", ["{0}, yellow"] = "{0}, sarı", ["{0}, red"] = "{0}, kırmızı", ["Memory and video"] = "Bellek ve ekran belleği", ["Warn in the panel when the VPN disconnects"] = "VPN kopunca panelde uyar",
        ["Screen edge"] = "Ekran kenarı", ["Right"] = "Sağ", ["Left"] = "Sol", ["Layer"] = "Katman", ["Behind windows"] = "Pencerelerin arkasında", ["Always on top"] = "Hep üstte", ["When too tall"] = "Sığmazsa", ["Shorten"] = "Kısalt", ["Scroll"] = "Kaydır", ["Refresh every"] = "Yenileme", ["Language"] = "Dil",
        ["Clicking a value opens its app or folder"] = "Değere tıklayınca ilgili uygulama veya klasör açılsın", ["Remember font size and width for each display (monitor, TV)"] = "Yazı boyutu ve genişliği her ekran için ayrı hatırla (monitör, TV)", ["Start with Windows"] = "Windows ile başlat", ["Lock the position"] = "Konumu kilitle", ["Unlocked: drag the clock up or down to move the panel."] = "Kilit açıkken: paneli taşımak için saati yukarı veya aşağı sürükle.",
        ["Drive"] = "Disk", ["Sensors"] = "Sensörler", ["Graphics card"] = "Ekran kartı", ["Second temperature"] = "İkinci sıcaklık", ["Networks"] = "Ağlar", ["Adapter"] = "Bağdaştırıcı", ["Main network"] = "Ana ağ", ["Automatic: {0}"] = "Otomatik: {0}", ["{0} (not found)"] = "{0} (bulunamadı)", ["Temperature from"] = "Sıcaklık kaynağı", ["Automatic"] = "Otomatik", ["Cloud"] = "Bulut", ["No temperature"] = "Sıcaklık yok",
        ["Cores"] = "Çekirdek", ["Rest"] = "Kalan", ["Today {0} kWh"] = "Bugün {0} kWh", ["Energy today"] = "Bugünkü tüketim",
        ["Processor and graphics, measured for {0} h {1} m. Not the whole PC."] = "İşlemci ve ekran kartı, {0} s {1} dk ölçüldü. Bütün PC değil.",
        ["Use AIDA64 for missing values when it is running"] = "Eksik değerleri açıkken AIDA64'ten al",
        ["Processor temperature, fan and disks"] = "İşlemci sıcaklığı, fan ve diskler", ["The sensor service runs, PawnIO {0}"] = "Sensör servisi çalışıyor, PawnIO {0}",
        ["From AIDA64. The sensor service of PC Panel is not installed."] = "AIDA64'ten geliyor. PC Panel'in sensör servisi kurulu değil.",
        ["The sensor service runs, but the driver PawnIO is missing: only disks have a temperature."] = "Sensör servisi çalışıyor ama PawnIO sürücüsü yok: yalnız disklerin sıcaklığı var.",
        ["The sensor service gives no values. \"Repair\" sets it up again."] = "Sensör servisinden değer gelmiyor. \"Onar\" servisi yeniden kurar.",
        ["Not installed. Windows gives these values only to a driver. Installing asks for administrator rights and downloads PawnIO when it is missing."] = "Kurulu değil. Windows bu değerleri yalnız bir sürücüye verir. Kurulum yönetici izni ister ve PawnIO yoksa onu indirir.",
        ["Install"] = "Kur", ["Repair"] = "Onar", ["Install PawnIO"] = "PawnIO'yu kur", ["Installing. This can take a minute ..."] = "Kuruluyor. Bir dakika sürebilir ...", ["Removing ..."] = "Kaldırılıyor ...",
        ["Restart Windows to finish the driver."] = "Sürücünün tamamlanması için Windows'u yeniden başlat.", ["PawnIO could not be downloaded. Check the connection and try again."] = "PawnIO indirilemedi. Bağlantıyı kontrol edip yeniden dene.",
        ["PawnIO was not installed (code {0}). See install.log in the folder of the program."] = "PawnIO kurulamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["The sensor service was not installed (code {0}). See install.log in the folder of the program."] = "Sensör servisi kurulamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["The sensor service was not removed (code {0}). See install.log in the folder of the program."] = "Sensör servisi kaldırılamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["Welcome to PC Panel"] = "PC Panel'e hoş geldin", ["Two choices, then the panel is ready. Everything can be changed later in the settings."] = "İki seçimden sonra panel hazır. Hepsi daha sonra ayarlardan değiştirilebilir.",
        ["City for the weather"] = "Hava durumu için şehir", ["Search for your city and choose it, or go on without weather."] = "Şehrini arayıp seç ya da hava durumu olmadan devam et.", ["Choose another city"] = "Başka şehir seç", ["Without weather"] = "Hava durumu olmadan", ["Show the panel"] = "Paneli göster",
        ["Get version {0}"] = "{0} sürümünü al", ["Tell me when there is a new version"] = "Yeni sürüm çıkınca haber ver",
        ["No sensor data. The sensor service does not run"] = "Sensör verisi yok. Sensör servisi çalışmıyor",
        ["free"] = "boş", ["{0} / {1} GB"] = "{0} / {1} GB", ["{0} GB in use"] = "{0} GB kullanılıyor", ["{0} active"] = "{0} etkin", ["Spot"] = "Nokta", ["Seconds"] = "Saniye",
        [" km/h"] = " km/sa", ["MB/s"] = "MB/sn", ["Feels like {0}, set {1}"] = "Hissedilen {0}, batım {1}",
        ["{0} {1}, {2}° above the limit"] = "{0} {1}, sınırın {2}° üstünde", ["{0} {1}, at the limit"] = "{0} {1}, sınırda", ["{0} {1}, {2}° below the limit"] = "{0} {1}, sınırın {2}° altında", ["+{0} more"] = "+{0} konu", ["Using most:"] = "En çok kullanan:",
        ["For {0} seconds."] = "{0} saniyedir.", ["For {0} min."] = "{0} dakikadır.", ["For {0} h."] = "{0} saattir.", ["For {0} h {1} min."] = "{0} saat {1} dakikadır.",
        ["VPN address"] = "VPN adresi", ["Back to the panel"] = "Panele dön", ["New version {0}"] = "Yeni sürüm {0}", ["Open the settings"] = "Ayarları aç",
        ["Thin line"] = "İnce çizgi", ["Solid"] = "Dolu", ["Graph line"] = "Grafik çizgisi",
        ["Weather data: Open-Meteo.com (CC BY 4.0)"] = "Hava durumu verisi: Open-Meteo.com (CC BY 4.0)",
    };
}
