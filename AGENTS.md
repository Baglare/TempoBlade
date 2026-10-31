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
