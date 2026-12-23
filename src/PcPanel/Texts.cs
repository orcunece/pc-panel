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
        ["Weather"] = "Hava durumu", ["Clock and mascot"] = "Saat ve maskot", ["Download"] = "İndirme", ["Upload"] = "Yükleme", ["Background"] = "Arka plan",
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
        ["Appearance"] = "Görünüm", ["Warnings"] = "Uyarılar", ["General"] = "Genel", ["Theme"] = "Tema", ["Font size"] = "Yazı boyutu", ["Graph height"] = "Grafik yüksekliği", ["Panel width"] = "Panel genişliği", ["Spacing"] = "Boşluk", ["Background opacity"] = "Arka plan opaklığı", ["Corner rounding"] = "Köşe yuvarlaklığı",
        ["Font"] = "Yazı tipi", ["Graph style"] = "Grafik türü",
        ["Hidden"] = "Gizli", ["Graph"] = "Grafik", ["Chip power"] = "Çip gücü", ["Top programs"] = "En çok kullanan programlar", ["Address"] = "Adres", ["Free space"] = "Boş alan", ["Temperatures"] = "Sıcaklıklar",
        ["Clock"] = "Saat", ["Date"] = "Tarih", ["Uptime"] = "Açık kalma süresi", ["Mascot"] = "Maskot", ["Feels like, sunset"] = "Hissedilen, gün batımı", ["Humidity and wind"] = "Nem ve rüzgâr", ["Forecast"] = "Tahmin", ["{0} (only while connected)"] = "{0} (yalnızca bağlıyken)",
        ["3 days"] = "3 gün", ["5 days"] = "5 gün", ["Cities"] = "Şehirler", ["Remove"] = "Kaldır", ["Search"] = "Ara", ["No city found"] = "Şehir bulunamadı", ["The search did not work. Check the connection."] = "Arama yapılamadı. Bağlantıyı kontrol et.",
        ["Temperature"] = "Sıcaklık",
        ["Screen edge"] = "Ekran kenarı", ["Right"] = "Sağ", ["Left"] = "Sol", ["Layer"] = "Katman", ["Behind windows"] = "Pencerelerin arkasında", ["Always on top"] = "Hep üstte", ["When too tall"] = "Sığmazsa", ["Make cards smaller"] = "Kartları küçült", ["Scroll"] = "Kaydır", ["Refresh every"] = "Yenileme", ["Language"] = "Dil",
        ["Start with Windows"] = "Windows ile başlat", ["Lock the position"] = "Konumu kilitle",
        ["Graphics card"] = "Ekran kartı", ["Second temperature"] = "İkinci sıcaklık", ["Networks"] = "Ağlar", ["Main network"] = "Ana ağ", ["Automatic: {0}"] = "Otomatik: {0}", ["{0} (not found)"] = "{0} (bulunamadı)", ["Temperature from"] = "Sıcaklık kaynağı", ["Automatic"] = "Otomatik", ["Cloud"] = "Bulut", ["No temperature"] = "Sıcaklık yok",
        ["Cores"] = "Çekirdek", ["Rest"] = "Kalan", ["Today {0} kWh"] = "Bugün {0} kWh", ["Energy today"] = "Bugünkü tüketim",
        ["Processor and graphics, measured for {0} h {1} m. Not the whole PC."] = "İşlemci ve ekran kartı, {0} s {1} dk ölçüldü. Bütün PC değil.",
        ["Use AIDA64 for missing values when it is running"] = "Eksik değerleri açıkken AIDA64'ten al",




        ["Install"] = "Kur", ["Repair"] = "Onar", ["Install PawnIO"] = "PawnIO'yu kur", ["Installing. This can take a minute ..."] = "Kuruluyor. Bir dakika sürebilir ...", ["Removing ..."] = "Kaldırılıyor ...",
        ["Restart Windows to finish the driver."] = "Sürücünün tamamlanması için Windows'u yeniden başlat.", ["PawnIO could not be downloaded. Check the connection and try again."] = "PawnIO indirilemedi. Bağlantıyı kontrol edip yeniden dene.",
        ["PawnIO was not installed (code {0}). See install.log in the folder of the program."] = "PawnIO kurulamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["The sensor service was not installed (code {0}). See install.log in the folder of the program."] = "Sensör servisi kurulamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["The sensor service was not removed (code {0}). See install.log in the folder of the program."] = "Sensör servisi kaldırılamadı (kod {0}). Program klasöründeki install.log dosyasına bak.",
        ["Welcome to PC Panel"] = "PC Panel'e hoş geldin", ["Two choices, then the panel is ready. Everything can be changed later in the settings."] = "İki seçimden sonra panel hazır. Hepsi daha sonra ayarlardan değiştirilebilir.",
        ["City for the weather"] = "Hava durumu için şehir", ["Search for your city and choose it, or go on without weather."] = "Şehrini arayıp seç ya da hava durumu olmadan devam et.", ["Choose another city"] = "Başka şehir seç", ["Without weather"] = "Hava durumu olmadan", ["Show the panel"] = "Paneli göster",
        ["Get version {0}"] = "{0} sürümünü al",
        ["No sensor data. The sensor service does not run"] = "Sensör verisi yok. Sensör servisi çalışmıyor",
        ["free"] = "boş", ["{0} / {1} GB"] = "{0} / {1} GB", ["{0} GB in use"] = "{0} GB kullanılıyor", ["{0} active"] = "{0} etkin", ["Spot"] = "Nokta", ["Seconds"] = "Saniye",
        [" km/h"] = " km/sa", ["MB/s"] = "MB/sn", ["Feels like {0}, set {1}"] = "Hissedilen {0}, batım {1}",
        ["{0} {1}, {2}° above the limit"] = "{0} {1}, sınırın {2}° üstünde", ["{0} {1}, at the limit"] = "{0} {1}, sınırda", ["{0} {1}, {2}° below the limit"] = "{0} {1}, sınırın {2}° altında", ["+{0} more"] = "+{0} konu", ["Using most:"] = "En çok kullanan:",
        ["For {0} seconds."] = "{0} saniyedir.", ["For {0} min."] = "{0} dakikadır.", ["For {0} h."] = "{0} saattir.", ["For {0} h {1} min."] = "{0} saat {1} dakikadır.",
        ["VPN address"] = "VPN adresi", ["Back to the panel"] = "Panele dön", ["New version {0}"] = "Yeni sürüm {0}", ["Open the settings"] = "Ayarları aç",
        ["Thin line"] = "İnce çizgi", ["Solid"] = "Dolu", ["Graph line"] = "Grafik çizgisi",
        ["Drive {0} is wearing out"] = "{0} sürücüsü yıpranıyor", ["Drive {0} reports a failure"] = "{0} sürücüsü arıza bildiriyor", ["It reports problems. Back up what matters."] = "Sorun bildiriyor. Önemli dosyalarını yedekle.", ["Back up your files now and replace it."] = "Dosyalarını şimdi yedekle ve diski değiştir.",
        ["Seen"] = "Gördüm", ["Hide this warning until the drive gets worse"] = "Disk kötüleşene kadar bu uyarıyı gizle", ["Health"] = "Sağlık", ["Health of {0}"] = "{0} sağlığı", ["good"] = "iyi", ["wears out"] = "yıpranıyor", ["fails"] = "arızalı", ["not known"] = "bilinmiyor", ["{0}, {1} of its life left"] = "{0}, kalan ömür {1}",
        ["Warn when a drive wears out or fails"] = "Disk yıpranınca veya arızalanınca uyar", ["Busiest core"] = "En yoğun çekirdek", ["Highest temperature"] = "En yüksek sıcaklık", ["Cores, threads"] = "Çekirdek, iş parçacığı", ["Video playback"] = "Video oynatma", ["Memory clock"] = "Bellek hızı", ["Voltage"] = "Voltaj", ["Driver"] = "Sürücü tarihi", ["Modules"] = "Modüller",
        ["Diagnostics"] = "Tanı bilgisi", ["Sensors, their sources and errors."] = "Sensörler, kaynakları ve hatalar.", ["Without the name of the PC, addresses, cities and programs."] = "Bilgisayar adı, adres, şehir ve program adı içermez.", ["Copy"] = "Kopyala", ["Copy diagnostics"] = "Tanı bilgisini kopyala",
        ["Copied. Paste it into a message."] = "Kopyalandı. Bir mesaja yapıştırabilirsin.", ["Another program holds the clipboard. Try again."] = "Panoyu başka bir program kullanıyor. Yeniden dene.",
        ["Graphics power"] = "Ekran kartı gücü", ["Now only the graphics card: the power of the processor is not known. Measured today for {0} h {1} m."] = "Şu an yalnızca ekran kartı: işlemcinin gücü bilinmiyor. Bugün {0} s {1} dk ölçüldü.",
        ["Size of the card"] = "Kartın boyu", ["Large"] = "Büyük", ["Small"] = "Küçük", ["Core"] = "Çek.", ["Mem."] = "Bellek", ["Max"] = "En çok", ["Board"] = "Anakart", ["{0} values"] = "{0} değer", ["more below"] = "devamı var", ["Next city"] = "Sonraki şehir",
        ["Values on the card: at most four and the video memory. A small card shows the first two."] = "Karttaki değerler: en çok dört değer ve ekran belleği. Kart küçülünce ilk ikisi kalır.",
        ["Values on the card: at most four. A small card shows the first two."] = "Karttaki değerler: en çok dört. Kart küçülünce ilk ikisi kalır.", ["up to here on a small card"] = "kart küçükken buraya kadar",
        ["Open {0} in Explorer"] = "{0} sürücüsünü Gezgin'de aç",
        ["Mobile broadband"] = "Mobil internet", ["Network drive"] = "Ağ diski", ["Removable"] = "Çıkarılabilir",
        ["Energy, last 7 days"] = "Enerji, son 7 gün", ["Energy, {0}"] = "Enerji, {0}", ["total"] = "toplam", ["{0} h measured"] = "{0} saat ölçüldü", ["{0} min measured"] = "{0} dk ölçüldü", ["not measured"] = "ölçülmedi", ["Only processor and graphics, while the panel runs. Not the whole PC."] = "Yalnızca işlemci ve ekran kartı, panel çalışırken. Bütün PC değil.",
        ["Last hour"] = "Son 1 saat", ["line temperature, area load"] = "çizgi sıcaklık, dolgu yük", ["load"] = "yük", ["highest"] = "en çok",
        ["Panel"] = "Panel", ["Sensor service"] = "Sensör servisi",
        ["Graphite"] = "Grafit", ["Dusk"] = "Alacakaranlık", ["Anthracite"] = "Antrasit", ["Daylight"] = "Gün ışığı", ["Size"] = "Boyut", ["on this display"] = "bu ekranda", ["on this display, {0}"] = "bu ekranda, {0}", ["the same on every display"] = "her ekranda aynı",
        ["Section icons"] = "Bölüm ikonları", ["Show seconds"] = "Saniyeyi göster", ["Remember each display"] = "Her ekranı ayrı hatırla", ["Fine tuning"] = "İnce ayar", ["Opacity, spacing, corners, font, single colors"] = "Opaklık, boşluk, köşe, yazı tipi, tek tek renkler", ["Open"] = "Aç",
        ["Sections"] = "Bölümler", ["About"] = "Hakkında", ["Drag to change the order, or press Alt with an arrow key on the dots. Click a section for its own options."] = "Sıralamak için noktalardan sürükle ya da noktalar seçiliyken Alt ve ok tuşuna bas. Bölüme tıklayınca kendi seçenekleri açılır.",
        ["Move {0}"] = "Taşı: {0}", ["Options of {0}"] = "{0} seçenekleri", ["None"] = "Yok", ["No forecast"] = "Tahmin yok", ["1 program"] = "1 program", ["{0} programs"] = "{0} program", ["{0} drives"] = "{0} disk", ["{0} rows"] = "{0} satır",
        ["The weather is hidden on the panel."] = "Hava durumu panelde gizli.", ["Show it"] = "Göster", ["shown first"] = "açılışta görünür", ["Short name"] = "Kısa ad", ["Add a city, five at most"] = "Şehir ekle, en fazla beş", ["Name of the city"] = "Şehrin adı",
        ["The short name is used when the cities do not fit in one line."] = "Kısa ad, şehirler tek satıra sığmayınca kullanılır.", ["Display"] = "Gösterim",
        ["Weather data: Open-Meteo.com (CC BY 4.0). It gets the coordinates of your cities and what you type into the search, nothing else."] = "Veri: Open-Meteo.com (CC BY 4.0). Yalnızca şehirlerinin koordinatları ve aramaya yazdığın metin gönderilir.",
        ["A temperature must stay above its limit for 5 seconds. Short peaks do not count."] = "Sıcaklık 5 saniye sınırın üstünde kalınca uyarı çıkar, kısa sıçramalar sayılmaz.", ["yellow"] = "sarı", ["red"] = "kırmızı", ["highest {0}"] = "en çok {0}",
        ["Processor temperature"] = "İşlemci sıcaklığı", ["Graphics temperature"] = "Ekran kartı sıcaklığı", ["Drive temperature"] = "Disk sıcaklığı", ["Drive full"] = "Disk doluluğu", ["Memory and video memory"] = "Bellek ve ekran belleği", ["Warn if the VPN is lost"] = "VPN kopunca uyar",
        ["Warning stays after the value is fine again"] = "Değer düzeldikten sonra uyarı kalsın", ["{0} s"] = "{0} sn", ["{0} min"] = "{0} dk", ["Below the limit again."] = "Yeniden sınırın altında.",
        ["Hardware"] = "Donanım", ["The number on the right is read now: it shows whether the sensor is the right one."] = "Sağdaki değer şu an okunan değerdir; doğru sensörü ondan anlarsın.", ["connected"] = "bağlı", ["off"] = "kapalı",
        ["The sensor service runs"] = "Sensör servisi çalışıyor", ["The temperature of the processor, the fan and the disks come from here."] = "İşlemci sıcaklığı, fan ve disk sıcaklıkları buradan gelir.",
        ["The driver PawnIO is missing"] = "PawnIO sürücüsü yok", ["The sensor service runs, but only disks have a temperature."] = "Sensör servisi çalışıyor ama yalnızca disklerin sıcaklığı var.",
        ["The sensor service gives no values"] = "Sensör servisinden değer gelmiyor", ["\"Repair\" sets it up again."] = "\"Onar\" servisi yeniden kurar.",
        ["The sensor service is not installed"] = "Sensör servisi kurulu değil", ["The temperature of the processor, the fan and the disks come from AIDA64."] = "İşlemci sıcaklığı, fan ve disk sıcaklıkları AIDA64'ten geliyor.",
        ["Windows gives the temperature of the processor and the fan only to a driver. Installing asks for administrator rights and downloads PawnIO when it is missing."] = "Windows işlemci sıcaklığını ve fanı yalnızca bir sürücüye verir. Kurulum yönetici izni ister ve PawnIO yoksa onu indirir.",
        ["1 s"] = "1 sn", ["2 s"] = "2 sn", ["5 s"] = "5 sn", ["Place of the panel"] = "Panelin yeri", ["Unlocked: drag the clock up or down."] = "Kilit açıkken saati yukarı veya aşağı sürükle.",
        ["Click"] = "Tıklama", ["Clicking a value"] = "Değere tıklayınca", ["Opens its program"] = "İlgili uygulamayı aç", ["Does nothing"] = "Bir şey yapma",
        ["Shows on the desktop how your PC is doing."] = "Bilgisayarının durumunu masaüstünde gösterir.", ["Update"] = "Güncelleme", ["Check now"] = "Şimdi bak", ["Looking ..."] = "Bakılıyor ...", ["today {0}"] = "bugün {0}", ["Version {0} is available"] = "{0} sürümü çıktı", ["Up to date ({0})"] = "Sürüm güncel ({0})",
        ["No published version seen ({0})"] = "Yayınlanmış bir sürüm görünmüyor ({0})", ["No answer. Check the connection ({0})"] = "Yanıt yok. Bağlantıyı kontrol et ({0})", ["Not checked yet"] = "Henüz bakılmadı", ["Tell me about new versions"] = "Yeni sürümü haber ver",
        ["Settings and log"] = "Ayarlar ve kayıt", ["Open the folder"] = "Klasörü aç", ["Made with"] = "Kullanılanlar", ["What changed"] = "Neler değişti",
    };
}
