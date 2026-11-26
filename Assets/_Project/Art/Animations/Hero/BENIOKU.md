# Kahraman animasyonları

Mixamo'dan indirilen animasyon FBX'lerini bu klasöre koy.
`Scripts/Editor/HeroAnimationImporter.cs` buraya giren her FBX'i otomatik ayarlar:
Humanoid, kahramanın avatarı, malzemesiz; adında idle/run/walk/strafe/loop geçenler tekrarlı ve yerinde.

## Mixamo indirme ayarları (her animasyon için aynı)

- Format: **FBX for Unity (.fbx)**
- Skin: **Without Skin**
- Frames per Second: **30**
- Keyframe Reduction: **none**
- Hareketli animasyonlarda (run vb.) **In Place** kutusu işaretli

## Dosya adları

Dosyayı aşağıdaki adla kaydet (kod adları buna göre tanır):

| Dosya adı | Ne |
|---|---|
| `Hero_Idle.fbx` | Kılıçla bekleme |
| `Hero_Run.fbx` | Kılıçla koşu (In Place) |
| `Hero_Slash1.fbx` | Saldırı 1 (sağdan sola) |
| `Hero_Slash2.fbx` | Saldırı 2 (soldan sağa) |
| `Hero_Slash3.fbx` | Saldırı 3 (güçlü, kombo sonu) |
| `Hero_Dodge.fbx` | Takla / kaçınma |
| `Hero_Parry.fbx` | Kılıçla blok / savuşturma |
| `Hero_Hit.fbx` | Darbe alma |
| `Hero_Death.fbx` | Ölüm |
