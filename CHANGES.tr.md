# Neler değişti

Ayarlar bu listeyi Hakkında sayfasının altında gösterir. İngilizcesi `CHANGES.md` dosyasındadır: ikisinde aynı sürümler ve maddeler vardır.

## 0.16.1 (2026-12-28)
- İki ekran kartı olan dizüstünde "Otomatik" artık çalışan kartı gösteriyor, fişte de pilde de: çoğu zaman işlemcinin içindekini, bir oyun veya başka bir program kullandığı sürece harici kartı. Önceden fişin takılı olup olmadığına bakıyordu. İşi olmayan harici kart okunmuyor.
- Panel geri dönünce oyunun son saati ve en yüksek sıcaklığı silinmiyor.
- İki tür ekran kartı da olan bilgisayarda kartın üstünde "dahili" veya "harici" yazıyor. Fareyle üzerine gelince tam adı çıkıyor.
- Donanım'daki "Pilde" seçeneği yalnız kartı kendin seçtiysen görünüyor.

## 0.16.0 (2026-12-28)
- Dizüstü bilgisayarlarda pil kartı var: yüzde, kalan veya dolana kadar geçecek süre ve bütün bilgisayarın watt değeri. Ayrıntılar pilin sağlığını ve şarj sayısını gösteriyor.
- Pil azalınca uyarı geliyor: %15'ten itibaren sarı, %7'den itibaren kırmızı, yalnız bilgisayar pildeyken. Uyarılar'dan kapatabilirsin.
- Pildeyken ayrı ekran kartı okunmuyorsa ekran kartı bölümü gösterdiği kartın markasını yazıyor. Sıcaklık yoksa artık çizgi çıkmıyor, diğer kartın en yüksek sıcaklığı da kalmıyor.
- Kendi uyarı sıcaklığını bildiren NVMe diskte kırmızı sınır artık o değer, sarı sınır 10° altı. Önceden bütün disklerde 60° ve 70° idi. Kendi seçtiğin sınırlar kalıyor.
- Dinlenen NVIDIA kartının hızı ve voltajı için "boşta" yazıyor. Önceden çizgi vardı.

## 0.15.1 (2026-12-24)
- Kurulum programı interneti neyin kullandığını söylüyor. Metin, sayfasındaki "Gizlilik" bağlantısında.
- İlk pencerede yeni sürümün haber verilmesi için bir anahtar var. Önceden bunu yalnız ayarlardan kapatabiliyordun.
- Windows iki programın adını "PC Panel" ve "PC Panel sensor service" olarak gösteriyor, örneğin Görev Yöneticisi'nde. Önceden dosya adlarını gösteriyordu.

## 0.15.0 (2026-12-24)
- Panel bir sonraki sürümden itibaren kendini güncelleyebilir: Hakkında sayfasındaki "Şimdi güncelle" yeni sürümü indirir, kontrol eder ve kurar. Windows bir kez izin ister, sonra panel geri gelir. Sen tıklamadan hiçbir şey indirilmez.
- Artık her sürümün kendine ait bir imzası var. Panel yalnız bu imzayı taşıyan ve daha yeni olan dosyayı kurar.

## 0.14.6 (2026-12-24)
- "Gördüm" dediğin sabit disk uyarısı, diskteki bozuk sektör sayısı artınca yeniden geliyor. Önceden ancak disk arıza bildirince geliyordu.
- "Tanı bilgisini kopyala" sabit disklerin bozuk sektörlerini de yazıyor.
- NVIDIA kartlarının voltajı gösteriliyor.
- Bellek kartının Bölümler'de tek düğmesi var. Önceden aynı işi yapan iki düğme vardı.

## 0.14.4 (2026-12-24)
- Intel ekran kartları artık bulunuyor, işlemcinin içindeki de ayrı kart da. Önceden böyle bir bilgisayarda panelde ekran kartı görünmüyordu ve iki kartlı dizüstü pilde işlemcidekine geçemiyordu.
- "Tanı bilgisini kopyala" Windows'un gördüğü ekran kartlarını yazıyor ve bilgisayarın pilde olup olmadığını söylüyor.

