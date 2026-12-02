# Cutie Pie – Giriş ekranı resim paketi

Onaylanan "Giriş (Shop) · v2 süslü" tasarımından çıkarıldı. Bütün PNG'lerin arka planı şeffaf, ölçüleri Unity'nin 1920x1080 referansına göre (katmanlar 2560x1440, yani net).

## Klasörler
- `katmanlar/01_gokyuzu.png`: Gökyüzü. Ekranın tamamını kaplar (Aspect Ratio Fitter → Envelope Parent).
- `bulutlar/bulut_1..6.png`: Şeker şeklindeki bulutlar, her biri ayrı. Gökyüzünün önünde, dükkânın arkasında durur.
- `katmanlar/02_kaldirim.png`: Kaldırım. Ekranın altına yapışık, yatayda ekran genişliğine esner.
- `katmanlar/03_dukkan.png`: Bina, çatı, tabela, vitrin, kapı ve aşçılı mutfak penceresi. Ortada durur, yüksekliğe göre ölçeklenir.
- `ui/`: Butonlar ve paneller (9-slice), daire butonlar ve ikonlar.
- `yerlesim.json`: Her parçanın ve her buton/yazının konumu (1920x1080 referansında, sol üst köşeden), yazı boyutları ve renkleri, 9-slice kenar değerleri.

## Resimde olmayanlar (Unity'de yazı olarak kalır)
- Tabela yazısı "Cutie Pie Pastanesi / Cutie Pie Bakery"
- Kapı levhası "AÇIK / OPEN"
- "2 pasta hazır" rozeti (sayı değişiyor)
- Üst bar, butonlar ve günlük hedef

Bunlar dil değişince değişsin ve dokunulabilsin diye resme gömülmedi. Font: Nunito (projede var).

## Sıra (arkadan öne)
1. Gökyüzü → 2. Bulutlar → 3. Kaldırım → 4. Dükkân → 5. Yazılar, butonlar, üst bar
