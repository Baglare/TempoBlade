> Gemini Neon (gemini-4-neon-high) taslağı, 29 Kasım 2026. Salt okunur üretildi; öneridir, onaylı tasarım değildir. Paket P4/P6/P8 için başlangıç verisi.

# Combat V3 — Düşman Hamle Repertuvarı, Savunma Profilleri ve Teknik Plan Denge Notları

## 1. Arketip ve Elit Hamle Repertuvarı

> Not: Mevcut `EnemyMoveLibrary` hamle kimlikleri ve uyan sayıları korunmuş, V3 kurallarına aykırı eski hazırlık süreleri (`double2` 0.26→0.32, `feint_cut` 0.28→0.32, `chain2` 0.30→0.50, `chain3` 0.45→0.58) adil tabana çekilmiştir. Saldırı olmayan savunma duruşlarında ağırlık ve darbe alanları `—` olarak gösterilmiştir.

| Arketip | Hamle ID | Rol | Hazırlık (sn) | Etkin (sn) | Toparlanma (sn) | Darbe Erişimi | Atılma / Yaklaşma | Ağırlık | Parry | Gard | Clash | Kanlı Kabul | Zincir (Parry) | Zincir (Perfect) | Parry Gard Hasarı (N / P) | Parry Toparlanma (N / P sn) | İzleme Kesimi | Uyarı (Telegraph) |
|---|---|---|---:|---:|---:|---:|---:|---|---|---|---|---|---|---|---:|---:|---:|---|
| Melee | `slash` | basic | 0.42 | 0.16 | 0.55 | 2.2 | 0 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.55 / 0.95 | 0.50 | Sağ omuzdan kılıcı yatay geriye çeker, keskin metal sürtünmesiyle savurur (`slash_back` ile zincirlenebilir). |
| Melee | `slash_back` | chain step | 0.30 | 0.14 | 0.65 | 2.2 | 0 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.60 / 1.00 | 0.50 | `slash` bitişinde bileği çevirip soldan sağa kısa dönüş kesiği çıkarır. |
| Melee | `vertical_slash` (NEW) | basic | 0.46 | 0.16 | 0.65 | 2.1 | 0 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 22 / 50 | 0.55 / 0.95 | 0.45 | Kılıcı baş hizasına kaldırıp tek adımlık dikey iniş için kısa duraksar. |
| Melee | `lunge` | approach | 0.55 | 0.16 | 0.70 | 1.6 | 1.6 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.65 / 1.05 | 0.45 | Gövdeyi eğip kılıç ucunu öne hizalar, belirgin ileri kayma sesiyle saplar. |
| Melee | `basic_guard` (NEW) | defense | 0.12 | 1.10 | 0.25 | 0 | 0 | — | — | — | — | — | — | — | — | — | 0.80 | Kılıcı göğüs önünde çapraz tutarak basit blok duruşuna geçer. |
| Melee | `backstep` (NEW) | defense | 0.10 | 0.20 | 0.22 | 0 | 1.4 | — | — | — | — | — | — | — | — | — | 0.50 | Arka ayağı geriye atıp kısa geri sıçramayla yakın baskıdan çıkar. |
| Melee | `slow_punish` (NEW) | punish | 0.48 | 0.16 | 0.70 | 2.1 | 0.5 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.60 / 1.00 | 0.45 | Yalnız oyuncu görünür kilitteyken seçilir; iki elle kılıcı öne savuran yavaş karşılık darbesi. |
| Melee (Elit) | `disciplined_guard` (NEW) | defense | 0.10 | 1.50 | 0.20 | 0 | 0 | — | — | — | — | — | — | — | — | — | 0.85 | Zırh tıkırtısı ve net duruşla hafif spamı geri teptiren disiplinli blok açar. |
| Melee (Elit) | `guard_counter` (NEW) | punish | 0.38 | 0.14 | 0.60 | 2.1 | 0.6 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 45 | 0.55 / 0.90 | 0.45 | Yalnız oyuncu görünür kilitteyken (blok geri tepmesi sonrası) seçilir; bloktan doğrudan saplama çıkarır. |
| Melee (Elit) | `disciplined_overhead` (NEW) | chain step | 0.56 | 0.18 | 0.85 | 2.2 | 0.4 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 50 | 0.60 / 1.05 | 0.40 | `slash_back` veya `guard_counter` ardından baş üstünden ağır, tok sesli bitiriş indirir. |
| Duelist | `h_slash` | basic | 0.45 | 0.14 | 0.50 | 2.0 | 0 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 45 | 0.45 / 0.85 | 0.50 | Yan duruşta kılıcı kalçadan yatay geniş bir yayla savurmaya hazırlanır. |
| Duelist | `overhead` | basic | 0.70 | 0.16 | 0.90 | 2.1 | 0 | heavy | Hayır | Hayır | Evet | Evet | — | — | — | — | 0.40 | Savuşturulamaz işaret ve keskin ıslıkla kılıcı dikey baş üstüne kaldırır. |
| Duelist | `thrust` | approach | 0.50 | 0.14 | 0.60 | 2.4 | 1.2 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 45 | 0.50 / 0.90 | 0.40 | Omuzu geri çekip bıçağı dar bir hatta kilitler, ileri kayarak uzun saplama yapar. |
| Duelist | `delayed` | basic | 0.90 | 0.14 | 0.55 | 2.0 | 0 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 22 / 50 | 0.50 / 0.90 | 0.55 | Kılıcı geride uzun süre askıda tutup erken Parry'yi boşa düşürdükten sonra aniden savurur. |
| Duelist | `double` | basic | 0.40 | 0.14 | 0.20 | 2.0 | 0.3 | light | Evet | Evet | Evet | Evet | Evet | Hayır | 18 / 45 | 0.35 / 0.85 | 0.50 | Üçlü zincirin ilk adımı; hızlı sağdan sola kesikle tempoyu başlatır (`double2`'ye bağlanır). |
| Duelist | `double2` | chain step | 0.32 | 0.14 | 0.22 | 2.0 | 0.3 | light | Evet | Evet | Evet | Evet | Evet | Hayır | 18 / 45 | 0.35 / 0.85 | 0.45 | `double` bitiminde bileği çevirerek soldan sağa akıcı ikinci kesiği çıkarır (`double3`'e bağlanır). |
| Duelist | `double3` (NEW) | chain step | 0.42 | 0.14 | 0.75 | 2.1 | 0.5 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.60 / 1.00 | 0.40 | Üçlü zincirin son adımı; gövde dönüşüyle çapraz bitiriş kesiği indirir. |
| Duelist | `counter` | punish | 0.30 | 0.12 | 0.60 | 2.2 | 0.5 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 45 | 0.45 / 0.85 | 0.45 | Yalnız oyuncu görünür kilitteyken seçilir; savunma duruşundan anında çıkan teknik karşılık saplaması. |
| Duelist | `guard` | defense | 0.10 | 1.40 | 0.20 | 0 | 0 | — | — | — | — | — | — | — | — | — | 0.85 | Kılıcı göz hizasında açılı tutarak blok ve Parry'ye hazır teknik savunma duruşuna girer. |
| Duelist (Elit) | `feint` | basic | 0.60 | 0.14 | 0.30 | 2.0 | 0 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 45 | 0.45 / 0.85 | 0.45 | Baş üstü vuruş gibi başlayıp hazırlığın %30'unda (taahhütten önce) iptal ederek `feint_cut`'a döner. |
| Duelist (Elit) | `feint_cut` | chain step | 0.32 | 0.14 | 0.60 | 2.1 | 0.4 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 22 / 50 | 0.50 / 0.90 | 0.45 | `feint` iptalinin hemen ardından bilek kırıp alçak yatay kesik savurur. |
| Duelist (Elit) | `parry_stance` (NEW) | defense | 0.08 | 0.85 | 0.22 | 0 | 0 | — | — | — | — | — | — | — | — | — | 0.85 | Keskin metal tınısıyla kılıcı yan açıda indirir; aktif Parry ve Perfect Parry arar. |
| Duelist (Elit) | `parry_riposte_1` (NEW) | punish | 0.30 | 0.12 | 0.18 | 2.1 | 0.6 | light | Evet | Evet | Evet | Evet | Evet | Hayır | 18 / 45 | 0.35 / 0.85 | 0.40 | Yalnız oyuncu görünür kilitteyken (Parry sonrası) seçilir; kıvılcımlı hızlı saptırma kesiği (`parry_riposte_2`'ye bağlanır). |
| Duelist (Elit) | `parry_riposte_2` (NEW) | chain step | 0.34 | 0.14 | 0.65 | 2.3 | 0.8 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 24 / 55 | 0.55 / 0.95 | 0.40 | `parry_riposte_1` devamında omuz döndürerek ileri uzanan teknik bitiriş saplaması. |
| Warden | `shove` | basic | 0.35 | 0.12 | 0.50 | 1.3 | 0.3 | light | Evet | Evet | Hayır | Evet | Hayır | Hayır | 15 / 35 | 0.45 / 0.85 | 0.45 | Kalkanı göğse çekip kısa ve sert ileri itişle yakın saldırı baskısını böler. |
| Warden | `heavy_slash` (NEW) | basic | 0.62 | 0.18 | 0.85 | 2.0 | 0.3 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 50 | 0.60 / 1.05 | 0.40 | Kalkanı hafif yana açıp ağır silahı arkaya yükler, geniş çapraz kesik indirir. |
| Warden | `sweep` (NEW) | basic | 0.68 | 0.20 | 0.90 | 2.2 | 0 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 22 / 55 | 0.65 / 1.10 | 0.35 | Gövdeyi alçaltıp kalkan arkası ağır silahla ön 160° yayı süpürür. |
| Warden | `shield_charge` (NEW) | approach | 0.65 | 0.24 | 0.95 | 1.5 | 3.0 | heavy | Hayır | Hayır | Evet | Hayır | — | — | — | — | 0.35 | Savuşturulamaz işaret ve ağır adım gümbürtüsüyle kalkanı öne kilitleyip düz hatta hücum eder. |
| Warden | `punish` | punish | 0.60 | 0.16 | 0.90 | 1.6 | 0.3 | heavy | Hayır | Hayır | Evet | Hayır | — | — | — | — | 0.40 | Yalnız oyuncu görünür kilitteyken (kalkan geri tepmesi/gard kırılması sonrası) seçilir; yeri sarsan ağır ezme darbesi. |
| Warden | `shield_wall` (NEW) | defense | 0.15 | 1.80 | 0.30 | 0 | 0 | — | — | — | — | — | — | — | — | — | 0.70 | Ağır kalkanı ön sektöre kilitleyip yavaş dönüşle fiziksel yönlü koruma açar. |
| Warden (Elit) | `aegis_intercept` (NEW) | defense | 0.14 | 2.00 | 0.28 | 0 | 1.8 | — | — | — | — | — | — | — | — | — | 0.75 | Tehdit altındaki müttefik ile oyuncu arasına kayarak geniş kalkan duvarı kurar. |
| Warden (Elit) | `bulwark_bash` (NEW) | punish | 0.42 | 0.14 | 0.22 | 1.5 | 0.5 | normal | Evet | Evet | Hayır | Evet | Evet | Hayır | 18 / 45 | 0.45 / 0.90 | 0.40 | Yalnız oyuncu görünür kilitteyken seçilir; ağır kalkan çarpmasıyla denge bozup `bulwark_cleave`'e bağlar. |
| Warden (Elit) | `bulwark_cleave` (NEW) | chain step | 0.58 | 0.18 | 0.95 | 2.2 | 0.4 | heavy | Hayır | Hayır | Evet | Evet | — | — | — | — | 0.35 | `bulwark_bash` ardından savuşturulamaz parıltıyla geniş ağır süpürme indirir. |
| Assassin | `stab` | approach | 0.32 | 0.10 | 0.35 | 1.4 | 2.2 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 30 / 65 | 0.60 / 1.10 | 0.47 | Gizlilikten kısa silüet parlaması ve keskin bıçak fısıltısıyla belirip düz çizgide atılır. |
| Assassin | `flank_stab` | approach | 0.38 | 0.10 | 0.40 | 1.4 | 2.6 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 30 / 65 | 0.60 / 1.10 | 0.32 | Yandan kavis çizerek beliren silüet ve çift tıslama sesiyle arka açıdan atılır. |
| Assassin | `twin_slash_1` (NEW) | basic | 0.32 | 0.10 | 0.18 | 1.5 | 0.4 | light | Evet | Evet | Evet | Evet | Evet | Hayır | 22 / 55 | 0.45 / 0.95 | 0.45 | İki hançeri çapraz açıp yakın mesafeden sağ el kesiğiyle ikili saldırıyı başlatır. |
| Assassin | `twin_slash_2` (NEW) | chain step | 0.30 | 0.10 | 0.55 | 1.5 | 0.5 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 28 / 65 | 0.55 / 1.00 | 0.40 | `twin_slash_1` ardından sol hançerle ters çapraz bitiriş savurur. |
| Assassin | `smoke_sidestep` (NEW) | defense | 0.08 | 0.22 | 0.18 | 0 | 2.4 | — | — | — | — | — | — | — | — | — | 0.40 | Kısa duman izi bırakarak görünür yanal sıyrılmayla saldırı hattından çıkar. |
| Assassin | `execution_cut` (NEW) | punish | 0.30 | 0.10 | 0.50 | 1.6 | 1.4 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 60 | 0.55 / 1.00 | 0.40 | Yalnız oyuncu görünür kilitteyken seçilir; bıçak parıltısıyla hızlı cezalandırma atılması. |
| Assassin (Elit) | `phantom_feint` (NEW) | basic | 0.45 | 0.10 | 0.20 | 1.4 | 0.6 | light | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 60 | 0.50 / 1.00 | 0.40 | Sahte silüet bırakıp hazırlığın %35'inde yön değiştirerek `dash_chain_1`'e geçer. |
| Assassin (Elit) | `dash_chain_1` (NEW) | approach | 0.36 | 0.12 | 0.18 | 1.4 | 2.5 | light | Evet | Evet | Evet | Evet | Evet | Hayır | 25 / 60 | 0.45 / 1.00 | 0.40 | Atılma zinciri 1. adım; görünür silüetle çaprazdan süzülüp hızla geçer (`dash_chain_2`'ye bağlanır). |
| Assassin (Elit) | `dash_chain_2` (NEW) | chain step | 0.34 | 0.12 | 0.65 | 1.5 | 2.2 | normal | Evet | Evet | Evet | Evet | Hayır | Hayır | 30 / 65 | 0.60 / 1.10 | 0.35 | `dash_chain_1` bitiminde terse dönüp ikinci keskin atılmayla zinciri kapatır; Perfect Parry gizliliği bozar. |
| Berserker | `chain1` | basic | 0.50 | 0.16 | 0.12 | 2.2 | 0.5 | heavy | Evet | Evet | Evet | Evet | Evet | Hayır | 15 / 45 | 0.25 / 0.90 | 0.45 | Ağır silahı kükreyerek sağa yükler; normal Parry darbeyi saptırsa da zırhlı zincir sürer. |
| Berserker | `chain2` | chain step | 0.50 | 0.16 | 0.12 | 2.2 | 0.6 | heavy | Evet | Evet | Evet | Evet | Evet | Hayır | 18 / 50 | 0.25 / 0.95 | 0.40 | `chain1` momentumunu sol omuza taşıyıp ağır ters kesik savurur; normal Parry zinciri kesmez. |
| Berserker | `chain3` | chain step | 0.58 | 0.18 | 1.40 | 2.3 | 0.8 | heavy | Hayır | Hayır | Evet | Evet | — | — | — | — | 0.35 | Savuşturulamaz işaret ve çift elli yüklenmeyle ağır baş üstü bitiriş indirir; uzun toparlanma bırakır. |
| Berserker | `charge` | approach | 0.55 | 0.20 | 0.80 | 1.4 | 3.0 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 25 / 55 | 0.65 / 1.10 | 0.40 | Zırhlı omuz ve yere sürten silah kıvılcımıyla düz hatta 3.0 birim ileri hücum eder. |
| Berserker | `wide_sweep` (NEW) | basic | 0.62 | 0.20 | 0.85 | 2.5 | 0.4 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 50 | 0.60 / 1.05 | 0.35 | Gövdeyi geriye büküp ağır rüzgâr sesiyle geniş 180° yatay süpürme yapar. |
| Berserker | `leap_slam` (NEW) | approach | 0.75 | 0.16 | 1.05 | 2.2 | 3.5 | heavy | Hayır | Hayır | Hayır | Hayır | — | — | — | — | 0.30 | Çömelip havaya sıçrar; iniş çemberi zeminde belirir, savuşturulamaz alan darbesi indirir. |
| Berserker | `armored_counter` (NEW) | defense | 0.52 | 0.18 | 0.80 | 2.1 | 0.6 | heavy | Evet | Evet | Evet | Evet | Hayır | Hayır | 20 / 50 | 0.55 / 1.00 | 0.45 | Baskı eşiği dolduğunda gövde zırhlı parıltıyla sertleşir; darbeyi karşılayıp ağır ters kesik çıkarır. |
| Berserker | `crushing_punish` (NEW) | punish | 0.52 | 0.18 | 0.85 | 2.2 | 0.8 | heavy | Hayır | Hayır | Evet | Evet | — | — | — | — | 0.40 | Yalnız oyuncu görünür kilitteyken seçilir; çift elli savuşturulamaz ağır cezalandırma darbesi. |
| Berserker (Elit) | `rage_cleave_1` (NEW) | basic | 0.54 | 0.18 | 0.15 | 2.3 | 0.7 | heavy | Evet | Evet | Evet | Evet | Evet | Evet | 20 / 55 | 0.25 / 0.45 | 0.40 | Momentum öfkesiyle ağır sağ yarma; Perfect Parry yüksek gard hasarı (55) verip gücü azaltır, gard kırılmazsa zincir sürer. |
| Berserker (Elit) | `rage_cleave_2` (NEW) | chain step | 0.52 | 0.18 | 0.18 | 2.4 | 0.8 | heavy | Evet | Evet | Evet | Evet | Evet | Hayır | 22 / 60 | 0.30 / 1.00 | 0.35 | `rage_cleave_1` ardından hızlanan ağır ters yarma; normal Parry'ye dayanır ama Perfect Parry zinciri keser. |
| Berserker (Elit) | `rage_finisher` (NEW) | chain step | 0.64 | 0.20 | 1.25 | 2.6 | 1.0 | heavy | Hayır | Hayır | Evet | Evet | — | — | — | — | 0.30 | Öfke zincirinin doruğu; savuşturulamaz çift elli yarma, güçlü Clash veya zamanlı Dash gerektirir. |

---

## 2. Arketip Başına Savunma Profili

| Arketip | Savunma Okunabilirlik Eşiği | Kullanabileceği Savunmalar | Gard Kapasitesi | Denge Kapasitesi | Dönüş Hızı (der/sn — normal / toparlanma) | Parry Sonrası Karar Gecikmesi (N / P sn) |
|---|---:|---|---:|---:|---:|---:|
| Melee | 0.80 | Blok, geri adım | 70 | 60 | 220 / 90 | 0.45 / 0.70 |
| Melee (Elit) | 0.65 | Disiplinli blok | 95 | 80 | 240 / 100 | 0.38 / 0.60 |
| Duelist | 0.45 (0.75 üstü Perfect Parry) | Blok, Parry, Perfect Parry | 100 | 90 | 280 / 130 | 0.30 / 0.55 |
| Duelist (Elit) | 0.40 (0.68 üstü Perfect Parry) | Blok, Parry, Perfect Parry | 120 | 105 | 300 / 140 | 0.25 / 0.50 |
| Warden | 0.55 | Yönlü fiziksel kalkan bloğu | 150 | 130 | 130 (kalkanla 110) / 60 | 0.40 / 0.65 |
| Warden (Elit) | 0.50 | Yönlü kalkan bloğu, müttefik koruma bloğu | 180 | 155 | 145 (kalkanla 120) / 65 | 0.35 / 0.60 |
| Assassin | 0.60 | Sıyrılma | 65 | 55 | 340 / 150 | 0.35 / 0.65 |
| Assassin (Elit) | 0.52 | Sıyrılma (aldatmaca geçişli) | 80 | 70 | 360 / 160 | 0.30 / 0.55 |
| Berserker | 0.70 | Zırhlı karşılık | 90 | 150 | 170 / 75 | 0.30 / 0.60 |
| Berserker (Elit) | 0.62 | Zırhlı karşılık (momentum öfkesi) | 115 | 185 | 185 / 80 | 0.25 / 0.55 |

---

## 3. Teknik Plan Başlangıç Sayılarındaki Denge Kaygıları

1. **Parry hazırlık (0.06 sn) ve Perfect penceresi (ilk 0.07 sn) — Öneri: `0.02 sn` hazırlık, `0.18 sn` pencere, `0.09 sn` Perfect penceresi (`Dash+Parry` çarpanı `×0.85`).**  
   0.06 sn'lik hazırlık gecikmesi 0.30 sn'lik hafif saldırılara tepki vermeyi ağırlaştırırken Dash içinde `×0.8` çarpanı Perfect penceresini ~0.056 sn'ye (~3 kare) düşürüp birleşik eylemi güvenilmez kılar.

2. **Normal Parry sonrası bekleme (0.28 sn) ve yanlış yön cezası (0.90 sn) — Öneri: `boşa 0.75 sn / yanlış yön 0.60 sn / normal 0.18 sn / Perfect 0.04 sn`.**  
   Başarılı normal Parry sonrası 0.28 sn bekleme (+0.06 sn hazırlık = 0.34 sn), 0.30–0.32 sn hazırlıklı zincir adımlarını veya ardışık kalabalık saldırılarını normal Parry ile karşılamayı fiilen imkânsızlaştırır.

3. **Düşman Perfect Parry cezası (`saldırı 1.00, Parry/Gard 0.55, Dash 0.45, hareket ×0.3`) — Öneri: `saldırı 0.85, Parry/Gard 0.38, Dash 0.32, hareket ×0.45`.**  
   0.55 sn savunma ve 0.45 sn Dash kilidi kalabalık odalarda tek bir düşman Perfect Parry'sini çevre düşmanların kaçınılmaz ölüm cezasına çevirirken 0.32–0.38 sn hâlâ 0.30 sn'lik cezalandırma hamlesine garantili pencere bırakır.

4. **Oyuncu gard kırılma kilidi (`Parry/Gard 1.60 sn`) ve ağır darbe gard tüketimi (`50/100`) — Öneri: `Parry/Gard 1.00 sn, saldırı 0.45 sn`, ağır darbe tüketimi `42`.**  
   Yalnızca iki ağır darbede gardın kırılıp 1.60 sn boyunca tüm Parry ve Gard erişiminin kapanması karma/kalabalık karşılaşmalarda 3–4 düşman saldırı döngüsü boyunca savunmasız kalmaya yol açar.

5. **Kanlı Duruş (`%55 hasar azaltma, gard tüketimi ×1.3`) — Öneri: `%65 hasar azaltma, gard tüketimi ×1.10`.**  
   Hem hasarın %45'ini cana alıp hem normal garddan %30 fazla gard harcamak (ağır darbede 65 gard) Kanlı Duruş'u acil güvenlik seçeneği olarak işlevsiz bırakır.

6. **Kanlı Kabul normal sonucu (`hasarın %50'si alınır`) ve dar yarı açı (`45°`) — Öneri: normal Kanlı Kabul hasar alımı `%30–%35` (veya yarı açı `50°`).**  
   İnsan formundan daha dar savunma açısıyla (90° vs 110°) başarılmış normal Kanlı Kabul'de hâlâ %50 can hasarı almak, kalabalık odalarda İblis formunu orantısız biçimde cezalandırır.

7. **Dash dokunulmazlığı (`0.03 sn` başlangıç, `0.12 sn` dokunulmazlık) — Öneri: `0.02 sn` başlangıç, `0.16 sn` dokunulmazlık.**  
   0.12 sn'lik dokunulmazlık süresi 0.16–0.22 sn etkin pencereye sahip geniş süpürme ve hücum hamlelerinden geçerken oyuncunun hareket bitmeden hâlâ etkin alandan hasar almasına neden olur.

8. **Clash bantları (`ezici yenilgi < 0.65`) ve momentum etkisi (`puan başına %8`, en çok `±%24`) — Öneri: `yenilgi ≥ 0.60`, `ezici yenilgi < 0.55`, momentum puan başına `%10`.**  
   1.6–1.8 çarpışma güçlü ağır düşman hamleleri karşısında 1.0 tabanlı hafif/normal silahlar sıfır momentumda doğrudan 0.65 sınırının altına düşüp (0.56–0.62) anında ezici yenilgi kilidi yer.

9. **Duelist okunabilirlik eşiği (`0.45` Parry / `0.75` Perfect Parry) — Öneri: normal Duelist `0.55 / 0.82`, Elit Duelist `0.48 / 0.75`.**  
   0.45 eşiği tekdüze spam yapmayan oyuncunun standart 2–3 vuruşluk kombosunda bile tetiklenerek tasarımın özellikle kaçındığı "her üçüncü saldırıda otomatik Parry" hissini doğurabilir.

10. **Savunma Bütçesi tekrar sönümü (`6 sn'de bir basamak geri`) ve havuz (`24 + canlı düşman başına 3, boss +24`) — Öneri: `4.0 sn'de bir basamak geri`, havuz `36 + canlı düşman başına 4, boss +36`.**  
    6 sn'lik geri sönüm süresi düşmanların 2–3 sn'lik saldırı aralığından uzun olduğu için tekli düello ve uzun boss savaşlarında dürüst savunma oynayan oyuncu hızla `0.1` verim tabanına inip Tempo kıtlığı yaşar.
