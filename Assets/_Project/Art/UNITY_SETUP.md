# Unity-yə salma qaydası (There is no Ghost)

> Ətraflı addım-addım bələdçi: [README.md](README.md)

## 1. Saxlamaq
- `.blend` = mənbə fayl (həmişə saxla, dəyişiklik bunda edilir).
- Unity-yə `.blend` yox, `export_for_unity.py` ilə çıxan `UnityExport/*.glb` fayllarını at.
- Oyunçu üçün `UnityExport/Player.fbx` (Humanoid, Idle/Walk/Run) və animasiyalı `Player.glb` çıxır.
- Blender-də dəyişəndən sonra skripti yenidən işlət, eyni adlı `.glb`/`.fbx`-i Unity-də əvəz et.
- Oyunçu animasiyaları `.blend`-dədir: `Player_Rig` sümüyündə 3 action (Idle, Walk, Run). Dəyişmək üçün `player_animations.py`-i işlət və sonra export et.

## 2. Unity qovluqları
Assets/Art/Map, Art/Van, Art/Characters, Art/Props, Art/Textures, Prefabs, Scripts, Editor

## 3. Import
1. Package Manager -> Add by name: `com.unity.cloud.gltfast`
2. `Map_House.glb`, `Van_*.glb`, `Prop_*.glb` -> Assets-ə at -> prefab olaraq səhnəyə çək.
3. Ev: Static (Contribute GI, Navigation, Occluder) işarələ. Collider üçün sadə kub/mesh collider, 259k üçbucaqlı mesh collider işlətmə.
4. Tor/yarpaq/ot materialları: Alpha Clip (Cutout) + Two-sided.
5. Mövcud materiallar glTFast shader-i ilə gəlir; URP/HDRP-yə uyğun versiyanı seç.

## 4. Oyunçu (Humanoid animasiya üçün FBX lazımdır)
- glTFast Humanoid Avatar yaratmır. Ona görə `export_for_unity.py` oyunçunu `UnityExport/Player.fbx` kimi çıxarır (21 sümük, 8 mesh, skin, 3 animasiya). `Player.glb`-də də eyni 3 animasiya var, amma glTFast rig-i Generic edir.
- FBX parametrləri (skriptdə hazırdır): Selected Objects, Armature+Mesh, Forward -Z, Up Y, Add Leaf Bones OFF, Bake Animation ON (hər action ayrı take), Colors None (vertex rəngi yoxdur), Path Mode Copy + Embed Textures (teksturalar FBX-in içindədir).
- Oyunçu mesh-lərində 2 UV kanalı var: `UVMap` (material) və `ClothMax` (paltar maskası). Vertex rəngi yoxdur.
- Unity: `Player.fbx` -> Rig -> Animation Type **Humanoid** -> Configure (sümüklər adla tanınır: Hips, Spine, Chest, Neck, Head, Left/RightShoulder, UpperArm, LowerArm, Hand, UpperLeg, LowerLeg, Foot, Toes; qalanını əl ilə bağla).
- Animation tab -> 3 take: **Idle** (4.0 s), **Walk** (1.33 s), **Run** (0.83 s). Hərəsi 24 fps, dövrəvi (loop), yerində (root motion yoxdur) - Loop Time işarələ, köçürməni kodda/Animator-da et.
- Animator: Idle -> Walk -> Run keçidləri (parametr: sürət). Keçidlərdə Has Exit Time söndür, transition 0.1-0.15 s.
- Paltar: `Player_Robe_Cloth`-a Cloth komponenti, bədənə Capsule Collider-lar. Max distance üçün: `ClothFromVertexColor.cs` faylını `Assets/Editor/`-ə qoy, Read/Write ✓ et, `Player_Robe_Cloth`-u seç, menyu `Tools/Cloth/Apply max distance from vertex color` (2-ci UV kanalı `ClothMax`: X=0 sancılmış, X=1 sərbəst; maxDistance = X × 0.35 m). `Player_Robe_Cloth` artıq sümüklərə görə də skin olunub, ona görə animasiyalar paltarsız da işləyir.
- Sarğı/ayaqqabı/barmaqlar sümüklərə (LowerArm, Foot, Hand) bağlıdır; ayrıca skin lazım deyil.
- Animasiyanı dəyişmək: `.blend`-də `player_animations.py`-i işlət (Idle/Walk/Run action-larını yenidən qurur), sonra `export_for_unity.py`-i işlət. Orijinal fayl `ThereIsNoGhost_AssetPack_fixed.backup.blend`, son dəyişikliklərdən əvvəlki fayl `ThereIsNoGhost_AssetPack_fixed.before_reexport.blend` kimi saxlanılıb.

## 5. Interaktiv əşyalar
Prefab -> Layer `Interactable` -> outline shader (ağ: inventar, sarı: cib). Outline modeldə yoxdur.

## 6. Şəffaflıq, performans
- Teksturalar: Compression High Quality, Max Size 2048 (ev) / 1024 (əşya), Generate Mip Maps.
- Ev bir "Static" qrup, oyunçu/ruh dinamik. Lightmap bake + Light Probe Group (personajlar üçün).

## 7. İşıqlandırma halları (oxunaqlıq vs qorxu)
Başlanğıc dəyərlər (Unity-də öz gözünlə dəqiqləşdir, test olunmayıb):
- **İşıqlar YANIQ:** hər otaqda 1–2 isti (2200–2700K) Point Light, Range 5–7 m, Intensity orta. Yollar, qapılar, pilləkən oxunmalıdır. Döşəmə və qapı çərçivəsi tam qara olmasın (ambient çox aşağı yox, 0-dan yuxarı). Qaranlıq küncləri vignette və kölgə ilə saxla.
- **İşıqlar SÖNÜB:** yalnız fənər (Spot, ~35–45°, Range 8–10 m), pəncərədən zəif soyuq ay işığı, uzaqda tək qırmızı nöqtə. Oyunçu fənərlə yolunu görməlidir.
- Keçid: `LightFlicker.cs` ilə lampa 1–2 saniyə titrəsin, sonra sönsün (ruh fazası/işıq sönməsi siqnalı).
- Qayda: qorxu qaranlığın özündən yox, nəyi göstərib nəyi gizlətməkdən gəlir. Oyunçu yolunu görür, amma küncə baxanda əmin ola bilmir.
