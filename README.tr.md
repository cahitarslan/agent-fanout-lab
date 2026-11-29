[English](README.md) | **Türkçe**

# agent-fanout-lab

Tek ajan mı, yoksa 3, 5 ya da 10 paralel işçiyle çalışan bir koordinatör mü? Bu repo ikisini basit ve karmaşık bir işte süre, maliyet ve doğrulukla ölçüyor.

- **Basit iş:** 60 Türkçe müşteri mesajını etiketlemek (kategori, tutar, acil mi). Her mesaj diğerlerinden bağımsız.
- **Karmaşık iş:** İçine 20 hata konmuş 13 dosyalık bir C# ödeme modülünü incelemek. 10 hata tek dosyaya bakınca görülüyor. Diğer 10'u ancak iki dosya birlikte okununca ortaya çıkıyor: örneğin bir dosya lira gönderiyor, öbürü kuruş bekliyor.

Koordinatör işi böler, işçiler paralel çalışır, koordinatör sonuçları birleştirir. İncelemede ikinci bir bölme şekli de var: her işçiye modülün **sözleşme özeti** de veriliyor (public tanımlar, sabitler ve açıklamalar, metot gövdeleri yok).

Sonuçlar [`results/`](results/) klasöründe. Yazının bağlantısı buraya eklenecek.

## Çalıştırma

.NET 10 SDK ve bir Anthropic API anahtarı gerekir. Komutlar İngilizce README'de.

## Lisans

MIT