## 0.14.3 (2026-12-23)
- Ayarlardaki açılır listeler Hava durumu sayfasına girdikten sonra da açılıyor. Önceden pencere kapanana kadar açılmıyordu.
- Başlangıçta yanıt vermeyen disk yeniden aranıyor. Önceden sensör servisi yeniden başlayana kadar sıcaklığı görünmüyordu.
- VPN satırı ancak VPN bir kez bağlandıktan sonra geliyor, ya da onu Donanım sayfasında seçersen veya uyarısını açarsan. Yalnızca kurulu olan VPN programı satır göstermiyor.
- Fan ve işlemci sıcaklığı listeleri her sensörün o anki değerini gösteriyor.

## 0.14.2 (2026-12-23)
- Tıklama için program veya klasör seçmek artık panelin belleğinde başka programların parçalarını bırakmıyor.

## 0.14.1 (2026-12-23)
- PC Panel artık açık kaynaklı, MIT lisansıyla. Kurulum lisans koşullarını gösteriyor, Microsoft'a ait parçalarınkini de.
- Hakkında sayfası başkalarına ait bütün parçaları ve lisanslarının yerini söylüyor.
- GitHub'daki kılavuzun Türkçesi de var.
- Güvenlik taramasından sonra: yönetici izniyle çalışan parça kullanıcının ortam değişkenlerinden kod almıyor, sürücü kurulumu boş bir klasörden başlıyor, hava durumu yanıtlarının boyutu sınırlı.

## 0.14.0 (2026-12-23)
- Panelin duracağı ekranı Genel sayfasında seçebilirsin. O ekran kapanınca panel ana ekrana geçiyor, açılınca geri dönüyor.
- Her karta tıklayınca ne açılacağını seçebilirsin: bir Windows aracı, kendi programın, klasörün veya web sayfan ya da hiçbir şey.
- 12 saat biçimi, °F, mph ve inç ile hava durumu, Mbit/sn ile ağ hızı. Bilgisayar sıcaklığı ayrı seçiliyor.
- İki ekran kartlı dizüstü, pilde çalışırken işlemcideki grafiği gösteriyor.
- Aynı boyuttaki iki ekran kendi yazı boyutunu ve genişliğini ayrı hatırlıyor.

## 0.13.2 (2026-12-23)
- Uyarıdaki yazı artık her saniye değil, 5 saniyede bir yenileniyor. Uyarı varken panel işlemciyi belirgin şekilde daha az kullanıyor. Kartlardaki değerler yine her saniye değişiyor.

## 0.13.1 (2026-12-23)
- İpuçları artık kartları örtmüyor. Başlığın yanındaki ok kartın bir şey açtığını gösteriyor, sağ tık ne açacağını söylüyor.
- Kesilen adlar ve diğer bilgiler panelin yanında açılıyor. Tam görünen adlarda ipucu çıkmıyor.
- Çalışan program sayısı değişince panel artık baştan kurulmuyor.

## 0.13.0 (2026-12-23)
- Panel alçak ekranlara sığıyor: kartlar kaybolmuyor, küçülüyor. Uyarının yeri baştan ayrıldığı için uyarı gelince hiçbir şey kaymıyor.
- Her kart büyük veya küçük yapılabiliyor (Bölümler).
- İşlemci ve ekran kartındaki değerleri ve sıralarını sen seçiyorsun, örneğin en yüksek sıcaklık veya voltaj.
- Aşağıda devamı varsa panel bunu söylüyor.

## 0.12.0 (2026-12-23)
- Ekran kartı, fanı varsa hızını da gösteriyor. Anahtarı Bölümler, Ekran kartı altında.
- VPN kopma uyarısı artık sen açana kadar kapalı. Daha önce açık olanlarda açık kalıyor.
- Daha çok ağ tanınıyor: Windows'un kendi VPN'i, başka VPN programları ve mobil internet. Grafik, internete çıkan bağlantıyı izliyor.
- Panelde gizlenen bir disk de arızalanınca uyarıyor.
- Ağ disklerinin ve USB belleklerin kendi ikonu var, dolu bir USB bellek uyarı vermiyor.
- Windows işlemcinin gücünü ölçmüyorsa değer sensör hizmetinden geliyor. İkisi de yoksa kartta "Ekran kartı gücü" yazıyor.
- Ayarlar yalnızca bu bilgisayarda olanları listeliyor.

