# Merkezi Enerji PLC register haritası

Kaynaklar: `plc register.csv` (açıklamalar), `analizör.pdf` (ladder programı, 13 ağ), HMI ekran görüntüsü (ondalıklar).
HMI makrosu dosyalar arasında yoktu.

## Adres düzeni

Elektrik sayaçları `taban + 4 × i`, diğerleri `taban + adım × i`.

| i | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|---|
| Makine | Feldspat | Kuvars 1 | Kuvars 2 | Loesche | Kurutma | Yedek 1 | Yedek 2 | Kırıcı | Mikronize |

| Elektrik | Taban | | Gaz (i = 0-6, adım 2) | Taban |
|---|---|---|---|---|
| Sayaç toplamı | D21000 | | Sayaç toplamı | D20000 |
| Bu ay | D21100 | | Bu ay | D20100 |
| Bugün | D21300 | | Bugün | D20300 |
| Bu saat | D21400 | | Bu saat | D20400 |
| Son başlatmadan beri | D21500 | | Son başlatmadan beri | D20500 |
| Önceki çalışma | D21600 | | Önceki çalışma | D20600 |
| Önceki ay | D21700 | | Önceki ay | D20700 |
| Önceki gün | D21800 | | Önceki gün | D20800 |
| Önceki saat | D21900 (CSV'de yok) | | Önceki saat | D20900 |

| Anlık | Adres |
|---|---|
| Çalışıyor biti | M0 + 2i |
| Faz akımları L1-L3 | D1000 + 6i (+0, +2, +4) |
| Faz gerilimleri L1-L3 | D2000 + 6i (+0, +2, +4) |
| Ortalama akım | D3000 + 2i |
| Çalışma akım eşiği | D23000 + 2i |

| Fabrika toplamı | Toplam | Bu ay | Bugün | Önceki ay | Önceki gün |
|---|---|---|---|---|---|
| Elektrik | D150 | D152 | D154 | D162 | D164 |
| Gaz | D50 | D52 | D54 | D62 | D64 |

## Programdan kesinleşenler

- Bütün ölçümler 32 bit tam sayıdır (`D+`, `D-`, `DMOV`). FLOAT kullanılmıyor.
- Elektrik adresleri 4 word aralıklı, ama program yalnızca ilk 2 word'ü kullanıyor.
- Gaz pulse katsayısı: Feldspat, Kuvars 1, Kuvars 2 için +1; Loesche, Kurutma ve yedekler için +10.
- Çalışıyor biti makine PLC'sinden gelmez. Ortalama akım eşiği 10 saniye aşınca açılır, altına inince hemen kapanır.
- "Son çalışma" değeri makine durunca donmaz; son başlatmadan bu yana sayaç farkıdır.
- "Son saat/gün/ay" kayan pencere değil, içinde bulunulan takvim dönemidir.

## Dokümanla çelişen noktalar

| Konu | Durum | Sonuç |
|---|---|---|
| Haftalık tüketim | D21200 adı CSV'de var ama program hiç yazmıyor; gazda haftalık register yok | PC'de sayaçtan hesaplanacak |
| Anlık güç (kW) | Hiçbir register yok. D150 "ToplamKw" aslında toplam kWh | Analizörden okunmalı veya kWh artışından türetilmeli |
| Makine adı | Ana HMI ekranında 7. makine "BİSKÜVİ", diğer yerlerde "MİKRONİZE" | Mikronize kabul edildi |

## Riskler

1. **Sayaç taşması.** Ölçek 0,001 kWh ise işaretli 32 bit sayaç 2.147.483 kWh'te negatife döner. Ortalama 300 kW çeken
   makinede yaklaşık 300 gün eder; D150 fabrika toplamında daha erken olur. Farklar taşmada doğru kalır, toplam gösterimi bozulur.
   Faz 2'de ham değer, Faz 7'de fark hesabı bunu ele alacak.
2. **Saat kaynağı.** Dönem geçişleri D10000-D10006'ya bakıyor, fakat bu programda bu adreslere yazan satır yok.
   HMI yazıyorsa HMI kapalıyken gün ve ay dönmez.
3. **Sayaç kalibrasyonu.** HMI'daki Kalibrasyon ekranı gaz sayacı alanı içeriyor. Elle değiştirilirse günlük ve aylık değerler
   sıçrar; PC tarafı bunu tüketim saymamalı.
4. **Kayıp pulse.** PLC STOP'tayken gaz pulse'ları sayılmaz.

## Sahada doğrulanacaklar

- [ ] Ölçekler HMI ondalıklarından çıkarıldı: kWh 0,001, gaz 0,1 m³, akım ve gerilim 0,1
- [ ] Word sırası: düşük word önce varsayıldı (Delta alışılmış düzeni)
- [ ] Modbus adresleri: AS serisinde D0 = 0x0000, M0 = 0x0000 (coil) varsayıldı
- [x] Merkezi PLC: Delta AS, 192.168.1.25:502, istasyon 1 (HMI ayarından)
- [ ] Makine PLC'leri Siemens S7-1200 (1211, 1214). Bildirilen IP'ler: Loesche .27, Kurutma .29, Kuvars 1 .31, Kuvars 2 .33. Feldspat, Kırıcı, Mikronize bekleniyor
- [ ] HMI'daki KURUTMAENT bağlantısı 192.168.1.51:502, istasyon 247 (Modbus TCP): hangi cihaz olduğu doğrulanacak, makine PLC'sinden farklı görünüyor
- [ ] Makine PLC'lerindeki çalışma ve proses adresleri
- [ ] D21000, D1000 ve D2000 alanlarını kimin yazdığı (data exchange, HMI makrosu)
- [ ] Analizör marka ve modeli, kW register'ı
