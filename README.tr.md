[English](README.md) | **Türkçe**

![agent-fanout-lab](docs/banner.png)

# agent-fanout-lab

Tek ajan mı, yoksa 3, 5 ya da 10 paralel işçiyle çalışan bir koordinatör mü? Bu repo ikisini basit ve karmaşık bir işte süre, maliyet ve doğrulukla ölçüyor.

- **Basit iş:** 60 Türkçe müşteri mesajını etiketlemek (kategori, tutar, acil mi). Her mesaj diğerlerinden bağımsız.
- **Karmaşık iş:** İçine 20 hata konmuş 13 dosyalık bir C# ödeme modülünü incelemek. 10 hata tek dosyaya bakınca görülüyor. Diğer 10'u ancak iki dosya birlikte okununca ortaya çıkıyor: örneğin bir dosya lira gönderiyor, öbürü kuruş bekliyor.

Koordinatör işi böler, işçiler paralel çalışır, koordinatör sonuçları birleştirir. İncelemede ikinci bir bölme şekli de var: her işçiye modülün **sözleşme özeti** de veriliyor (public tanımlar, sabitler ve açıklamalar, metot gövdeleri yok).

![Koordinatör ve paralel işçiler](docs/arch.png)

Yazı: [Tek ajan mı, on ajan mı?](https://cahitarslan.com/blog/tek-ajan-mi-on-ajan-mi/) Her bölmenin dosyalar arasındaki bağları nasıl kopardığını gösteren interaktif bir bölüm de var.

## Sonuçlar

Claude Haiku 5.5 her ayarı 5 kez, Claude Sonnet 5.5 3 kez çalıştırdı. 64 koşu, 349 model çağrısı, liste fiyatıyla 0,92 dolar.

- **Bağımsız işte paralellik kazandırıyor:** 10 işçi 60 mesajı 2,7 kat hızlı etiketliyor, doğruluk aynı, maliyet 1,7 kat.
- **Bağımlı işte bölmek bağlamı kaybettiriyor:** dosyalar arası hatalar 10 üzerinden 8,4'ten 4,8'e düşüyor. Sözleşme özeti paylaşınca 9,2 ile 10 arasına çıkıyor.
- **Koordinatör darboğaz:** işçiler yaklaşık 7 saniyede bitiriyor, model ile yapılan birleştirme 6 ile 13 saniye daha sürüyor.

![Bulunan dosyalar arası hatalar](docs/cross.png)

Ham veriler [`results/`](results/) klasöründe. Çalıştırma komutları İngilizce README'de.

## Lisans

MIT
