# Project instructions: TempoBlade

Görevle ilgili kaynaklardan başla, mevcut mimariyi ve kullanıcı değişikliklerini koru.
Yalnız hızlı, yerel ve hedefli doğrulama yap; çalıştırılmayan kontrolleri belirt.
Kullanıcı istemedikçe commit/push veya harici mutation yapma.

## Critical rules

- `combat-contracts` (`Assets/_Project/Scripts/Combat/**`, error): Preserve common damage/parry/deflect interfaces and physics query semantics across player, enemies and projectiles.
- `data-driven-content` (`Assets/_Project/Scripts/ScriptableObjects_Data/**`, error): Keep content variation in existing ScriptableObject contracts and preserve prefab/asset identities and references.
- `run-persistent-state-separation` (`Assets/_Project/Scripts/Managers/**`, error): Preserve run-local state ownership separately from persistent wallet/progression and save state.
- `save-legacy-compatibility` (`Assets/_Project/Scripts/Managers/SaveManager.cs`, error): Preserve supported existing save fields and progression compatibility; verify migration/round-trip behavior for persistence changes.
- `unity-editor-safe-setup` (`Assets/_Project/Scripts/Editor/**`, error): Use repeatable duplicate-safe Undo-supported setup tools; do not silently save scenes or change project packages/settings.

## Kullanıcı kuralları

- 2026-12-09: Kaldırılan eski 2D prototip varlıklarının yerine görsel çizme; kullanılmayacaklar, doğrudan sil. Kaynak: `C:\AvenoxBrain\knowledge\concepts\tempoblade-kaynak-kod-inceleme-cozumleri-20261208.md`.
- 2026-12-03: Hub ve her çevre, görüntü kalitesi ve tema bakımından savaş odalarıyla aynı olur; hiçbir zaman unutulmaz. Kaynak: `C:\AvenoxBrain\knowledge\concepts\tempoblade-astral-fracture-ve-asset-studio.md`.
- 2026-11-27: Görsel efektler göze sokulmasın; düşük tempoda efekt yok ya da çok hafif, yorucu ekran efektleri (titreşim, gren, tarama çizgisi, renk ayrışması) kısık, yeni efekt kısık başlasın. Sürekli ama hafif astral çevre efektleri serbesttir; ayrıntıda `Docs/ArtBible/AstralFracture/ART_BIBLE.md` bölüm 10 geçerlidir. Kaynak: `C:\AvenoxBrain\knowledge\concepts\tempoblade-proje-durumu.md`.

## Mimari rehber

Unity'siz derleme komutları, sistem mimarisi, bilinen tuzaklar ve sanat yönü `CLAUDE.md` dosyasındadır. Claude Code onu kendisi yükler; Codex işe başlamadan görevle ilgili bölümünü okusun.
