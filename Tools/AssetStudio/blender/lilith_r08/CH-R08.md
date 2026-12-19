# CH-R08 · Lilith araştırma adayı

Yalnız yerel araştırma. Tripo Pro kullanıcısı varsayılan Private ayarını teyit etti. Üretilen modelin MCP kaydında görünürlük alanı yok. Ticari kullanım ve canlı değişim onaylanmadı. Ham dosyalar, model kimlikleri ve teknik ölçümler yerel CH-R08 paketindedir. Erişim bağlantılarını kaydetmeyin.

## Yerel tekrar

Bu betikler ücretli işlem başlatmaz. CH-R07 ile aynı [izole laboratuvar](../lilith_r07/CH-R07.md) ve Python ortamını kullanır. Ek olarak CH-R08 için hazırlanmış arşiv kökünde `raw/Lilith.glb`, `raw/Lilith.fbx`, `manifest.json` ve boş `work` klasörü gerekir. CH-R07 klasörü aynı üst dizinde durur. İşlemden önce özgün dosya özetlerini manifestle karşılaştırın. Farklı bir pozu bu kesitlere vermeyin.

1. `maps.py OUT` gömülü GLB dokularını çıkarır ve 4K ORM/MRA kopyalarını hazırlar. Kaynak GLB Meshopt sıkıştırmalıdır. Blender geometriyi gömülü FBX’ten okur.
2. Blender 5.3.1 ile `inspect_mesh.py` çalıştırın. Ardından sistem Python’ıyla `pose.py OUT` çalıştırın. Bağlı kesitler, omuz geçişleri ve hançer ayrımları bu modele özgüdür.
3. Blender ile `model.py` çalıştırın. İki Blender adımı da depo kökünden `py -3 <isolated-test.py> --log <yeni.log> --cwd <depo> --timeout 280 -- <blender.exe> -b --factory-startup -t 8 --python-exit-code 1 -P <betik> -- OUT` kullanır. Çıktıyı yeni bir klasörde üretin.
4. CH-R07 altındaki `verify_glb.py OUT --repair` ve ardından `verify_glb.py OUT` ile sadece türevleri doğrulayın. Aynı klasördeki `run_lab.py OUT/raw OUT LAB --r08` izole kopyada geçici inceleme yapar. LAB gerçek proje olamaz. Önceki unity çıktı klasörü korunur ve üzerine yazılmaz.
5. `video.py OUT` CH-R07 altındadır. İnceleme sonrası OUT içinde Türkçe Rapor.md hazırlayın. CH-R08 altındaki `gallery.py OUT` ve `package.py OUT` galeri ve yerel ZIP üretir. Betikleri Python 3.11+ ile doğrulamalar açık şekilde çalıştırın.

## Sınırlar

Ortak Human.rig, Generic klip örneklemesi, ayrı silah yuvaları ve çalışma anında oluşturulan Humanoid avatar için ayrı kontroller vardır. Avatar testi Humanoid klip aktarımını kanıtlamaz. Saç ve kumaş yardımcı kemiklerle sürülür. Parmaklar sabit kavrama kullanır. Sınıf S için geometri korunur. Bu bir nihai performans bütçesi veya retopoloji onayı değildir.
Yüz ağının büyütülmüş karşılaştırması için gallery.py öncesinde wire.py OUT çalıştırın.