## 0.11.1 (2026-12-23)
- Panel, kapanırken Ayrıntılar açık olsa bile her zaman kartlarla başlıyor.
- "Varsayılana dön" artık dili, °C veya °F seçimini, şehirleri, sensörleri, ağları ve sürücüleri değiştirmiyor.

## 0.11.0 (2026-12-23)
- Ayrıntılar son yedi günün enerjisini gösteriyor. Eski sürümler yalnızca bugünü sakladığı için hafta bundan sonra doluyor.
- Anakart sıcaklığı işlemcinin yanına, belleğin türü ve modülleri başlığın yanına taşındı.

## 0.10.0 (2026-12-23)
- Ayrıntılar artık işlemcinin ve ekran kartının son bir saatiyle başlıyor: sıcaklık, yük ve sınırın ne zaman aşıldığı.

## 0.9.2 (2026-12-23)
- Sabit disklerin sağlığı da görünüyor: bozuk sektör sarı, üreticinin sınırının altına inen bir değer kırmızı uyarı veriyor.

## 0.9.1 (2026-12-23)
- Bulut sürücüsü artık ilk diskin sağlığını göstermiyor.
- Bir disk sağlığını bildirmiyorsa satır kaybolmuyor, Ayrıntılar'da "bilinmiyor" yazıyor.

## 0.9.0 (2026-12-23)
- Bir disk yıpranınca veya arızalanınca panel uyarıyor. Ayrıntılar her diskin sağlığını ve SSD'nin kalan ömrünü gösteriyor.
- Ayrıntılar'da işlemci ve ekran kartı için daha çok bilgi var: en yoğun çekirdek, en yüksek sıcaklık, video oynatma, fan ve sürücü.
- Belleğin türü, hızı ve modülleri AIDA64 olmadan görünüyor.
- Hakkında sayfasındaki "Tanı bilgisi" sorun aramaya yardım ediyor. İçinde bilgisayar adı, adres, şehir ve program adı yok.

## 0.8.2 (2026-12-23)
- Uyarı, değer bir süre düzgün kalınca kayboluyor, böylece panel yukarı aşağı zıplamıyor. Süre Uyarılar sayfasında seçiliyor.

## 0.8.1 (2026-12-23)
- Bölümler sayfasında bir ok, satırların açıldığını gösteriyor.

## 0.8.0 (2026-12-23)
- Ayarlar yedi sayfa oldu ve panelin temasına uyuyor.
- Donanım sayfasında her sensörün yanında şu an okunan değer yazıyor, doğru sensörü bulmak kolaylaştı.
- Arka plan %50'ye kadar saydam olabiliyor. Kartlar okunaklı kalıyor.
- Ayrıntılar, PC Panel'in kendisinin ne kadar kullandığını gösteriyor. Yalnızca Ayrıntılar açıkken ölçülür.
- Yeni sürüme artık kendin de bakabilirsin. Bu liste de yeni.

## 0.7.1 (2026-12-23)
- Panel ve sensör servisi daha az bellek kullanıyor.

## 0.7.0 (2026-12-23)
- Panel artık kartlardan oluşuyor. Yeni bir tema var: Antrasit.
- Uyarı sınırı, ne kadar sürdüğünü ve en çok kullanan programı söylüyor.
- Ayrıntılar kartların yerinde açılıyor.
- Panel görünmüyorken hiçbir şey çizilmiyor. Grafiklerde boşluk kalmıyor.

## 0.6.0 (2026-12-23)
- Tek kurulum dosyası var, sensör servisi de içinde.
- İlk açılışta dil ve şehir soruluyor.
- Yeni sürüm çıkınca panel haber veriyor.

## 0.5.2 (2026-12-23)
- İşlemci sıcaklığını, fanı ve diskleri küçük bir servis okuyor. AIDA64 artık gerekmiyor.

## 0.4.0 (2026-12-23)
- Güç bölümü işlemcinin, ekran kartının ve çipin kalanının ne kadar harcadığını ve bugünkü tüketimi gösteriyor.
- Ekran kartı değerleri AIDA64 olmadan geliyor.

## 0.3.0 (2026-12-22)
- Her diskin ne kadar meşgul olduğu görünüyor.

## 0.2.0 (2026-12-22)
- Her bilgisayara uyan ilk sürüm: saat, hava durumu, işlemci, ekran kartı, bellek, ağlar ve diskler.
