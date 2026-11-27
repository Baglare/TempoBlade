## 2026-06-28 19:33:50 +03:00

- **Karar:** Kapsamlı dokümantasyon için kök dizinde `README.md` oluşturuldu.
- **Gerekçe:** Projeyi ilk açan biri için Unity sürümü, sahne akışı, klasör yapısı, ana sistemler ve içerik ekleme adımları tek giriş noktasında olmalı.
- **Not:** İçerik için mevcut kod, build ayarları, paket manifesti ve ScriptableObject/prefab yapısı esas alındı; sahne/prefab değişikliği yapılmadı.

## 2026-11-26

- **Karar:** Form sistemi (İnsan "Kırık Boynuz" / İblis "Kana Teslim") tasarımı `Docs/design/form-sistemi.md` olarak yazıldı.
- **Gerekçe:** Kayıt başına bir seçim, eylemlerin forma göre radikal ayrışması (İblis'te parry yerine Kanlı Kabul), forma bağlı T3 skill bölgeleri ve rotaya göre düşman tarafı kullanıcı tarafından onaylandı.
- **Not:** Kod yazılmadı; sayılar ilk öneri. Mevcut `FormOverlaySO` altyapısı T3 kapıları için kullanılacak.

## 2026-11-27

- **Karar (kullanıcı):** Rota bölümü: yankı bossu, ikinci seçim (diğer ebeveyni öldür/bırak), son boss = öbür form, rota başına 3 oda + boss. Kodlandı (`Docs/design/form-sistemi.md` 7b).
- **Karar (kullanıcı):** Yol haritasına yeni aşamalar eklendi: yapay zekâ gözden geçirmesi (moblar, oyuncuyu öğrenen ayna boss, genel savaş kuralları), hissiyat (parry, vuruş, hasar alma), ardından boss saldırıları; testler en sonda. Ayrıntı: `Docs/design/yol-haritasi.md`.
