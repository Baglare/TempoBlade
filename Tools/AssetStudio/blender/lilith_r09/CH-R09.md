# CH-R09 · Lilith çalışma zamanı pilotu

Bu araçlar yerel girdilerle çalışır. Ağ çağrısı ve ücretli yeniden deneme içermez. Büyük dosyalar ve model kimlikleri Git dışında kalır. CH-R08 ham kaynak estetik referanstır. Canlı katalog ve prefab için kabul verilmedi.

## Kaynak ve haklar

Kullanıcı CH-R08 üretildiğinde Pro üyeliğinin aktif olduğunu bildirdi. [MCP kılavuzu](https://www.tripo3d.ai/tr/product-doc/studio/mcp/mcp-guide) MCP çıktılarının varsayılan görünürlüğünü Private olarak tanımlıyor. Tekil görünürlük alanı okunamadı. [Ticari kullanım](https://www.tripo3d.ai/tr/help/privacy-policy/how-to-use-tripo-models-commercially) ve [koşullar](https://www.tripo3d.ai/terms) ücretli içerik için dayanak. Önceki ücretsiz modeller bu kararın dışında kalır. Üretim ve lisans manifestleri yerel arşivde.

## Yeniden üretim

CH-R07 ve CH-R08 ile aynı izole çalıştırıcı, Blender 5.3.1, Python 3.11+, NumPy, SciPy, Pillow, FFmpeg ve Unity 6000.6.5f1 kopyası gerekir. Python doğrulamalarını kapatmayın. Komutlarda R7, R8, R9 sırasıyla Tools/AssetStudio/blender altındaki lilith_r07, lilith_r08 ve lilith_r09 klasörlerini ifade eder.

1. Yeni bir çalışma kökünde CH-R08 ve CH-R09 kardeş dizinler olsun. OUT = yeni CH-R09 klasörü. OUT/work ve OUT/raw oluşturun. CH-R08 manifestindeki SHA-256 eşleşmesini doğrulayıp raw/Lilith.fbx kopyasını OUT/raw içine alın. İndirilen P2 dosyaları p.fbx ve p.glb, Mixamo rig çıktısı rig.fbx, production.json ve license.json OUT içinde olmalı. İmzalı URL kaydetmeyin.
2. Blender adımları için CH-R08.md içindeki ayrı masaüstü komutunu kullanın. Önce R8/inspect_mesh.py, sonra sistem Python ile R8/pose.py OUT ve R8/maps.py OUT --p2 çalışır. Model kesitleri bu poza özeldir.
3. Blender'da sırayla R9/inspect_tripo.py, reduce.py, compare.py ve aligned.py çalıştırın. Her biri son argüman olarak OUT alır. Ölçümler metre ölçeğine uyarlanmış kabuk örneklerinden en yakın üçgene tek yönlü uzaklıklardır. Yüz ve saç kutuları yaklaşık bölgelerdir. Bağ sonrası kaliteyi tek başına ölçmez.
4. Sistem Python ile R9/transfer.py OUT, Blender ile R8/model.py -- --runtime OUT kullanın. R7/verify_glb.py OUT --repair --runtime yalnız işaretli türevlerde çalışır. Ardından R7/verify_glb.py OUT ile doğrulayın.
5. R7/run_lab.py CH-R08/raw OUT LAB --r09 komutunda LAB ayrı ürün ve kayıt alanı kullanan kilitsiz fiziksel Unity kopyasıdır. Araç ilk koşudan kalan unity dizinine yazmaz. Aynı sahnede 8 ısınma ve 24 ölçüm karesi alır. Sonra Generic klibi bir sürücüde oynatır ve HumanPoseHandler ile hedefe taşır. Video için yalnız inceleme kökünün yönü ayarlanır. Tripo aynı kas verisini klip başına bir karede alır.
6. R7/video.py OUT çalıştırın. Rapor.md değerlendirmesini OUT içine koyup R9/deliver.py OUT çalıştırın. HTML ve ZIP girişlerini doğrulayın. Çıktılar var olan teslimin üzerine yazılabileceğinden ayrı çalışma kökü kullanın.

## Sınırlar

Klip aktarımı çalışma anında ölçülür. FBX içine animasyon gömülmez. Unity için MRA, Blender ve GLB için ORM kullanılır. Materyal sınıfları renk maskelerinden yaklaşık ayrılır. Parmaklar sabit tutuşta kalır. Dinamik saç ve kumaş hareketi inceleme sürücüsündedir. Yeni fizik sistemi eklenmedi. Ayrı Windows build ve uzun süreli performans doğrulaması yok.
