# FlyZone TwinResQ • Demo incelemesi ve görev planı

**21 Aralık 2026 · [İnceleme #167](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/167) · [İncelenen sürüm a74938e](https://github.com/GorkemLale/FlyZone-TwinResQ/tree/a74938ef45cb65c393ba0976e89fe2d08fd1339b) · Unity 6000.3.30f1**

**İlk önerim iki hatayı paralel düzeltmek.** [GR-01](#gr-01) için hızlı raf değişiminde kilitlenen parça seçimini, [UC-01](#uc-01) için duraklatma menüsündeyken motorların kapanmasını inceleyin. Sonra gövdesiz montajı, kaybolan seçimi ve küçük gövdeye sığmayan yükleri ele alın. Eğitim ve arama kurtarma görevleri kalkıştan inişe tamamlanabiliyor. Her düzeltmeden sonra bu iki akışı koruyun.

[Deneme düzeni](#deneme) · [Garaj ve montaj](#garaj) · [Modeller ve bağlantılar](#model) · [Katalog ve hesaplar](#veri) · [Uçuş](#ucus) · [Görevler ve çevre](#gorev) · [Arayüz ve teslim](#arayuz) · [47 parça](#envanter) · [İş dağıtımı](#dagitim)

**57 görev kartı · 47 model · 7 kurulum · 19 kanıt görüntüsü.** Öncelikler öneridir. **P0** oturumu kilitler veya oyuncunun istemediği bir kazaya yol açar. **P1** montaj, eğitim ya da görev sonucunu bozar. **P2** anlaşılabilirlik ve görsel kaliteyi etkiler. **P3** onay bekleyen eklemedir. Satırlarda **oyun** Play Mode’da gözlenen davranışı, **görüntü** görülen ayrıntıyı, **ölçüm** kodla alınan sayıyı, **aday** ayrıca sınanacak olasılığı, **öneri** tasarım fikrini gösterir. Adaylarda önce sorunu tekrarlayın veya riski eleyen bir test yazın.

<a id="deneme"></a>

## 1. Ne denendi?

Linux Unity Editor, Play Mode, 1280 × 720, Türkçe, klavye. Başlangıç ayarı Angle, irtifa yardımı açık ve rüzgâr kapalı. Geçici bir Editor aracı gerçek sahnelerde Input System üzerinden tuş bastı. Bazı raflara doğrudan `ShowPart` ile gidildi. Önceden hazırlanmış setler `AssemblyBench.Install` ile kuruldu. Elle montajdaki çevirme, yön seçme, sıkma, açıklama ve tekrar adımları oyunun kendi akışından geçti.

| Deneme | Gözlenen sonuç | Yeniden kontrol |
| --- | --- | --- |
| Tekil parçalar | 12 kategoride 47 modelin her biri iki açıdan incelendi. Toplam 94 görünüş. Ardından A–G setlerinde tüm modeller en az bir kez takılı görüldü. | [Envanter](#envanter) ve `Editor/BenchInspector.cs`. Yan, üst, alt ve bağlantı yakın planını karşılaştır. |
| Söküp yeniden takma | 5 gövde × 42 parça = **210/210** denemede parça sınırları oluştu, sökmede kayboldu, ikinci takışta merkez ve boyut farkı 0,1 mm altındaydı. | Her seferinde tezgâhı boşalt, gövdeyi tak. Pervanede önce uygun motoru ekle. `Install → PartBounds → Remove → PartBounds → Install → PartBounds`. Bu kontrol birbirine giren parçaları yakalamaz. |
| Tam montaj | A setinde gövde dışındaki 11 adım iki kez tamamlandı. İlk turda `B`, sonra `M` ile tekrar. Her turda ilk pervanede yanlış yön uyarısı geldi, doğru seçimle devam edildi. Üçüncü turda motor adımında `Esc` montajı kapattı. | `R` ile yön, `1/2` ile pervane, basılı `Boşluk` ile sabitle, `Enter` ile ilerle. [Yanlış yön](screenshots/qa-167/pervane-yonu.jpg) · [Biten tezgâh](screenshots/qa-167/tezgah.jpg) |
| Eğitim uçuşu | G ile 7/7 hedef. Dört kapı 9,2 / 17,1 / 25,0 / 32,8 saniyede geçildi. İnişle **40,3 sn, 98/100**. | `2` → üç ayrı `Enter` → yaklaşık 0,47 sn `W` → asılı kal → başlangıca göre X/Z köşeleri (0,24), (24,24), (24,0), (0,0) m → `S`. [Sonuç](screenshots/qa-167/parkur.jpg) |
| Arama kurtarma | A setinden 47 çıkarıldı. 3,1995 kg. Konteyner sahası, köy ve ağaçlıkta 3/3 manken 35,3 sn içinde bulundu. İnişle **55,0 sn, 97/100**. | Tezgâhta `N` → `F` → üç `Enter` → 3,5 sn `W` → `Q` ile −90° → `V`. 1× ile hedefi görüntüde tut, H işaretli piste dön. [Sonuç](screenshots/qa-167/kurtarma.jpg) |
| Serbest denemeler | Havada `C` ile görüş değişti, `D` ile çevre tarandı. `Q/E`, `Z`, `V` ile kamera denendi. Kaza → `R` → `Enter` → `W` ile tekrar kalkıldı. `H` garaja döndürdü. | Duraklatma, yön, görüş ve yeniden deneme kartlarına bak. |

İki puanlı turda konum ve hız okunarak yön tuşları seçildi. Kurtarmada manken koordinatları da okundu. Dron taşınmadı, fizik ve puan değiştirilmedi. Süreler görev günlüğünden alındı. Bu turlar oyunun tamamlanabildiğini gösterir. İlk defa oynayan kişinin yön bulma ve zorluk testi ayrıca yapılmalı. Fiziksel fare, gamepad, RC, Windows performansı, ses kalitesi ve Arapça dil doğruluğu bu sonuçların dışında.

### Tekrar kullanılacak setler

Set harfine tıklayınca takılı modellerin yakın planları açılır. Numaralar [envanterdeki](#envanter) satırlardır. Soldan sağa gövde, motor, ESC, pervane, batarya, uçuş kontrolcüsü, FPV kamera, alıcı, yardımcı bilgisayar, GNSS, gimbal, LiDAR. `–` boş yuvadır. Kilogram değeri oyunun hesapladığı toplamdır. Uçuşa izin verilmesi fiziksel uyumu garanti etmez.

| Set | 12 yuva | Amaç ve sonuç |
| --- | --- | --- |
| [A](screenshots/qa-167/set-a.jpg) | `01 06 11 18 22 26 31 33 36 39 43 47` | Tam ZD550, 3,2045 kg. İki montaj turu. |
| [B](screenshots/qa-167/set-b.jpg) | `02 08 12 16 21 27 30 34 37 41 42 46` | X500, 1,8607 kg. Büyük yardımcı bilgisayar ve küçük gimbal. |
| [C](screenshots/qa-167/set-c.jpg) | `03 07 13 17 23 29 31 35 38 40 44 45` | S500, hatalı bileşim. Uçuş engellendi. |
| [D](screenshots/qa-167/set-d.jpg) | `04 09 15 19 25 26 30 33 37 40 43 46` | Tarot, 16 inç pervane. Uçuş engellendi. |
| [E](screenshots/qa-167/set-e.jpg) | `05 10 14 20 24 28 32 35 – – – –` | Küçük FPV, 0,5217 kg. Dört kanallı tek ESC. |
| [F](screenshots/qa-167/source-one.jpg) | `05 06 11 20 22 26 31 33 – 39 – 45` | Küçük gövde ve büyük yük. 2,4808 kg. [Görünür çakışmaya rağmen hazır](screenshots/qa-167/source-one.jpg). |
| [G](screenshots/qa-167/set-g.jpg) | `01 06 11 18 22 26 31 33 – 39 43 –` | Hemen Uç, 3,1835 kg. Karşılaştırma için sabit set. |

### Uçuşa geçiş taraması

`data/parts/catalog.json` içinden altı zorunlu yuvanın tüm seçenekleri denenir. `Tests/EditMode/LoadoutTests.cs` içindeki `EveryBuildWithoutErrorsFliesUnlessItIsTooHeavy` döngüsünü izleyin. Yeni `DroneBuild` üzerinde yukarıdaki ilk altı yuvayı sırayla doldurun. Diğerlerini boş bırakın. Önce `HasErrors`, sonra `LoadoutFromBuild.Create` sonucu, ardından `Estimates` uzunluğunu sayın.

| Gövde | Kurallar engelledi | Tahmini itki/ağırlık yetersiz | Uçuşa izin verildi | İzin verilenlerin içinde tahminli |
| --- | ---: | ---: | ---: | ---: |
| ZD550 | 1.876 | 28 | 596 | 204 |
| X500 | 2.188 | 14 | 298 | 102 |
| S500 | 2.188 | 14 | 298 | 298 |
| Tarot 650 | 1.876 | 28 | 596 | 204 |
| Source One | 2.344 | 7 | 149 | 51 |
| **Toplam 12.500** | **10.472** | **91** | **1.937** | **859** |

1.078 set tahmin gerektirmedi. Son sütun izin verilenlerin alt kümesidir. Sayılar bu sürüm için karşılaştırma noktasıdır. Kural veya veri değiştiğinde farkları gerekçelendirin. Her kombinasyonla fiilen uçulmadı. İsteğe bağlı yükler sadece ayrı denemelerde var.

<a id="garaj"></a>

## 2. Garaj ve montaj

Kod yolları `Assets/_Project/Scripts/` altındadır. Bu bölümün sahibi Dev B. `Bench/` kısaltması `Hangar/Bench/` dizinini gösterir.

<a id="gr-01"></a>

### GR-01 · P0 · Oyun · Hızlı raf geçişinde kilitlenme

1. Yeni kurulumda `B` → `P` ile motor rafına git. Kamera durunca `1` seç ve yaklaşık 0,08 sn içinde `→` bas.
2. ESC rafına geçiliyor. Seçimden 0,23 sn sonra `Busy=true`, `Job=null`, motor boş. ESC seçmeyi, sonra `B → P → 2` ile başka motoru dene. Kaydın sonuna kadar 12 saniyeden fazla hiçbir parça takılamadı.
3. `Hangar/HangarCameraController.Update`, `StandSelection.Select`, `ShelfPart.Forward` ve `MountingWorkshop.Present/Stop` akışını izle. Raf değişince parçanın öne gelmesi kesiliyor. `carrying` temizlenmeden beklemede kalabiliyor.

**Kabul** — 0 / 50 / 80 / 150 / 300 ms sonra `←`, `→`, `B`, `Esc` ve fare ile başka rafı dene. Seçim ya bir kez tamamlanır ya da geri alınır. Bekleyen iş, havada kopya ve kilit kalmaz. Yeni seçim yapılabilir. Aktif montajda normal `Esc` çıkışını koru. İptal ve geç teslim olaylarını EditMode testine ekle.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="gr-02"></a> **GR-02 P1** oyun | Sadece 05’i seç → `Esc` ile genel görünüme ve menüye dön → `2` → `H`. Tek başına seçilen Source One yerine tüm G seti geliyor. | Özel gövde ve boş yuvalar geri gelir. Varsayılan yeni oturum, sadece değiştirilmiş gövde, yarım kurulum ve uçabilir özel seti ayrı sına. | `Bench/AssemblyBench.Untouched`, `FlyNow`, `Ensure`, `setAside` |
| <a id="gr-03"></a> **GR-03 P1** oyun | G’de motoru çıkar, 06’yı tekrar seçip montajdan çık. Gövde rafında `Delete`, sonra `B`. [Dört motor kalıyor ve oyuncu boşluğa vida sıkıyor.](screenshots/qa-167/govdesiz-montaj.jpg) | Gövdesiz kurulumda önce gövde istenir. Montaj ve sabitleme başlamaz. Yarım seçimler korunur. 01 → 05 → 01 değişiminde gizli parça ve eski vida hedefi kalmaz. | `Bench/DroneBuild.CanMount`, `AssemblyBench.Apply`, `Hangar/MountingWorkshop.Begin` ve kuyruk |
| <a id="gr-04"></a> **GR-04 P1** oyun | G’de takılı motoru 06 → 07 değiştir. İlk motorda `mounts=1` iken 18 hâlâ seçili. [Pervane montajın üstünde kalıyor.](screenshots/qa-167/motor-degisimi.jpg) | Dört motor yerine oturana kadar ilgili pervaneleri gizle veya yeniden takma adımına al. İptalde eski görünümle kayıt eşleşsin. Motoru tamamen silince pervanelerin de silinmesini koru. | `Bench/DroneBuild.Install/Evaluate`, `Hangar/MountingWorkshop`, #155. GR-03 sonrası |
| <a id="gr-05"></a> **GR-05 P1** oyun | G’den kamerayı çıkar. “Uçmaya hazır” ve sıradaki eksik kamera birlikte görünüyor. `M` çalışabildiği halde düğmesi görünmüyor. Kılavuz sekiz, kurallar altı yuva istiyor. | Uçuş için zorunlu, eğitimde önerilen ve göreve bağlı parçalar ayrı yazılır. 6/7/8 yuvalı setlerde `M`, `P`, `F` ile eşdeğer düğmeler aynı kararı verir. Kurala yeni zorunlu parça eklemek ürün kararıdır. | `Bench/AssemblyGuide.Needed`, `Core/Rules/RulesEngine`, `UI/BenchPanelPresenter`, `MountingWorkshop.CanRebuild` |
| <a id="gr-06"></a> **GR-06 P1** oyun ve karar | A’dan 47’yi çıkar. `B → M`, ilk motor işinde `F`. Montaj kapanıp 3,1995 kg setle uçuş öncesi başlıyor. Hızlı geçişin istenip istenmediği netleşmeli. | Kullanıcıya açık “atla ve uç” veya bitir/iptal seçeneği sun. Taşıma sırasında eski setle gizlice uçulmaz. `F` ile ekrandaki uçuş düğmesi aynı koşulları kullanır. Geri dönünce iş kuyruğu doğru olur. | `Bench/BenchInput.Update`, `AssemblyBench.Fly`, `UI/BenchPanelPresenter`. GR-01 ve GR-05 sonrası |
| <a id="gr-07"></a> **GR-07 P2** oyun | İlk genel görünümde “Sıradaki parça Motorlar (P)” görünüyor. `P` tek başına işlemiyor. `B` sonrası `P` açıyor. | Komutu göründüğü her yerde çalıştır veya önce `B` gerektiğini belirt. Genel görünüm, tezgâh, raf ve kamera geçişinde klavye ve tıklamayı sına. | `Hangar/MountingWorkshop.Update`, `UI/BenchPanelPresenter` |
| <a id="gr-08"></a> **GR-08 P2** aday | Sabitleme düğmesine basılıyken fareyi panel dışına taşı, pencere odağını değiştir, `Esc` ile çıkıp `M` ile dön. Klavye turu geçti. Gerçek işaretçi denenmedi. | Bırakınca ilerleme durur. Sonraki adım kendiliğinden başlamaz. Tek tık ile seçim ve klavye eşdeğeri korunur. 4× motor vidası ve 4’ü 1 arada ESC somunlarını ayrı dene. | `Hangar/MountingWorkshop.HoldButton`, `UI/MountingPresenter`, #135 |
| <a id="gr-09"></a> **GR-09 P2** görüntü | [Tezgâhta](screenshots/qa-167/tezgah.jpg) küçük alıcılar ve beyaz pervane açık fonla karışıyor. Uzaktan raf numaraları zor okunuyor. | Rafın konumunu kaybetmeden seçilen ürünü çerçevele. Aynı anda kart, raf numarası ve model eşleşsin. 12 rafta ilk/son ürün, fareyle üzerine gelme ve sayı tuşlarını 720p’de karşılaştır. | `Hangar/ShelfPart`, `UI/GarageSigns`, `Editor/HangarPartModels.Workshop.cs`, #152, #159, #161 |

**Korunacak akış** — Motorsuzken pervane rafındaki `1` seçim yapmadı ve açıklama çıktı. Motor silinince pervaneler de kalktı. Yanlış dönüş yönü ilerlemeyi durdurdu. İki tur sonunda `M` ile yeniden başlanabildi. GR-01–06 biterken bunları tekrar oyna.

<a id="model"></a>

## 3. Model geometrisi ve bağlantılar

Dev B ve sahne sahibi. Bu bölümdeki kısa dosya adları `Editor/` altında. `Power`, `Frames`, `Sensors` ve `Propellers`, `HangarPartModels.*.cs` dosyalarıdır. Ölçüler model uzayındadır. Sınır kutularının kesişmesi tek başına çarpışma kanıtı sayılmamalı. Önce yakın planda gövde, kablo, vida ve temas yüzeylerini ayır.

<a id="md-01"></a>

### MD-01 · P1 · Görüntü ve ölçüm · Küçük gövdeye sığmayan yükler

F’yi tezgâha kur. 22 numaralı batarya 186 × 70 × 63 mm. GNSS direği ve LiDAR ayakları bataryanın içine giriyor. 05’te batarya merkezinin Z değeri −10 mm, GNSS +70 mm ve LiDAR −62 mm. Oyun yine de uçuşa izin veriyor. E aynı gövde için karşılaştırma seti.

[![F seti, farklı açılar ve bağlantı yakın planları](screenshots/qa-167/source-one.jpg)](screenshots/qa-167/source-one.jpg)

**İş** — `HangarBenchBuilder` içindeki FPV yuvalarını ve `SourceOneSpec` ölçülerini incele. Çıplak 05 üzerinde önce 22, ardından 39 ve 45’i tek tek takıp çıkar. Aynı denemeyi 24 ile yap. Yalnız kablo taşmasını katı gövde çarpışmasıyla karıştırma. `BenchInspector` çıktısında üst, yan ve kesit karşılaştırması ekle.

**Kabul** — Geçerli setlerde direk, yük ve batarya aynı hacmi paylaşmaz. Doğrulanmış bir montaj yeri yoksa ilgili parçalar ve gerekçe tezgâhta açıkça gösterilir. Uçuşu engelleyen yeni bir uyumluluk kararı için önce VR-01’i uygula. Gerçek ölçüyü bozarak veya modeli gizleyerek çakışmayı çözme. E uçabilir kalmalı.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="md-02"></a> **MD-02 P1** ölçüm | 05’te tekli ESC’ler gövdeyi 6,43–10,60 mm, yardımcı bilgisayarlar 9,55–25,55 mm, gimbalar 76 / 84 / 186 mm kaldırıyor. F, ESC üzerinde duruyor. | E ve F’ye her yükü tek tek ekle. Tasarlanan taban, ayak ya da destek yükü taşır. Elektronik üzerinde duran her set için açıklama veya uygun montaj çözümü bulunur. Tezgâh ile uçuş zemini karşılaştırılır. | `HangarBenchBuilder`, `Bench/AssemblyBench.RestingSlot` ve `LiftMm`, #83. MD-01 ile sırala. |
| <a id="md-03"></a> **MD-03 P1** ölçüm ve aday | 05’te yuvanın sonu 10 mm. 06/07/09 için modelde delik yarıçapı 12,5 mm. 149 izinli temel setin 121’inde bu motorlar var. Mevcut test büyük FPV motorlarında vida ekseni çarpışma kontrolünü atlıyor. | 5×5 gövde–motor eşleşmesinde dört ekseni ve vida başı desteğini sınayan tablo çıkar. Kanıtlı uyumsuzluğu VR-01’e aktar. 08 ve 09 ölçüsü onaylanmadan genelleme yapma. | `SourceOneSpec.MotorSlotTo`, `Power.MotorHoles`, `Tests/EditMode/MountingTests.PartScaleTooBig` |
| <a id="md-04"></a> **MD-04 P1** aday | 05’in kontrolcü yüksekliğine sabit `FpvEscHeight` ekleniyor. F’de tekli ESC varken kartın altında boşluk görünüyor. 149 setin 107’sinde tekli ESC var. | 05 × tekli / 4’ü 1 arada × dört kontrolcü için üst-alt temas, vida boyu ve ara parçayı göster. Desteksiz kart, gövdeye saplanan pin ve görünmeyen hayali kart kalmaz. | `HangarBenchBuilder`, `HangarPartModels.FlightControllers.cs`, `Hangar/MountingWorkshop`. MD-02 sonrası |
| <a id="md-05"></a> **MD-05 P1** aday | Mil Ø4 × 4 mm iken pervane göbeği 6,5 veya 9 mm, deliği 5 veya 6 mm. Somun ve pulun hangi parçaya oturduğu belirsiz. | 06+18 ve 10+20 kesitlerinde mil, göbek, varsa doğrulanmış adaptör ve somunu göster. 25 motor–pervane çiftinde ortak eksen, kavrama ve açıklık ölç. Ölçü bilinmiyorsa eksik veri olarak kaydet. | `Power`, `Propellers`, `HangarBenchBuilder`, `MountingTests`. MD-03 ile aynı dosyaları paylaşır. |
| <a id="md-06"></a> **MD-06 P1** aday | 43’ün damper merkezleri ±44,5 mm, raylar ±30 mm. Yarıçaplar 4,2 ve 5 mm olduğunda arada 5,3 mm kalabilir. 43/44’te kare üst plaka yalnız genişlikten üretiliyor. | 01 ve 02’de 42/43/44’ü alttan ve yandan ölç. Dört noktada bağlantıyı veya taşıyıcı plakayı göster. Katalogdaki uzunluk ve yükseklikle karşılaştır, kamera görüşünde ayak kalmasın. | `Sensors` gimbal üretimi, `Frames` raylar, `HangarBenchBuilder` |
| <a id="md-07"></a> **MD-07 P2** aday | 47’nin gözleri yerel −Z’ye bakıyor. Büyük gövdede LiDAR yuvası Y’de 90° dönük. Tek noktalı sensör yan tarafa bakabilir. | 45/46’nın tarama ekseni ve 47’nin bakış yönünü gövdenin önüyle birlikte çiz. A’da ve 05’te yönü kontrol et. Hedeflenen sensör yönünü ekipten doğrula. | `Sensors`, `HangarBenchBuilder`. MD-06 ile sırala. |
| <a id="md-08"></a> **MD-08 P2** görüntü ve veri | 06–10’da yan çan kapalı. Bakır üst/alt açıklıklarda seçiliyor. 08/09 delik deseni ve hava açıklığı şekli kısmen yaklaşık. | #165 görünümünü koru. Beş motor için aynı ışıkta yan, üst ve alt görünüş al. Yan duvardan sargı görünmesin. Dönüşte gövde, sabit taban, mil, etiket ve pervaneyi ayrı takip et. Delikleri yalnız kaynakla güncelle. | `Power`, `Core/DroneBuildView`, #116, #165. MD-03 sonrası |
| <a id="md-09"></a> **MD-09 P2** görüntü | Tekli ESC’ler, iki büyük GNSS ve 30/31 kamera uzaktan benzer. 20’nin açık renk kanadı rafta silik. Bazı kartlardaki yazılar küçülüyor. | Gerçek silueti koruyarak ürünleri etiket, port, mercek veya malzeme ile ayırt et. 26–29’un soketlerini ve 29 numaralı kartın pin muhafazasını ayrıca incele. Parlak ve karanlık fonda ön/arka yüzler, 720p ve 1080p karşılaştırılsın. | `Power`, `Sensors`, `Propellers`, `FlightControllers`, #117, #156. Model ailesine göre alt iş aç. |
| <a id="md-10"></a> **MD-10 P2** aday | 01/02 ayakları, raylar ve batarya bağlantıları sadeleştirilmiş. Kablo uçları parçalar arasında sürekli bir hat göstermiyor. | A, B ve E’de kelepçe, soket, kayış ve üç motor kablosunu izle. Bağlantı noktaları tespit edilip kopuk uçlar işaretlensin. Kablo çizimi #121’de yürüsün. 4’ü 1 arada kartı ve sökme anını da kontrol et. | `Frames`, `HangarPartModels.Connectors.cs`, #119, #121, #130. Yerleşim işleri sonrası |
| <a id="md-11"></a> **MD-11 P2** aday | Katalog ve üretilmiş modeller önbellekte. Aynı Editor oturumunda katalog düzeltmesinin ikinci üretime yansımama riski var. | Tek oturumda iki aynı üretimde fark oluşmaz. Kontrollü bir test girdisi değişince yalnız ilgili geometri yenilenir. Editor yeniden açıldığında sonuç aynıdır. | `Propellers.CatalogPart`, `PartMeshes`, ilgili üretim menüsü |

<a id="veri"></a>

## 4. Katalog, uyumluluk ve eğitsel doğruluk

Veri ve kurallar ortak çalışması. Bir değişiklik `data/parts/fixtures/` ile hem `web/src/rules/` hem `Core/Rules/` tarafında doğrulanmalı. Uçuşa özgü tahminler ayrı raporlanmalı. Bu bölümde gerçek uçuş onayı veya donanım tavsiyesi verilmez.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="vr-01"></a> **VR-01 P1** ölçüm | 05’te izinli 149 temel setten 20’si 22 bataryasını kullanıyor. Büyük motorlu 121, tekli ESC’li 107 setle kesişiyor. F’deki ek yükler temel taramada yok. | MD-01–05’ten gelen doğrulanmış eşleşmeleri sınıflandır. E olumlu, F ve tek parça değişimleri karşılaştırma vakası. Her kuralın geçerli, hatalı ve verisi eksik örneklerinde Unity ile web aynı kimlik, önem ve parça listesini döndürsün. Bilinmeyen ölçüden kesin yasak üretme. | `Core/Rules/RulesEngine`, `web/src/rules/checks.ts`, `evaluate.ts`, `fixtures.test.ts`, `RulesEngineTests` |
| <a id="vr-02"></a> **VR-02 P1** kod | Kart farkı referanstaki tek parçaya göre hesaplanıyor. 11 → 14’te dört adet 26 g yerine tek 13,8 g takılıyor. Toplam −90,2 g, tek parça farkı −12,2 g. Boş LiDAR yuvasına 47 takmak +5 g iken 45’e göre fark −225 g. | Kart karşılaştırma tabanını ve adedi söylesin. Takılı setle karşılaştırıldığında 11 → 14 → 11, motor ×4, pervane ×4, boş → 47 ve bilinmeyen kütlede toplam değişim tezgâhla eşleşsin. | `Hangar/PartDefinitionMapper`, `UI/InfoCardPresenter`, `Bench/DroneBuild.Metrics` |
| <a id="vr-03"></a> **VR-03 P1** ölçüm | 03, 13, 29, 36, 37 kütleleri boş. 36 ve 37 için aynı kategoride bilinen tek kütle 38’in 16 gramı. İkisi de 16 g tahmin ediliyor. 91 set yalnız tahminli itki/ağırlık kontrolünde elendi. | Bilinen ve tahmini girdileri, nedenini ve uçuşa etkisini ayrı göster. 36 ↔ 37 farkını kesin bilgi gibi sunma. Kaynak yoksa `null` ve `TODO(human)` korunur. Tahmin kataloğa yazılmaz. Eşik altı, sınır ve üstünü sına. | `Bench/LoadoutFromBuild.Estimates/Create`, `UI/BenchPanelPresenter`, #105, #139 |
| <a id="vr-04"></a> **VR-04 P2** ölçüm | İlk altı yuvada 01/06/11/18/22/26 setinde 18 → 16 değiştir. İkisi de 15 g. İki sonuç da 2,7576 kg, %39,85 asılı kalma gazı ve 41,38 dk. Farklı çapın performans etkisi bu hesapta yok. | Şimdilik hesap varsayımını kartta açıkla. Onaylı motor–pervane–batarya ölçüleri gelirse tabloya ve her iki uygulamanın testine geçir. Kaynaksız verim katsayısı üretme. | `Core/Rules`, `web/src/rules/evaluate.ts`, `Bench/LoadoutFromBuild`, `Drone/DroneConfig` |
| <a id="vr-05"></a> **VR-05 P2** ölçüm ve karar | 19 numaralı 16 inç pervaneyle izinli temel set sayısı sıfır. 22+14 için 78 set geçiyor. Modelde fişler farklı görünüyor, 22’nin gerçek fişi doğrulanmadı. | 19 için engel nedenini ve uygun katalog alternatifini göster. Bilerek eklenmiş olumsuz örnekse bunu ders metnine işle. 22 fişini kaynakla doğrulamadan konektör uyumsuzluğu kuralı koyma. | `data/parts/catalog.json`, `checks.ts`, `HangarPartModels.Connectors.cs`, #130 |
| <a id="vr-06"></a> **VR-06 P2** ölçüm | Katalogda 14 tam `dimensionsMm` kaydı var. 36/37/38’de bir veya daha fazla eksen boş. 30 parçada bu alan bulunmuyor. Bazılarında çap veya aks mesafesi gibi ayrı ölçü mevcut. | Her model için CAD, katalog, kod içi kaynak ve yaklaşık ölçüyü ayır. Eksikleri kaynak veya insan ölçümüyle kapat. Şema testi, A–G yakın planları ve ölçek karşılaştırması yenilensin. | `data/parts/catalog.json`, `catalog.schema.json`, `docs/hardware/`, #105 |

<a id="ucus"></a>

## 5. Uçuş, kamera ve kontroller

Dev A uçuş girişini ve kamerayı, Dev B görev ve menü tarafını üstlenir. İki alanın ortak noktası `Core` arayüzleridir.

<a id="uc-01"></a>

### UC-01 · P0 · Oyun · Duraklatma menüsünde uçuş komutları çalışıyor

| Tekrar | Menü açıkken ölçülen değişiklik |
| --- | --- |
| G ile havalan, 7,38 m’de `Esc`, sırayla `G`, `C` ve `Boşluk`, ardından `Esc` | Oyun saati 31,43 sn’de ve `timeScale=0`. İrtifa yardımı kapandı, motor durumu açık → kapalı oldu. Görüş dönüşte değişti. Devam edince dron düştü ve [görev kazayla bitti](screenshots/qa-167/kaza.jpg). |
| Yeniden kalk, 14,55 m’de `Esc → R` | Saat 41,06 sn’de sabitken irtifa 0,29 m’ye indi. Kontrol listesi motorları açma adımına döndü. |
| Kurtarmada `Z` ile 2×, sonra `Esc → Z` | Saat 27,07 sn’de sabitken yakınlaştırma 4× oldu. |

**İncelenecek kod** — `UI/SettingsPresenter.Open` zaman ölçeğini sıfırlıyor ve `ArmingPaused` ayarlıyor. `Drone/Input/ArmGuard.TryToggle` motor açıksa kilit kontrolünden önce kapatıyor. Ayrıca `FlightInput.OnArmPerformed/OnCameraTogglePerformed/OnResetPerformed`, `DronePilot.Update`, `FlightHelpOverlay` ve `Missions/SearchCamera` tuş yollarını izle.

**Kabul** — `Core/Menus.GameHasInput` kuralını klavye, Input System eylemleri ve doğrudan kısayollarda tutarlı uygula. Menü ve kapandığı karede `Boşluk R G M C H V Z Q E F1` ile hareket tuşlarını dene. Yalnız açık menü kendi komutlarını alır. Motor, mod, görev, kamera, zoom ve sahne değişmez. Dönüşte biriken komut çalışmaz. Menü kapalıyken normal motor kapatma ve yeniden başlatma korunur. `ArmGuard` genel davranışını değiştirmeden önce menü girişini ayrı sına.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="uc-02"></a> **UC-02 P1** ölçüm | G’de 0,57 sn `W` sonrası 1,94 m’de giriş %29, pilot %46. 7,38 m’de giriş %100, pilot %46. Yardım açıkken üst gösterge ve çubuk farklı gaz değerlerini aynı anda anlatıyor. | Oyuncu komutunu ve uygulanan gazı ayır veya tek anlam kullan. Angle açık/kapalı, Acro, motorsuz ve kalkışta ekran ile `IPilotSticks` aynı şeyi anlatsın. | `Drone/FlightHelpOverlay`, `Drone/DronePilot`, `UI/StickHudPresenter`, #106 |
| <a id="uc-03"></a> **UC-03 P1** görüntü | G ile ikinci kapı geçildiği anda takip kamerasının önüne [mavi direk](screenshots/qa-167/kapi.jpg) giriyor. Zemin koruması yanal engeli çözmüyor. | Dört kapıyı iki yönde yavaş ve hızlı geç. Dron görüşte kalır, kamera direk veya duvar içine girmez, geçişte ani sıçrama olmaz. FPV ve yerden açıklık korunur. | `Drone/ChaseCameraGroundClamp`, `Drone/DroneCameraRig`, `Drone/CameraSettings` |
| <a id="uc-04"></a> **UC-04 P2** ölçüm ve karar | Rüzgârsız G’de FPV ile 0,95 sn `↑`. Tuşu bırakınca 2,51 sn içinde Z 0,81 → 7,25 m, hız 2,25 → 2,05 m/sn. `↓` ile frenlenebiliyor. | İlk derste karşı komutu öğret. Otomatik fren istenirse kullanıcı kararıyla isteğe bağlı Angle yardımı olarak ele al. Aynı girdide E/G durma mesafesini karşılaştır. Acro’yu değiştirme. | `Drone/Input/KeyboardFlightKeys`, `Drone/DronePilot`, `DroneConfig`, #55, #137 |
| <a id="uc-05"></a> **UC-05 P2** ölçüm ve aday | Rüzgârsız kare turda `A/D` kullanılmadan başlangıç yönü yaklaşık 0°’den 307°’ye döndü. Hızlı birleşik komutların etkisi ayrı ölçülmedi. | Tek eksen, çapraz, kare ve ters kare girişlerini kaydet. Açısal hız, hedef yön, motor doygunluğu ve kare hızını kıyasla. Normal dinamik ile kalıcı sapmayı ayır. Ayar değişikliği öncesi kullanıcıya oynat. | `Drone/DronePilot`, `Drone/QuadBody`, uçuş denetleyicisi ve `DroneConfig` |
| <a id="uc-06"></a> **UC-06 P2** oyun | E’de 3 sn `W` ile yaklaşık 10,4 m. Kuvvetli rüzgârı oyun ayarı üzerinden aç, `M` ile Acro, 0,23 sn `→`, 1 sn bekle ve `M` ile dön. İrtifa yaklaşık 9,5 m’de dengelendi. `R` başlangıca ve Angle’a döndürdü. | Mod, irtifa yardımı ve rüzgâr etkisi görünür olsun. E/G ile rüzgârsız ve kuvvetli rüzgârda geçiş anında gaz sıçraması, yön ve yeniden denemeyi ölç. Mevcut başarılı dönüşü koru. | `Drone/DronePilot.ToggleFlightMode`, `FlightHelpOverlay`, #93, #95, #110 |
| <a id="uc-07"></a> **UC-07 P2** ölçüm | `ObservePadThrottle` yalnız son örnekle farkı karşılaştırıyor. Klavye gazı sonrası sanal ekseni 0 → 1 arasında 50 × 0,02 ilerletince kontrol klavyede kaldı. Tek adımda 1 → 0,9 yapılınca kumandaya geçti. Eşik 0,05. | Küçük gürültü, yavaş sürekli hareket, ani hareket, söküp takma ve klavyeye dönüş testleri ekle. Gerçek cihazda gaz sıçraması olmadan kumanda devrini doğrula. | `Drone/Input/KeyboardFlightKeys`, `FlightInput`. Donanım doğrulaması gerekli |

<a id="gorev"></a>

## 6. Görevler, saha ve çevre

Dev B, `Missions/`, `UI/` ve `Editor/TrainingField*.cs`. GV-01 ve GV-02 için `Training_01` tanımıyla gerçek `MissionRunner` sınıfına kontrollü `IDroneTelemetry` verildi. 0,02 sn adımlarla 4 m’de 6 sn beklenip 0–3 kapıları doğru yönde raporlandı. Son hedefte aşağıdaki değerler 0,6 sn sabit tutuldu. İki puanlı oyun turunda ise iniş temas olayı geldi.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="gv-01"></a> **GV-01 P1** ölçüm | Merkezde sıfır hız, yerden 0,34 m ve `Landed` olayı yokken 7/7 tamamlandı. 0,36 m’de 6/7 kaldı. Mevcut eşikler 0,35 m, 0,3 m/sn ve 0,5 sn. Alçakta asılı kalmak iniş sayılabilir. | E ve G ile asılı kalma, yumuşak temas, sekme, yatma ve sert çarpmayı sına. Uçuşta temas doğrulanmadan puan verilmesin. Temas bilgisi olmayan deneme arayüzünün davranışı açıkça tanımlansın. Aynı inişte tek sonuç üretilsin. | `MissionRunner.EvaluateLanding`, `MissionDefinition`, `Core/IDroneTelemetry`, `Tests/EditMode/MissionTests.cs`. Gerekirse Dev A ile ortak temas sözleşmesi |
| <a id="gv-02"></a> **GV-02 P1** ölçüm | Sarı işaret 2 × 2 m kare pistte. Kural yarıçapı 1 m daire kullanıyor. Temasla X/Z (0,80 / 0,80) çizginin içinde görünürken dışarı sayıldı. (0,80 / 0) ve merkez kabul edildi. | İşaret ile puanlama aynı geometriyi göstersin. Merkez, dört köşe, 0,99 ve 1,01 m sınırları iki görevde test edilsin. Dışarı inince nedenini ve düzeltme yolunu göster. | `MissionRunner.HorizontalDistance`, `TrainingFieldSceneBuilder`, `TrainingFieldLayout`, `MissionHudViewModel`. GV-01 sonrası |
| <a id="gv-03"></a> **GV-03 P1** oyun ve karar | Eğitim ve kurtarma sonuçlarından 1,8 sn sonra `Armed=true` ve pilot gazı yaklaşık %44. Ekranda sonuçla birlikte uçuş komutları da görünüyor. | Bitişte serbest uçuş mu sabit sonuç ekranı mı istendiğini netleştir. Puan ikinci kez değişmesin. `W`, `Boşluk`, `R`, `H`, `Esc` ve sonuçtaki düğmelerle yanlışlıkla yeniden kalkış veya çift yükleme olmasın. Başarı, kaza ve süre bitişini dene. | `MissionDirector`, `MissionRunner`, `UI/MissionHudPresenter`, `Core` giriş durumu. UC-01 sonrası |
| <a id="gv-04"></a> **GV-04 P1** oyun ve karar | G’den 31 ve 43’ü kaldır. 2,7966 kg ile kurtarmaya gir, `V` bas. [İki kamera da yokken FPV görüntüsü var.](screenshots/qa-167/kamerasiz.jpg) `SearchCamera.ReadKit` yalnız gimbal ve bilgisayarı okuyor. | Eğitsel sanal kamera kullanılacaksa açıkça adlandır. Fiziksel kamera gerekecekse görev seçiminde eksik parçayı ve uygun rafı göster. Kamera yok / FPV / gimbal / ikisi durumları görev kartı ve görüntüde eşleşsin. Hemen Uç çalışsın. | `Missions/SearchCamera.ReadKit`, `SearchOptics`, `UI/SearchHudViewModel`, #128. GR-05 ile aynı kararı kullan. |
| <a id="gv-05"></a> **GV-05 P1** aday | `SearchArea.InView` önce merkez kadrajda mı, ardından herhangi bir vücut noktası engelsiz mi diye bakıyor. Tek açık nokta kadraj dışındaysa sayaç hatalı ilerleyebilir. Birden fazla kişi izlenirken tek `Seen` ve `Hint` tutuluyor. | Görünürlük için aynı noktanın hem kadrajda hem engelsiz olması test edilsin. Duvar, ağaç, kenardaki kol, 1×/4×, yan yana iki hedef, görüş kaybı ve yeniden bulma senaryolarında kutu ile sayaç eşleşsin. | `Missions/SearchArea.Step/InView/Clear`, `SearchOptics`, `Tests/EditMode/SearchMissionTests.cs` |
| <a id="gv-06"></a> **GV-06 P2** görüntü | Kare rotanın ilk iki köşesinde bir sonraki kapı kadraj dışında. Renk ve işareti takip etmek zor. Yanlış yönden geçiş `GatePassed` tarafından reddediliyor. | Kapı numarası, yaklaşma yönü ve ekran kenarı ipucu ekle. Ters ve sıra dışı geçişi kısa metinle açıkla. Dört kapıda geriye dönüş ve tekrarlı geçiş puanı artırmasın. Renge tek başına güvenme. | `Missions/GateCrossing`, `GateTrigger`, `UI/MissionHudViewModel`, `TrainingFieldSceneBuilder` |
| <a id="gv-07"></a> **GV-07 P2** aday | 43 ve 44’ün oyun adlarında 30X ve 180X görünüyor. Arama görüntüsünde tavan 4×. `Q/E` ile değişen bakışın dış modelle uyumu ayrıca kontrol edilmeli. | 42/43/44 takınca bilgi kartı ile oyundaki kullanılabilir zoom ayrılır. `Z` kademelerini, `Q/E` sınırlarını, `V` boyutunu ve `R` ile sıfırlamayı doğrula. Gövde altında mercek yanlış yönde kalmasın. | `Missions/SearchOptics.cs` içindeki `SearchKit.ZoomLimit`, `SearchCamera`, `Core/DroneBuildView`, #128 |
| <a id="gv-08"></a> **GV-08 P2** aday | Konteyner, [köy](screenshots/qa-167/koy.jpg) ve ağaçlıkta bir dağılım tamamlandı. `Scatter` her denemede konumu ve pozu değiştirebiliyor. | Tüm tanımlı noktaları sabit tohum ve pozlarla dolaş. Her birine dışarıdan, ceza mesafesine girmeden görüş hattı bul. Eşlik eden bilgisayar var/yok, tekrar ve süre aşımında eski kutu kalmasın. Ardından koordinat bilgisi olmayan bir kullanıcıyla oyna. | `SearchArea.Scatter`, `Editor/SearchMissionBuilder`, `UI/SearchHudPresenter` |
| <a id="gv-09"></a> **GV-09 P2** görüntü | [Yüksekten bakınca](screenshots/qa-167/acro.jpg) aynı biçimli ağaçlar, keskin şeritli çim, sade binalar ve ufuktaki boş alanlar dikkat çekiyor. Araç ve konteynerler yön bulmaya yardım ediyor. | Kalkış pisti, köy, konteynerler ve koruluk için ayırt edici biçim ve zemin izi tasarla. Tekrarları küçük ölçek/yön farklarıyla azalt. Pist işaretini, manken görüşünü ve kapıları kapatma. Dört yönden düşük/yüksek görüntü ve performans farkını paylaş. | `Editor/TrainingFieldDressing`, `TrainingFieldPropBuilder`, `FieldLook`, #114. GV-08’den sonra görüşü tekrar sına. |
| <a id="gv-10"></a> **GV-10 P2** aday | Takip kamerası, FPV ve arama kamerasında çevre farklı görünüyor. Alan dışı, ağaç tepesi, ip, rüzgâr tulumu, araç, çit ve çatı teması kapsamlı denenmedi. | Her nesneyi iki yükseklikte yaklaşarak test et. Katı engel, görsel dekor ve arama görüşünü kapatan nesneleri tabloya işle. Görünmez duvar, zemine düşme veya dönüşsüz uzaklaşmayı kaydet. Her noktadan `R/H` ile toparlanmayı doğrula. | `Editor/TrainingFieldLayout`, `TrainingFieldDressing`, `Drone/QuadBody` ve kamera. Dev A ile eşgüdüm |

<a id="arayuz"></a>

## 7. Arayüz, öğretim ve teslim

Dev B ve test sorumlusu. Metin işleri Türkçe, İngilizce ve Arapça için birlikte sınanır. Arapça anlam ve doğal anlatım için ana dili Arapça olan bir kişi gerekir.

| Kimlik | Deneme ve bulgu | İşin kabul ölçütü | Başlangıç noktası |
| --- | --- | --- | --- |
| <a id="ui-01"></a> **UI-01 P1** görüntü | Kurtarmada yardım açıkken `V` ile kamera büyütülünce [başlık ve yardım alanı çakışıyor](screenshots/qa-167/arama-paneli.jpg). `F1` ile yardım azalıyor. | 1280 × 720, 1366 × 768 ve 1920 × 1080’de yardım açık/kapalı, iki kamera boyu, görev metni ve çubuklar birbirini örtmez. Hedef kutusu kadrajla hizalıdır. | `UI/SearchHudPresenter`, `Drone/FlightHelpOverlay`, `UI/StickHudPresenter` ve ilgili UXML/USS |
| <a id="ui-02"></a> **UI-02 P1** aday | Ayarlarda odak kapalı. `Tab` grup, oklar satır değiştiriyor. Alt eylemlerin yalnız klavyeyle erişimi belirsiz. | `3` ve uçuşta `Esc` yollarından tüm gruplara, varsayılanlara, dönüşe ve çıkış onayına sadece klavyeyle ulaş. Belirgin odak, geri alma ve iptal sağla. Tıklama da çalışır. | `UI/SettingsPresenter.MoveRow/ChangeRow`, `UI/SettingsViewModel`, #99, #146. UC-01 sonrası |
| <a id="ui-03"></a> **UI-03 P2** aday | Uçuşta `G` ile yardım değiştir, ayarları sıfırla. `ResetToDefaults` seçimi siliyor. Pilot yedek değer olarak mevcut durumu kullanıyor. | Tezgâh, aktif pilot, menüdeki işaret ve sonraki uçuş aynı varsayılanı gösterir. Önceden kaydedilmiş açık, kapalı ve hiç seçim yapılmamış oturumları sına. | `Core/GameSettings.ResetToDefaults`, `Drone/DronePilot.OnSettingsChanged`. UI-02 ile sırala. |
| <a id="ui-04"></a> **UI-04 P2** görüntü ve insan kontrolü | Arapça başlangıç ve ayarlar sağa yerleşti. Türkçe [kaza ekranında](screenshots/qa-167/kaza.jpg) L yanındaki Arapça yazı [tezgâhtakinden](screenshots/qa-167/tezgah.jpg) farklı ve kopuk görünüyor. Karışık yazı yönünü ayrıca doğrula. | Üç dilde başlangıç → en uzun kart → montaj hatası → uçuş → sonuç → dönüş. Tuş adları, % işareti, birimler, sağdan sola okuma, kaydırma ve metin taşması için ekran seti al. Web’de aynı parça adlarını karşılaştır. | `Core/Text/`, `UI/PanelLanguage`, `MissionHudViewModel.RetryHint`, `Rtl.uss`, #145, #149 |
| <a id="ui-05"></a> **UI-05 P2** öneri | Ön kontrol üç `Enter` ile hızla geçiliyor. Açıklama okumayan kişi neden yön kontrolü yapıldığını ve kazadan sonra hangi adımın kaldığını kaçırabilir. | İlk turda pervane yönünü takılı modele bağla. Batarya kontrolünde seçili paketi, yeniden denemede yalnız bekleyen adımı açıkça göster. Basılı tuşun birden fazla adımı geçmediğini ve `R` sonrası beklenen motor adımını sına. | `Missions/PreflightChecklist`, `UI/PreflightPresenter`, `PreflightDiagram`, #85, #141 |
| <a id="ui-06"></a> **UI-06 P2** öneri | Sonuçta toplam puan var. Neden 98 veya 97 alındığı kolay anlaşılmıyor. Kurtarma günlüğündeki 55,0 sn ekranda 0:54 görünebiliyor. Günlük yuvarlıyor, saat aşağı yuvarlıyor. | Süre, kapı veya manken, yaklaşma ve iniş katkısını gösterecek anlaşılır bir döküm ver. Tek zaman gösterim kuralını seç. Puan hesabı ve 54,99 / 55,00 sn sınırlarını test et. | `UI/MissionHudViewModel.Clock/ResultDetail`, `Missions/MissionRunner`, `Missions/ScoreCalculator`. GV-03 sonrası |
| <a id="qa-01"></a> **QA-01 P1** cihaz testi | Windows x64 oyuncu paketi bu Linux denemesinde çalıştırılmadı. | #132 paketini hedef Windows bilgisayarda çevrimdışı ve temiz profille aç. A/G akışları, E’de kamera, `Alt+Tab`, ekran boyutu, ayar kalıcılığı, 10 kez garaja dönüş, çıkış ve tekrar açılışı dene. Sürüm, donanım ve oyuncu günlüğünü kaydet. | `tools/build-player.sh`, `docs/SETUP.md`. İnsan ve hedef bilgisayar gerekli |
| <a id="qa-02"></a> **QA-02 P2** cihaz testi | Ekran yakalama süreleriyle oyun performansı ölçülemez. Özellikle kamera büyütme, taşıma ve tekrarlı sahne dönüşleri sınanmalı. | Hedef bilgisayarda 60 sn ısınma sonrası aynı rotayı üç kez çalıştır. CPU/GPU kare süresi, %95’lik dilim, bellek, kare başına tahsis ve sahne geçişini kaydet. Kamera açık/kapalı ve 10 dönüş sonrası farkı raporla. Performans hedefini insan belirler. | Unity Profiler, `BenchInspector` dışındaki normal oyuncu, `SearchCamera`, `DroneBuildView`. QA-01 ile yürüt. |
| <a id="qa-03"></a> **QA-03 P2** insan kontrolü | Bu denemede sesler dinlenmedi. | Kulaklık ve hoparlörde boşta, hızlanma, uçuş kamerası, duraklama, kaza, yeniden deneme ve garaj seslerini dinle. Sessiz ayarının kalıcılığını, çift motor sesi ve ani sıçramaları kontrol et. Sese bağlı her önemli uyarı görsel olarak da anlaşılır olsun. | `Drone/MotorAudio`, `Drone/MotorSoundSynth`, `Hangar/WorkshopSound` |
| <a id="qa-04"></a> **QA-04 P2** test altyapısı | Geçici araçlarla alınan ölçümler tekrar için yukarıda tarif edildi. Bazı Editor açılışlarında `UnityEditor.Search.SearchDatabase.EnumerateAll` içinde `ArgumentOutOfRangeException` görüldü. Oyun akışları tamamlandı. | GR-01, UC-01, GV-01/02 ve VR-01 için önce küçük tekrarlanabilir testler yaz. Gerekirse ayrı issue ile kalıcı PlayMode takımı kur. Arama dizini hatasını temiz bir Editor açılışında ayrıca araştır. Oyun hatası saymadan çağrı yığınını ayır. | `Tests/EditMode/`, `tools/run-tests.sh` ve Unity Editor günlüğü. Sürüm yükseltme yok. |

### Eklemeler için karar listesi

| Kimlik | Öneri | Kabul ve sınır |
| --- | --- | --- |
| <a id="ek-01"></a> **EK-01 P3** | İlk uçuş için kısa klavye alıştırmaları | Kalk, asılı kal, karşı tuşla yavaşla, kapıya dön, in. Adım geçişi telemetriden gelir. İsteyen atlar. UC-04 kararı ve GV-06 yön işaretleriyle birlikte değerlendir. |
| <a id="ek-02"></a> **EK-02 P3** | Görev boyunca batarya göstergesi | İnsan onayı ve güvenilir tüketim modeli sonrası A/E/G’de görev yükü etkisini göster. Duraklatırken tüketme, yeniden denemede sıfırla. Veri eksikse simülasyon tahminini açıkça işaretle. VR-03 ve VR-04 tamamlandıktan sonra değerlendir. |
| <a id="ek-03"></a> **EK-03 P3** | Garajda iki seti karşılaştırma | Oyuncu bir parçayı değiştirince toplam ağırlık, görev gücü, asılı kalma gazı ve tahmini süre önce/sonra gösterilir. Bilinmeyen değerler sıfır gibi gösterilmez. VR-02/03 tamamlanınca değerlendir. |
| <a id="ek-04"></a> **EK-04 P3** | Modeli yakından inceleme | Seçili parça için alt, üst, yan ve takılı görünüşü klavye ve tıklamayla erişilebilir yap. Parça değiştirmeden çıkılabilsin. GR-01 ve GR-09 sonrası değerlendir. |

Yeni özellikler için önce kapsam ve zaman kararı alın. Demo cilalama aşamasında özellik kapsamını büyütmeyin. Avatar, mağaza görevlisi, VR, çok oyunculu mod, Unity içinde yapay zekâ eğitmeni, PX4 bağlantısı ve bina içi kurtarma bu planda yok.


<a id="envanter"></a>

## 8. 47 parçanın kontrol listesi

Numaralar yalnız bu raporda kullanılır. Uygulamada sabit katalog kimliğini kullanın. Satırlar kontrol noktasıdır. Her biri ayrı bir arıza anlamına gelmez. İlk dört görüntü yan, ön, üst ve çapraz bakıştır. Devamında takılı parçaların yakın planları yer alır.

| No | Tür | Oyundaki ad ve katalog kimliği | Set | Bakılacak ayrıntı | Görev |
| ---: | --- | --- | --- | --- | --- |
| 01 | Gövde | SetToSoar Quad 550 · `readytosky-zd550` | A / G | ZD550 ayak, ray ve kayış teması. A ile G arasındaki yük farkını karşılaştır. | [MD-10](#md-10) |
| 02 | Gövde | HaloWorks Cross 500 · `holybro-x500-v2` | B | X500’de kısa gimbal, yardımcı bilgisayar ve ayak açıklığı. | [MD-06](#md-06) |
| 03 | Gövde | HaloWorks Starter 500 · `holybro-s500-v2` | C | S500 çıplak gövde ağırlığı bilinmiyor. Kiti tek parça gibi tartma. | [VR-03](#vr-03) |
| 04 | Gövde | Arcana Aero Steel 650 · `tarot-iron-man-650-tl65b01` | D | Tarot kol uçlarında 16 inç disk açıklığı ve hata uyarısı. | [VR-05](#vr-05) |
| 05 | Gövde | WhiteGoat Origin 5 · `tbs-source-one-v5` | E / F | Source One üst plaka ve alt boşluğu. E/F farkını göster. | [MD-01](#md-01) |
| 06 | Motor | Torqon Cruiser 3508 KV380 · `tmotor-mn3508-kv380` | A / F / G | 3508 KV380 yan kapak, üst açıklık, FPV vida ekseni. | [MD-03](#md-03) |
| 07 | Motor | Torqon Cruiser 3508 KV700 · `tmotor-mn3508-kv700` | C | 3508 KV700’e geçişte KV yazısı ve önceki pervanenin konumu. | [GR-04](#gr-04) |
| 08 | Motor | Torqon Breeze 2216 KV920 · `tmotor-air2216-ii-kv920` | B | 2216 hava pencereleri ve teyitsiz vida deseni. | [MD-08](#md-08) |
| 09 | Motor | Torqon Cruiser 4014 KV400 · `tmotor-mn4014-kv400` | D | 4014 gövde çapı, dış taşma ve teyitsiz delik konumları. | [MD-03](#md-03) |
| 10 | Motor | Torqon Rapido 2207 KV1950 · `tmotor-velox-v2207-v3-kv1950` | E | 2207’nin küçük göbekle mil, somun ve taban teması. | [MD-05](#md-05) |
| 11 | ESC | Torqon Breeze 40A ESC · `tmotor-air-40a` | A / F / G | 40A tekli ESC’de adet çarpanı. 05’te 10,60 mm yükselme. | [VR-02](#vr-02) |
| 12 | ESC | HaloWorks Dash 45A ESC · `holybro-tekko32-f4-45a` | B | 45A tekli ESC’de 05 üzerinde 6,43 mm yükselme ve kol teması. | [MD-02](#md-02) |
| 13 | ESC | HaloWorks Basic 20A ESC · `holybro-blheli-s-20a` | C | 20A tekli ESC kütlesi bilinmiyor. Gövdenin altındaki kabloları izle. | [VR-03](#vr-03) |
| 14 | ESC | SwiftWasp Quad 50A 4-in-1 ESC · `speedybee-bls-50a-4in1` | E | 4’ü 1 arada kartın ara parçası ve dört somun. Tek kart sayımı. | [MD-04](#md-04) |
| 15 | ESC | FunWing Rotor 15A ESC · `hobbywing-xrotor-15a` | D | 15A tekli ESC kılıfı ve kablo yönünü diğer tekli modellerle karşılaştır. | [MD-09](#md-09) |
| 16 | Pervane | ProPitch 10x4.5 Multirotor · `apc-10x4-5-mr` | B | 10 inç çapın 14 inç ile aynı hesap sonucunu verdiği örneği koru. | [VR-04](#vr-04) |
| 17 | Pervane | ProPitch 12x4.5 Multirotor · `apc-12x4-5-mr` | C | 12 inç göbek kesiti. C’de uyumsuzluk uyarısını görünür tut. | [MD-05](#md-05) |
| 18 | Pervane | Torqon Carbon 14x4.8 · `tmotor-p14x4-8-cf` | A / G | 14 inç karbon göbek, somun, iki dönüş yönü ve hareket bulanıklığı. | [MD-05](#md-05) |
| 19 | Pervane | Torqon Carbon 16x5.4 · `tmotor-p16x5-4-cf` | D | 16 inç seçiminin tüm temel setlerde engellenme nedenini açıkla. | [VR-05](#vr-05) |
| 20 | Pervane | TopProp Racer 5x4x3 · `hqprop-ethix-s5-5x4x3` | E / F | Açık renk üç kanadın raf kontrastı, FPV üstten disk açıklığı. | [MD-09](#md-09) |
| 21 | Batarya | InkCell Daily 5200mAh 4S · `tattu-5200mah-4s-35c` | B | 4S paketin kayışı ve güç uçlarının kısa gimbala uzaklığı. | [MD-10](#md-10) |
| 22 | Batarya | InkCell Plus 10000mAh 6S · `tattu-10000mah-6s-25c` | A / F / G | 10 Ah paket ve küçük gövdedeki yükler. Fiş tipi teyit bekliyor. | [MD-01](#md-01) |
| 23 | Batarya | InkCell Mini 1300mAh 3S · `tattu-1300mah-3s-45c` | C | 3S ile motor hücre uyarısını tek değişkenle yeniden üret. | [VR-01](#vr-01) |
| 24 | Batarya | InkCell Racing 1300mAh 6S · `tattu-rline-v3-1300mah-6s-120c` | E | E’de üst plaka, batarya kablosu ve pervane açıklığı. | [MD-01](#md-01) |
| 25 | Batarya | FlyWhoosh Voyager 4500mAh 6S Li-ion · `flywoo-explorer-4500mah-6s-liion` | D | Li-ion paket yönü ve kayış yerini D’de yandan incele. | [MD-10](#md-10) |
| 26 | Kontrolcü | HaloWorks PixelFalcon 6C · `holybro-pixhawk-6c` | A / D / F / G | 6C kutusu, ön ok ve 05’te alttaki destek. | [MD-04](#md-04) |
| 27 | Kontrolcü | HaloWorks PixelFalcon 6X · `holybro-pixhawk-6x` | B | 6X’in daha uzun gövdesi, soketleri ve üst plaka boşluğu. | [MD-09](#md-09) |
| 28 | Kontrolcü | SwiftWasp F7 Flight Controller · `speedybee-f7-v3` | E | F7 ile dört kanallı ESC arasındaki yükseklik ve vida hattı. | [MD-04](#md-04) |
| 29 | Kontrolcü | MakerPilot Classic 2.8 · `ardupilot-apm-2-8` | C | APM pin muhafazaları, arka yüz ve eksik kütle. #156 ile eşleştir. | [MD-09](#md-09) |
| 30 | FPV kamera | SprintCam Firebird 2 · `runcam-phoenix-2-sp-v3` | B / D | Büyük FPV kamerasında yan vidalar ve çıkıntılı lens. | [MD-09](#md-09) |
| 31 | FPV kamera | CaddieCam Badger 2 · `caddx-ratel-2` | A / C / F / G | Sabit kamera takılı/sökülü görünüm ve gimbal önceliği. | [GV-04](#gv-04) |
| 32 | FPV kamera | CaddieCam Midge · `caddx-ant` | E | Küçük FPV kamerada iki yan plaka, lens ve gövde arasında açıklık. | [MD-09](#md-09) |
| 33 | Alıcı | RadioWizard Nano 2.4GHz Receiver · `radiomaster-rp1-v2` | A / D / F / G | Alıcı anten ucu, kablo çıkışı ve pervane diski. | [MD-10](#md-10) |
| 34 | Alıcı | FrostSky Mini XS Receiver · `frsky-r-xsr` | B | Mini alıcının iki antenini ve raftaki okunabilirliğini incele. | [MD-09](#md-09) |
| 35 | Alıcı | WhiteGoat Wildfire Nano Receiver · `tbs-crossfire-nano-rx` | C / E | Küçük alıcının pil fişi ve E’de kart kenarıyla aralığı. | [MD-10](#md-10) |
| 36 | Bilgisayar | Blueberry Pi 5 · `raspberry-pi-5` | A | Pi 5 başlık ve port boşluğu. Tahmini kütle ve eksik boyutlar. | [VR-03](#vr-03) |
| 37 | Bilgisayar | GreenCore Jetstream Nano Super · `nvidia-jetson-orin-nano-super` | B / D | Jetson yüksekliği, soğutucu açıklığı ve tek örneğe dayalı tahmin. | [VR-03](#vr-03) |
| 38 | Bilgisayar | ModeMind VoxBrain 2 · `modalai-voxl-2` | C | VOXL 2 kart kalınlığı ve alt bağlantı. Diğer bilgisayarların tek kütle örneği. | [VR-06](#vr-06) |
| 39 | GNSS | HaloWorks StarFinder M10 · `holybro-m10-gps-v2` | A / F / G | M10 direk ayağı ile F’nin bataryası. Üst etiket. | [MD-01](#md-01) |
| 40 | GNSS | HaloWorks StarFinder M9N · `holybro-m9n-gps-v2` | C / D | M9N ve M10 aynı ebatta. İsim ve kablo çıkışı ayırt edilsin. | [MD-09](#md-09) |
| 41 | GNSS | HaloWorks StarFinder Micro M10 · `holybro-micro-m10-gps` | B | Micro M10 daha küçük. Direğin oranı ve etiket ölçeği. | [MD-09](#md-09) |
| 42 | Gimbal | SeeYonder Pocket 4K · `siyi-a8-mini` | B | A8 Mini üst plaka, damper ve kısa gövde. | [MD-06](#md-06) |
| 43 | Gimbal | SeeYonder Zoom 30X · `siyi-zr10` | A / D / G | ZR10 ray aralığı, kare plaka ve kurtarma görüntüsünde 4× sınır. | [MD-06](#md-06) |
| 44 | Gimbal | SeeYonder Zoom 180X · `siyi-zr30` | C | ZR30 dikey hacmi, 05’te 186 mm yükselme ve oyun içi zoom. | [GV-07](#gv-07) |
| 45 | LiDAR | OmniLidar 4D · `unitree-l2` | C / F | L2 kubbesi, F’de yükseltici ayaklar ve batarya kesişimi. | [MD-01](#md-01) |
| 46 | LiDAR | LiVista Dome 360 · `livox-mid-360` | B / D | MID-360 pencere, dönme ekseni ve üstte görüş açıklığı. | [MD-07](#md-07) |
| 47 | LiDAR | BeamWake PinPoint 12 · `benewake-tfmini-s` | A | TFmini-S iki gözün baktığı yön ve yükseltici üzerindeki konum. | [MD-07](#md-07) |

<a id="dagitim"></a>

## 9. Görevleri diğer modellere dağıtma

**57 kart** var. 2 P0, 24 P1, 27 P2 ve 4 P3. Bunlar plan kimlikleridir. GitHub’da açılmış 57 kayıt anlamına gelmez. Önce [#167](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/167) ve ilgili mevcut issue ile PR’ları kontrol edin. Rapor, [#166](https://github.com/GorkemLale/FlyZone-TwinResQ/pull/166) dahil çalışma sürümünü inceler. Birleştirilmemiş kod güncel `main` dalında yoksa görev tabanını proje yöneticisiyle eşleştirin.

| Sıra | Birbirinden ayrılabilen işler | Tamamlanma koşulu |
| --- | --- | --- |
| **1. Oturumu koru** | Dev B GR-01, Dev A UC-01. Üçüncü kişi salt okunur MD-01/03 ölçümlerini tekrarlayabilir. | Hızlı raf seçimi 10 tekrarda kilitlenmez. Duraklatılan iki görevde de girişler sahneye geçmez. |
| **2. Kurulumu koru** | Garajda GR-02 → GR-03 → GR-04. Uçuşta UC-02 → UC-03. Görevlerde GV-01 → GV-02. | A iki tur, E ve F gövde değişimi, G parkuru, iniş sınırları geçer. |
| **3. Montaj uyumunu ölç** | Geometri sorumlusu MD-01 → MD-02 → MD-04, sonra MD-03 → MD-05. Veri sorumlusu VR-06 → VR-03. Arayüz sorumlusu GR-05 → GR-06 → GR-07 → GR-08. | Hatalı ve geçerli setler ayrılır. Dosyası ortak olan veri/arayüz değişikliklerini sırala. Yeni uyumluluk kuralı öncesi ölçü ve ürün onayı alınır. |
| **4. Görevleri netleştir** | Kurallar VR-01 → VR-02 → VR-04 → VR-05. Görevler GV-03 → GV-04 → GV-05 → GV-06 → GV-07 → GV-08. Ayarlar UI-02 → UI-03. | Kamera seçimi ve yardım metinleri tutarlı, C/D engelli, E/G çalışır. Onaylanan kural değişimleri iki uygulamada aynı sonucu verir. |
| **5. Görüntü ve öğretim** | MD-06 → MD-07 → MD-08 → MD-09 → MD-10 → MD-11 ve GR-09. Saha GV-09 → GV-10. UI-01, UI-05, UI-06, ardından UI-04. Uçuş UC-04 → UC-05 → UC-06 → UC-07. | Aynı sahne, mesh önbelleği veya dil dosyasını etkileyen iki işi eşzamanlı yazmayın. Üç dilde 720p denemesi ve önce/sonra görselleri hazır. |
| **6. Teslim** | QA-04 her turdaki testleri izler. QA-01 → QA-02 ve QA-03 hedef makinede yapılır. EK-01–04 ayrı karar bekler. | Windows’ta iki görevi klavyeyle başka biri tamamlar. Kalan risk ve ölçümler kayıtlıdır. İnsan görsel kaliteyi ve uçuş hissini onaylar. |

### Tek görev için kopyalanabilir talimat

> Önce `AGENTS.md` ve `docs/PROJECT_BRIEF.md` dosyalarını oku. `docs/DEMO_QA_PLAN.md` içinden yalnız **[kart kimliği]** görevini al. Atanmış GitHub kaydın **[#numara]**, çalışma tabanın **[dal veya commit]**. Bağımlılıkları ve aynı dosyada açık işleri kontrol et. Belirtilen set ve tuşlarla bulguyu güncel sürümde tekrar et. Aday bulgu doğrulanmazsa gözlemi ve testi raporla. Kabul ölçütlerini karşılayan en küçük değişikliği yap. Teste önceki hatayı yakalayan bir örnek ekle. PR’da set, adımlar, önce/sonra kanıtı, test sonuçları, kalan riskler ve `Closes #numara` yer alsın. Başka görevi aynı PR’a katma. Birleştirme insanda.

### Çalışma kuralları ve kontrol noktaları

- Her iş için tek issue, kabul ölçütleri, doğru `agent:*` etiketi, ayrı dal ve worktree kullanın. Atanmış işi çoğaltmayın. Özellikle kablo işi #121 ve APM işi #156’nın güncel sahibini kontrol edin. Öncelik, uçuş hissi, varsayılan fren, kamera zorunluluğu, sonuç ekranındaki motorlar ve yeni özellikleri insan kararlaştırır.
- Unity 6000.3.30f1 ve mevcut paketleri koruyun. Sahne sahibinin üretim betiğini kullanın. `.unity`, `.prefab`, `.asset`, `.mat` ve `.meta` dosyalarını elle düzenlemeyin. Geometri değişirse mesh önbellek anahtarını yenileyin, Unity üzerinden tekrar üretin, ikinci üretimde fark kalmadığını ve oluşturulan meta dosyalarını kontrol edin.
- Hangar, Missions ve UI uçuşa yalnız `Core` arayüzleriyle bağlanır. Uçuş ayarları `DroneConfig` içinde kalır. Yeni davranışlara EditMode testi, görsel değişikliklere 720p önce/sonra kanıtı ekleyin. Gerçek donanım değerlerini tahminle doldurmayın.
- Unity kapalıyken `tools/compile-check.sh` ve `tools/run-tests.sh` çalıştırın. Web değiştiyse `web/` içinde `npm run typecheck`, `npm run lint`, `npm test` ve `npm run build` çalıştırın. İlgili kartın oyun denemesini ayrıca yapın.
- **Bu incelemenin kontrol sonucu** — `tools/run-tests.sh` ile 658/658 EditMode, `web/` altında `npm test` ile 94/94 test geçti. Deneme araçları geçiciydi. Plan ve oyun içi kanıt görüntüleri dışında ürün kodu değişmedi. Windows paketi, fiziksel cihazlar ve dışarıdan bir oyuncunun yardımsız turu açık doğrulamalardır.
