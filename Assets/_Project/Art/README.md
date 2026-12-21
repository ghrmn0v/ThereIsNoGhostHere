# There is no Ghost — Unity-yə tam quraşdırma bələdçisi

Bu fayl `UnityExport/` qovluğundakı (bu repoda `Assets/_Project/Art/`) faylları Unity layihəsinə necə əlavə etməyi addım-addım izah edir.

> **Bu repo üçün qeyd:** Bütün fayllar artıq `Assets/_Project/Art/` qovluğundadır: `Map/`, `Van/`, `Characters/`, `Props/`, `Scripts/`, `Editor/` (və mənbə fayllar `Source/`). Aşağıdakı "Addım 1"dəki köçürmə addımını bu repoda etmək lazım deyil.

> **Vacib qeyd:** Bu bələdçi Blender faylı, export skriptləri və ixrac olunmuş faylların yoxlanması əsasında yazılıb. Bu maşında Unity quraşdırılmayıb, ona görə heç bir addım Unity-də sınanmayıb. Rəqəmlər (işıq intensivliyi, sürət, cloth dəyərləri) başlanğıc dəyərləridir; öz səhnəndə baxıb dəqiqləşdir.

Qısa variant üçün `UNITY_SETUP.md` faylına bax.

---

## 1. Fayl siyahısı

Bütün fayllar `UnityExport/` qovluğundadır. Vahid metrdir (1 Unity unit = 1 m), oxlar Y-up-dur (glTF/FBX standartı).

| Fayl | Nədir | Ölçü | Tərkib |
|---|---|---|---|
| `Map_House.glb` | Ev + giriş dekoru (ölü bitkilər) | 62.6 MB | 80 mesh, 55 material, 38 tekstura, 259 807 üçbucaq |
| `Van_Exterior.glb` | Furqonun xarici hissəsi | 0.94 MB | 263 mesh, 34 material, 4 tekstura |
| `Van_Interior.glb` | Furqonun içi (yığılmış) | 0.94 MB | 18 mesh, 54 material, 6 tekstura |
| `Player.fbx` | Oyunçu, Humanoid animasiya üçün | 4.18 MB | 8 mesh, 21 sümük, 2 material, 4 tekstura (faylın içində), 2 UV kanalı, 3 take: Idle / Walk / Run |
| `Player.glb` | Oyunçu, animasiyalı glTF | 3.57 MB | 8 mesh, 3 material, 3 tekstura, 2 UV kanalı, 3 animasiya: Idle / Run / Walk |
| `Ritual_Circle.glb` | Ritual dairəsi + işıqlı rune | 0.10 MB | 2 mesh, 2 material (rune emissiv) |
| `Item_*.glb` (17 fayl) | Götürülə bilən əşyalar və kiçik prop-lar | 0.01–0.10 MB | hər fayl 1 mesh + materiallar |
| `Prop_BookStand_*.glb` (3 fayl) | Kitab stendləri (masa, kafedra, kitabla) | 0.06–0.08 MB | hər fayl 1 mesh |
| `VanProp_*.glb` (15 fayl) | Furqonun içindəki ayrı əşyalar (stol, stul, monitor, çarpayı lövhəsi və s.) | 0.01–0.35 MB | hər fayl 1 mesh |

`Item_*.glb` faylları:
`Item_BirchStick`, `Item_BirchStick_2`, `Item_Book_Ritual`, `Item_Book_Ritual_OnLectern`, `Item_Interact_ElectricPanel`, `Item_Interact_ElectricPanel_Installed`, `Item_Medkit_Umay`, `Item_Milk`, `Item_Pocket_Flashlight`, `Item_Pocket_Lighter`, `Item_Pocket_WalkieTalkie`, `Item_Prop_Candlestick`, `Item_Prop_Mug`, `Item_Prop_PhotoFrame`, `Item_Prop_Vase`, `Item_Prop_WoodChair`, `Item_SacredMilk`.

`Prop_*.glb` faylları:
`Prop_BookStand_Lectern`, `Prop_BookStand_Lectern_WithBook`, `Prop_BookStand_Table`.

`VanProp_*.glb` faylları:
`VanProp_CableBundle`, `VanProp_Candles`, `VanProp_CorkBoard`, `VanProp_Desk`, `VanProp_EquipmentCase`, `VanProp_Monitor_Plan`, `VanProp_Monitor_Radio`, `VanProp_Monitor_Static`, `VanProp_Mug`, `VanProp_PaperNotes`, `VanProp_RadioBase`, `VanProp_Rug`, `VanProp_ShelfCrates`, `VanProp_SwivelChair`, `VanProp_WarningLamp`.

Layihənin digər faylları:

| Fayl | Nədir |
|---|---|
| `ThereIsNoGhost_AssetPack_fixed.blend` | Mənbə fayl (bütün dəyişikliklər burada edilir) |
| `ThereIsNoGhost_AssetPack_fixed.backup.blend` | Orijinal ehtiyat nüsxə |
| `ThereIsNoGhost_AssetPack_fixed.before_reexport.blend` | Son tam export-dan əvvəlki ehtiyat nüsxə (UV2 cloth düzəlişi ilə, animasiyasız) |
| `export_for_unity.py` | Blender skripti: bütün GLB fayllarını və `Player.fbx`-i ixrac edir |
| `player_animations.py` | Blender skripti: Idle / Walk / Run animasiyalarını yenidən qurur |
| `LightFlicker.cs` | Unity skripti: lampanın titrəməsi və sönməsi |
| `ClothFromVertexColor.cs` | Unity Editor skripti: paltarın Cloth max distance-ını 2-ci UV kanalından tətbiq edir |

**Mərkəz (origin) qaydası:**
- `Map_House.glb` öz yerini saxlayır (ev 150 × 138 m ölçüdə). Səhnəyə (0, 0, 0) nöqtəsinə qoy.
- Bütün digər fayllar öz mərkəzinə köçürülüb (origin 0, 0, 0). Onları səhnədə əl ilə yerləşdir.
- `Ritual_Circle.glb`: 2.7 × 2.6 m, düz. Döşəməyə qoy.

---

## 2. Lazım olanlar

- Unity 2022.3 LTS və ya Unity 6 (2021.3-dən yuxarı versiyalar da uyğun olmalıdır).
- Paket: **glTFast** — Package Manager-də adı `com.unity.cloud.gltfast`.
- Render pipeline seçimi: **Built-in**, **URP** və ya **HDRP**. Hansını seçsən, glTFast öz shader variantını ona uyğun qurur. Bələdçidə fərq olan yerlər ayrıca yazılıb.

---

## 3. Addım 1 — Layihə və qovluqlar

1. Unity Hub → **New project** → 3D (Built-in) və ya URP → ad ver, yarat.
2. Project pəncərəsində `Assets` altında bu qovluqları yarat:

```
Assets/
  Art/
    Map/
    Van/
    Characters/
    Props/
    Textures/
  Prefabs/
  Scripts/
  Editor/
  Scenes/
```

3. Faylları köçür:
   - `Map_House.glb` → `Assets/Art/Map/`
   - `Van_Exterior.glb`, `Van_Interior.glb` → `Assets/Art/Van/`
   - `Player.fbx`, `Player.glb` → `Assets/Art/Characters/`
   - `Ritual_Circle.glb`, `Prop_*.glb`, `Item_*.glb`, `VanProp_*.glb` → `Assets/Art/Props/`
   - `LightFlicker.cs` → `Assets/Scripts/`
   - `ClothFromVertexColor.cs` → `Assets/Editor/`

4. Unity faylları import edənə qədər gözlə. `Map_House.glb` böyükdür, import 1–2 dəqiqə çəkə bilər.

> `.blend` faylını Unity-yə atma. Mənbə odur, amma Unity yalnız `UnityExport/` fayllarını işlədir.

---

## 4. Addım 2 — glTFast-ı qur

1. **Window → Package Manager**.
2. **+** → **Install package by name** → `com.unity.cloud.gltfast` → **Add**.
3. İmport bitəndən sonra `Assets/Art/...` qovluğundakı `.glb` faylları 3D model kimi görünməlidir. Seçəndə Inspector-da onun prefab olduğunu görəcəksən.
4. Shader problemi (çəhrayı material) olarsa: glTFast-ın import ayarlarında (GLB-ni seç, Inspector) shader variantını layihənin pipeline-ına uyğun seç (Built-in / URP / HDRP) və **Reimport** et.

**GLB-ni səhnəyə qoymaq:** faylı Project-dən Scene pəncərəsinə sürüklə. Hər instans avtomatik prefab olur. Dəyişikliyi bir dəfə etmək üçün `Prefabs/` qovluğuna prefab kimi saxla.

---

## 5. Addım 3 — Materiallar, teksturalar, emissiv

GLB fayllarında bunlar artıq hazırdır: əsas rəng (Base Color), metallic/roughness xəritəsi, normal xəritə, emissiv rəng, şəffaflıq rejimi, iki tərəflilik.

### 5.1. Oyunçu materialları (FBX)

`Player.fbx` daxilində 2 material və 4 tekstura var (hər material üçün əsas rəng + normal, 2048 × 2048):
- `tripo_mat_2195e8cd` — qırmızı paltar (əsas rəng + normal).
- `tripo_mat_2195e8cd.001` — sarğılar, ayaqqabılar, barmaqlar (əsas rəng + normal).
- `Avatar_Black` — bədən: düz tünd rəng (teksturasız).

Oyunçu mesh-lərində 2 UV kanalı var: `UVMap` (material: rəng + normal xəritəsi) və `ClothMax` (paltar maskası, 2-ci UV). Vertex rəngi yoxdur; model rənglənməsin deyə export-da söndürülüb.

1. `Player.fbx`-i seç → Inspector → **Materials** tab → **Extract Materials...** → `Assets/Art/Characters/Player/` (qovluğu əvvəlcə yarat).
2. Bütün teksturaları çıxarmaq lazımdırsa: **Extract Textures...** → `Assets/Art/Characters/Player/Textures/`. Əks halda teksturalar FBX-in içində qalır.
3. Normal xəritələrin adı `*_2_*` ilə bitir (məs. `Image_2_002`). Onları seçib Inspector-da **Texture Type = Normal map** et. Əsas rəng teksturaları (`*_0_*`) **sRGB** olmalıdır (adətən avtomatik belədir).
4. FBX-də metallic/roughness xəritəsi yoxdur. Materialda **Metallic = 0**, **Smoothness = 0.25–0.4** qoy (parça üçün az parlaq).
5. URP/HDRP istifadə edirsənsə, FBX materialları əvvəlcə Built-in **Standard** shaderi ilə gəlir və çəhrayı görünür. Materialları seç → **Edit → Rendering → Materials → Convert Selected Built-in Materials to URP** (HDRP-də uyğun variant).

### 5.2. Şəffaf materiallar (Alpha)

Bu materiallar GLB-də `BLEND` (şəffaf) kimi ixrac olunub:

| Fayl | Materiallar |
|---|---|
| `Map_House.glb` | `SF_003_Clear_glazing_Day_web` (şüşə), yarpaq/ot/kol materialları `SF_022…SF_045`, `Cobweb`, `Dead_Leaf` |
| `Van_Exterior.glb` | `Light_White_E50…`, `Plastic_ClearLines…`, `Plastic_Clear_Rainbow…`, `Light_Glass…`, `Window`, `Bright_Bulb`, `Plastic_Red_…` linzalar, `LightBulb_White…` |
| `Ritual_Circle.glb` | `Ritual_Rune` |

Tövsiyə:
- Şüşə (`Window`, `Light_Glass`, `SF_003_Clear_glazing`) **Transparent** qalsın, Smoothness = 0.9.
- Yarpaq, ot, tor (`SF_*`, `Cobweb`, `Dead_Leaf`) üçün **Alpha Clip / Cutout** + **Two-sided** daha yaxşıdır. Belə şəffaflıq sıralama xətaları (bir obyektin digərinin arxasında itməsi) azalır. URP Lit-də: Surface Type = Opaque + Alpha Clipping ✓, Render Face = Both.

### 5.3. İşıq verən (emissiv) materiallar

Bu materiallarda güclü emissiv var (GLB-də `KHR_materials_emissive_strength` ilə): `Candle_Flame` (×15), `Ritual_Rune` (×3), `Van_LED_Red` (×9), `Case_G/R`, `Radio_G/R`, `Van_Lamp` (×4), `Panel_LED_R/G`, `Flash_Lens`, `Walkie_Screen`, `Sacred_Glow`, monitor ekranları.

Əgər Unity-də parlaqlıq az görünürsə (bəzi glTFast versiyaları bu əmsalı tam ötürmür), materialda **Emission** rəngini aç və HDR intensivliyini əl ilə qoy (məs. 2–5). Bloom istifadə edirsənsə (URP Volume), bu materiallar gözəl parlayacaq.

### 5.4. Tekstura ayarları

- House/Van: **Max Size 2048**, təzyiq (Compression) Normal/High Quality, Mip Maps ✓.
- Kiçik əşyalar: Max Size 1024.
- Oyunçu: 2048 (6 MB-dan böyük olmasın deyə 1024 də ola bilər).
- Sərt kənarlar və ya "ləkəli" görünüş varsa: Compression səviyyəsini artır və ya Crunch söndür.

---

## 6. Addım 4 — Ev səhnəsi

1. `Assets/Scenes/Main.unity` yarat (və ya mövcud Scene-i istifadə et).
2. `Map_House.glb` prefabını səhnəyə qoy, Position = (0, 0, 0), Rotation = (0, 0, 0), Scale = (1, 1, 1).
3. **Static:** kök obyekti seç → Inspector sağ üstündəki **Static** → **Contribute GI**, **Occluder Static**, **Batching Static**, **Navigation Static** işarələ. Static bayraqları alt obyektlərə də tətbiq olunur.
4. **Collider:** 253 000 üçbucaq üçün **Mesh Collider qoyma** (oyun donar/yavaş işləyər).
   - Əsas divarlar, döşəmələr, tavan, pilləkənlər üçün **Box Collider** qoy (pəncərə/divar modullarının ölçüsündən istifadə et).
   - Qapı boşluqlarını bağlama.
   - Pilləkən üçün görünməz maillik (Box Collider, 35–45° fırlanmış) və ya CharacterController-ın Step Offset-i kifayətdir.
   - Lazım olsa kiçik dekorasiya üçün Mesh Collider + **Convex** işarəsi.
5. **Lightmap:** glTFast mesh-lərində adətən ikinci UV (UV2) olmur. Ona görə:
   - Ya **Mixed/Realtime** işıqlar + **Light Probes** istifadə et (aşağıda),
   - Ya da ev mesh-lərinin UV2-sini ayrıca yarat (məs. Blender-də Lightmap UV export) və **Baked GI** et.
   Başlanğıc üçün Realtime işıqlar daha asandır.
6. **Ambient:** Window → Rendering → Lighting → Environment → Source = **Color**, rəng = tünd boz-mavi (məs. RGB 25, 28, 38), Intensity ≈ 0.2–0.3. Tam qara qoyma, yoxsa qapılar və döşəmə heç görünməz.
7. **Göy işığı (ay):** pəncərələrdən içəri baxan 1 Spot Light, rəng soyuq mavi (0.55, 0.65, 1.0), intensivlik az. Əsas kölgəni ay işığına ver.
8. **Otaq işıqları:** hər otağa 1–2 **Point Light**, rəng isti (təqribən 2200–2700 K → RGB 1.0, 0.75, 0.5), Range 5–7 m, Intensity 2–5 (pipeline-a görə dəyişir). Bir otaqda yalnız bir işıqda **Shadows = Soft** saxla (FPS üçün).
9. **Light Probes:** Window → Rendering → Lighting → Light Probes → otaqlara tor (grid) qoy, sonra **Bake**. Oyunçu və hərəkətli əşyalar buradan işıqlanır.
10. İstəyə bağlı: əsas otaqlara **Reflection Probe** (Baked / Realtime) qoy.

---

## 7. Addım 5 — Oyunçu (Player): Humanoid FBX

Bu, əsas hissədir. `Player.fbx` Humanoid avatar və 3 animasiya ilə gəlir. `Player.glb` eyni animasiyaları daşıyır, amma glTFast onu **Generic** rig kimi qurur (bax: bölmə 8).

### 7.1. Import ayarları

`Player.fbx`-i seç, Inspector-da:

**a) Model tab:**
- Scale Factor = 1. Obyektin hündürlüyü ≈ 1.65 m olmalıdır.
- Import Cameras / Lights = söndür.
- Mesh Compression = **Off**.
- Normals = Calculate, Tangents = Calculate.
- **Read/Write ✓** (Cloth və `ClothFromVertexColor.cs` üçün lazımdır).

**b) Materials tab:**
- `Extract Materials...` → `Assets/Art/Characters/Player/Materials`
- Lazım olsa `Extract Textures...` → `.../Textures`
- Normal xəritələr: Texture Type = Normal map. Əsas rənglər sRGB.
- Metallic = 0, Smoothness = 0.3 (təxmini).

**c) Rig tab:**
- Animation Type = **Humanoid**
- Avatar Definition = **Create From This Model**
- **Apply** → **Configure...** açılır. Sümüklər avtomatik tanınmalıdır:

```
Hips → Spine → Chest → Neck → Head
Chest → LeftShoulder → LeftUpperArm → LeftLowerArm → LeftHand
Chest → RightShoulder → RightUpperArm → RightLowerArm → RightHand
Hips → LeftUpperLeg → LeftLowerLeg → LeftFoot → LeftToes
Hips → RightUpperLeg → RightLowerLeg → RightFoot → RightToes
```

- 21 sümükdən 19-u bu standart adlarla gəlir (sağ/sol düzgün tərəfə bağlanmalıdır; səhv tərəf qırmızı göstərilir).
- Yaşıl "T-Pose" görünüşünü yoxla. Lazım olsa **Enforce T-Pose** bas.
- **Done** → **Apply**.

**d) Animation tab:**
Üç take görünməlidir: `Idle` (4.0 s), `Walk` (1.33 s), `Run` (0.83 s). Hər biri üçün:
- **Loop Time** ✓
- **Loop Pose** ✓
- **Root Transform Rotation:** Bake Into Pose ✓, Based Upon = Original
- **Root Transform Position (Y):** Bake Into Pose ✓, Based Upon = Original
- **Root Transform Position (XZ):** Bake Into Pose ✓, Based Upon = Original
- **Apply** → hər take üçün preview pəncərəsində ▶ basıb dövrənin rəvan təkrarlandığını və yerində qaldığını yoxla.

> Animasiyalar yerindədir (root motion yoxdur). Hərəkəti kodla və ya CharacterController ilə et. Animasiyalar 24 fps-dir; hərəkət sürətini aşağıdakı sürətlərə uyğunlaşdır ki, ayaqlar sürüşməsin: **Walk ≈ 1.4 m/s**, **Run ≈ 4.6 m/s**.

### 7.2. Prefab qurmaq

1. Hierarchy-də boş obyekt yarat: adı `Player`. Position (0, 0, 0). Tag = **Player**.
2. `Player`-ə **CharacterController** əlavə et:
   - Height = 1.65, Radius = 0.28, Center = (0, 0.86, 0)
   - Step Offset = 0.3, Slope Limit = 45, Skin Width = 0.03
3. `Player.fbx`-i `Player`-in altına sürüklə. Position = (0, 0, 0), Rotation = (0, 0, 0).
   - Modelin üzü Unity-də **+Z (forward)** istiqamətinə baxmalıdır. Əksinədirsə, Rotation Y = 180 qoy.
4. `Player.fbx` obyektinə **Animator** komponenti əlavə et:
   - Controller = `Assets/Art/Characters/PlayerAnimator.controller` (aşağıda qurulur)
   - Avatar = avtomatik `PlayerAvatar` gəlir
   - Apply Root Motion = **off**
5. **Cloth:** `Player.fbx` altındakı `Player_Robe_Cloth` obyektini seç → **Add Component → Cloth**.
   - Başlanğıc dəyərləri: Stretching Stiffness 0.5, Bending Stiffness 0.5, Damping 0.3, World Velocity Scale 0.5, World Acceleration Scale 0.5.
   - **Capsule Colliders** siyahısına sümük obyektlərindən əlavə et: `Chest` (radius 0.12), `Spine` (0.12), `Hips` (0.13), `LeftUpperLeg` / `RightUpperLeg` (0.08), `LeftLowerLeg` / `RightLowerLeg` (0.07). Belə paltar bədənin içinə keçmir.
   - **Max Distance (2-ci UV kanalı):** `Player_Robe_Cloth` mesh-inin ikinci UV kanalı `ClothMax` adlanır. Orada X = 0 sancılmış (pinli), X = 1 sərbəst deməkdir.
     1. `ClothFromVertexColor.cs` faylını `Assets/Editor/` qovluğuna qoy (Editor skripti mütləq `Assets/Editor/`-də olmalıdır).
     2. `Player` prefabını aç, `Player_Robe_Cloth` obyektini seç (üzərində **SkinnedMeshRenderer** və **Cloth** olmalıdır).
     3. Menyu: **Tools → Cloth → Apply max distance from vertex color**.
     4. Skript hər vertex üçün `maxDistance = X × 0.35 m` yazır. Console-da "Cloth coefficients applied" yazısı gəlməlidir.
     5. Cloth Constraints alətində yoxla ki, 0 dəyəri sancılmış (fixed) deməkdir. Sürüşmə varsa, 0 və 1-in yerini dəyiş.
   - Skript həm `Player.glb`, həm də `Player.fbx` mesh-lərində işləyir: hər ikisində `ClothMax` 2-ci UV kimi saxlanılıb (fayllarda yoxlanılıb). Unity FBX importu 2-ci UV-ni itirsə, `Player.glb` variantını işlət.
   - Cloth ağırdır (CPU). Performans düşərsə, Cloth komponentini söndür: paltar artıq sümüklərə skin olunub, animasiyalar onsuz da düzgün görünür.
6. `Assets/Prefabs/Player.prefab` kimi saxla.

### 7.3. Animator Controller

`Assets/Art/Characters/PlayerAnimator.controller` yarat:

- Parameters: **Speed** (Float). İstəyə bağlı: **Grounded** (Bool).
- States: `Idle` (default, clip Idle), `Walk` (clip Walk), `Run` (clip Run).
- Transitions:

| Keçid | Şərt | Has Exit Time | Transition Duration |
|---|---|---|---|
| Idle → Walk | Speed > 0.1 | off | 0.12 |
| Walk → Idle | Speed < 0.1 | off | 0.12 |
| Walk → Run | Speed > 2.4 | off | 0.12 |
| Run → Walk | Speed < 2.2 | off | 0.12 |
| Run → Idle | Speed < 0.1 | off | 0.15 |

- Walk və Run state-lərinin Speed-i 1 saxla. Ayaq sürüşməsi çox olarsa, Walk state Speed-i 1.0–1.1, Run state Speed-i 0.9–1.1 aralığında dəyiş.
- Kök səhnədə `Player` prefabını qoy və oyunçunu hərəkət etdirmək üçün sadə skript (nümunə):

```csharp
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMove : MonoBehaviour
{
    public float walkSpeed = 1.4f, runSpeed = 4.6f, gravity = -12f, turnSmooth = 12f;
    CharacterController cc; Animator anim; float vy;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        anim = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        // Kamera istiqamətinə görə dəyişmək istəsən, input vektorunu kameraya çevir.
        Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        input = Vector3.ClampMagnitude(input, 1f);

        bool running = Input.GetKey(KeyCode.LeftShift) && input.sqrMagnitude > 0.01f;
        float speed = running ? runSpeed : walkSpeed;
        Vector3 planar = input * speed;

        if (planar.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(planar);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSmooth * Time.deltaTime);
        }

        if (cc.isGrounded && vy < 0f) vy = -2f;
        vy += gravity * Time.deltaTime;
        cc.Move((planar + Vector3.up * vy) * Time.deltaTime);

        if (anim != null)
        {
            Vector3 v = cc.velocity; v.y = 0f;
            anim.SetFloat("Speed", v.magnitude);
        }
    }
}
```

Skripti `Assets/Scripts/PlayerMove.cs` kimi saxla və `Player` obyektinə əlavə et. (Nümunədə kamera-relative giriş yoxdur; öz kamera koduna uyğun dəyiş.)

---

## 8. Addım 6 — `Player.glb` variantı

`Player.glb` eyni modeli və 3 animasiyanı daşıyır, amma:
- glTFast onu **Generic** rig kimi qurur, Humanoid avatar yaratmır.
- Animasiyalar `Idle`, `Run`, `Walk` adları ilə gəlir.
- Materiallar tam PBR-dir (metallic/roughness daxil).
- 2-ci UV kanalı (`ClothMax`) saxlanılır; `ClothFromVertexColor.cs` burada da işləyir.

Nə vaxt istifadə et:
- Sadəcə modeli/animasiyanı sürətli baxmaq və ya Generic Animator ilə özün idarə etmək istəyəndə.
- Humanoid retarget, insan formalı standard animator və Unity-nin insan avatar sistemi lazımdırsa, **`Player.fbx` işlət**.

İstifadə: `Player.glb`-ni səhnəyə qoy, Inspector-da glTFast-ın yaratdığı Animator/Animation komponentini yoxla; klip adları Idle/Walk/Run olacaq.

---

## 9. Addım 7 — Furqon, ritual dairəsi, əşyalar

### 9.1. Furqon

`Van_Exterior.glb` və `Van_Interior.glb` ayrı-ayrı fayllardır və hər biri öz mərkəzinə köçürülüb. Onları düzgün üst-üstə qoymaq üçün:
1. `Van_Exterior.glb`-ni səhnəyə qoy, Position = (P).
2. `Van_Interior.glb`-ni səhnəyə qoy, Position = P + **(14.0, 0, 6.0)** metr (orijinal fayldakı yerləşmə fərqi).
3. İçəriyə kamera ilə baxıb kiçik sürüşmə varsa əl ilə düzəlt (divar, qapı, döşəmə üst-üstə düşməlidir).
4. Xarici hissəyə sadə Box Collider-lər qoy; içəridə stol, stul, çarpayı lövhəsi kimi obyektlərə ayrıca collider qoymaq lazım deyil (onlar ayrı `VanProp_*` fayllarıdır).

### 9.2. Ritual dairəsi

`Ritual_Circle.glb`-ni döşəməyə qoy. Tərkibi: `Ritual_Circle_Base` (düz) + `Ritual_Circle_Rune` (şəffaf, işıqlı). Rune materialı emissivdir; ətrafına qırmızı Point Light qoya bilərsən.

### 9.3. Əşyalar və interaktivlər

Hər `Item_*`, `Prop_*`, `VanProp_*` faylı bir mesh-dir və öz mərkəzindədir. Onları `Prefabs/`-ə prefab kimi at və səhnəyə yerləşdir.

| Qrup | Fayllar | Qeyd |
|---|---|---|
| Götürülə bilən əşyalar (ağ outline) | `Item_Medkit_Umay`, `Item_BirchStick`, `Item_BirchStick_2`, `Item_Milk`, `Item_SacredMilk` | sadə Box/Mesh collider + Rigidbody (götürəndə kinematic) |
| Cib əşyaları (sarı outline) | `Item_Pocket_WalkieTalkie`, `Item_Pocket_Flashlight`, `Item_Pocket_Lighter` | yalnız cibə / inventara |
| Hərəkət etdirilə bilən prop-lar (ağ outline) | `Item_Prop_Vase`, `Item_Prop_Candlestick`, `Item_Prop_PhotoFrame`, `Item_Prop_Mug`, `Item_Prop_WoodChair` | ağırlıq/atma lazımdırsa Rigidbody |
| Quraşdırılan / vəziyyət cütləri | `Item_Interact_ElectricPanel` ↔ `..._Installed`, `Item_Book_Ritual` ↔ `Item_Book_Ritual_OnLectern`, `Prop_BookStand_Lectern` ↔ `Prop_BookStand_Lectern_WithBook`, `Item_BirchStick` ↔ `Item_BirchStick_2` | bir vəziyyəti söndür, digərini aç |
| Kitab stendləri | `Prop_BookStand_Lectern`, `Prop_BookStand_Table` | stendlərə collider qoy |
| Furqo prop-ları | `VanProp_*` (15 fayl) | masa, stul, monitor üçün Box Collider |

Kiçik əşyalar üçün **Mesh Collider + Convex** və ya sadə Box Collider istifadə et; 1000 üçbucaqdan kiçikdirlər.

### 9.4. Outline (interaktiv işıq haşiyəsi)

Modelin özündə outline yoxdur; onu Unity-də əlavə et:
1. **Edit → Project Settings → Tags and Layers** → yeni layer: `Interactable`.
2. İnteraktiv prefabları bu layer-ə qoy.
3. Outline üçün:
   - **URP:** prefabın `Renderer`-inə əlavə material ver (ikinci material = outline shader; haşiyəni böyüdən inverted hull), və ya `URP Renderer`-də **Render Objects** feature yarat (Layer Mask = Interactable, Material override = outline material).
   - **Built-in:** ikinci pass-li outline shader yaz və ya inverted hull material-ı ikinci material kimi əlavə et.
4. Rənglər: **ağ** = inventar/götürülə bilən əşyalar, **sarı** = cib əşyaları (UNITY_SETUP-dakı qayda).
5. Yalnız oyunçu yaxınlaşanda/baxanda outline-ı aç (Layer dəyişdirməklə və ya material property bloku ilə).

---

## 10. Addım 8 — Lampaların titrəməsi (`LightFlicker.cs`)

1. `LightFlicker.cs` faylını `Assets/Scripts/`-ə qoy.
2. Sönməli lampanın Light komponentinə skripti əlavə et.
3. Inspector dəyərləri:
   - `baseIntensity` = lampanın əsas intensivliyi
   - `dimFactor` = 0.55 (zəifləmə)
   - `blackoutChance` = 0.02 (tam sönmə ehtimalı)
   - `checkInterval` = 0.07
4. Skript hər kadr intensivliyi hədəfə yaxınlaşdırır: çox vaxt sabit, arabir zəifləyir, nadir hallarda tam sönür.
5. "İşıqlar sönüb" mərhələsinə keçid: lampanın `enabled`-ını söndür (və ya `LightFlicker`-i söndürüb intensivliyi 0 et). "İşıqlar yanıb" mərhələsinə qayıdanda əvvəl titrətməni 1–2 saniyə işlət, sonra söndür. Bunu idarə etmək üçün kiçik bir `LightingPhase` skripti yaza bilərsən (skriptdə hazır deyil).

---

## 11. Addım 9 — İşıqlandırma rejimləri

Oyunun iki vizual rejimi var (oxunaqlılıq vs qorxu):

**A) İşıqlar YANIQ:**
- Hər otaqda 1–2 isti Point Light, Range 5–7 m, orta intensivlik.
- Yollar, qapılar, pilləkənlər oxunmalıdır.
- Döşəmə və qapı çərçivəsi tam qara olmasın (ambient 0-dan yuxarı).
- Qaranlıq küncləri kölgələr və vignette ilə saxla.

**B) İşıqlar SÖNÜB:**
- Yalnız oyunçunun fənəri: Spot Light, 35–45°, Range 8–10 m, oyunçunun göz səviyyəsindən irəli.
- Pəncərələrdən zəif soyuq ay işığı.
- Uzaqda tək qırmızı nöqtə (Point Light, az intensivlik, qırmızı).
- Oyunçu fənərlə yolunu görə bilməlidir.

**Qayda:** qorxu qaranlığın özündən yox, nəyi göstərib nəyi gizlətməkdən gəlir. Oyunçu yolunu görsün, amma künclərə baxanda əmin ola bilməsin.

---

## 12. Performans

- `Map_House`: 260k üçbucaq — statik, bir mesh collider yox, bir neçə Box Collider.
- Cloth komponenti CPU yeyir; bir neçə saniyə test et, FPS düşürsə söndür.
- Point Light-lərin kölgələrini azalt (hamısında Shadow = Soft olmasın).
- Teksturalar: house 2048, əşyalar 1024; "Generate Mip Maps" açıq.
- GPU Instancing: eyni materialı paylaşan təkrar obyektlər (masa, stul, qablar) üçün materiallarda aç.
- Statik batcing üçün Static bayraqları düzgün qoy.
- Oyunçu və hərəkətli əşyalar üçün Light Probes istifadə et, real-time shadow sayını azalt.

---

## 13. Yoxlama siyahısı

- [ ] glTFast qurulub, GLB faylları prefab kimi görünür.
- [ ] `Map_House.glb` səhnədə (0,0,0)-dadır, ölçüsü ≈150 × 138 m, static bayraqları açıqdır.
- [ ] Evdə Mesh Collider yoxdur; divarlar/döşəmələr Box Collider-lə qapalıdır; qapılar açıqdır.
- [ ] `Player.fbx` Humanoid avatarı yaradılıb, 3 take Loop Time ilə işarələnib.
- [ ] `Player` prefabında CharacterController + Animator + Cloth var, model +Z istiqamətinə baxır.
- [ ] Play edəndə: dayananda Idle, hərəkətdə Walk, Shift ilə Run işləyir, oyunçu ayaqları sürüşmür.
- [ ] Paltar bədənin içinə keçmir (Cloth colliders işləyir).
- [ ] `ClothFromVertexColor.cs` ilə paltarın max distance-ı tətbiq olunub (Console: "Cloth coefficients applied").
- [ ] İşıqlar yanıq rejimdə bütün otaqlar oxunur.
- [ ] İşıqlar sönük rejimdə fənər işləyir, ay işığı görünür.
- [ ] `LightFlicker.cs` lampada titrəmə yaradır.
- [ ] Furqonun xarici və daxili hissəsi üst-üstə düşür.
- [ ] `Ritual_Circle` döşəmədədir, rune işıqlanır.
- [ ] Əşyalar Interactable layer-dədir və outline görünür.

---

## 14. Problemlər və həlləri

| Problem | Səbəb | Həll |
|---|---|---|
| Materiallar çəhrayıdır | Pipeline uyğunsuzluğu (Built-in material URP/HDRP-də) | glTFast shader variantını dəyiş; FBX materiallarını URP/HDRP converter ilə çevir |
| `Player.fbx` başqa proqramda ağ-boz görünür | Köhnə versiya: teksturalar faylın içində deyildi | Yeni `UnityExport/Player.fbx` işlət (teksturalar içindədir). Blender-də yoxlanılıb; Unity-də yoxlanmayıb |
| Normal xəritə qəribə görünür | Tekstura "Normal map" kimi işarələnməyib | Inspector → Texture Type = Normal map, sRGB off |
| Yarpaqlar/torlar qəribə sıralanır | Alpha Blend | Alpha Clip (Cutout) + Two-sided et |
| Oyunçu T-pose-da qalır | Animator yoxdur, Controller təyin olunmayıb, ya Avatar boşdur | Animator komponentini FBX obyektinə ver, Controller və Avatar-ı yoxla |
| Oyunçu hərəkət edəndə sürüşür (ayaqlar sürüşür) | Hərəkət sürəti və animasiya sürəti uyğun deyil | Walk = 1.4 m/s, Run = 4.6 m/s ətrafında sazla; state Speed-i dəyiş |
| Oyunçu yerində fırlanır / sürüşür | Root motion və ya rig istiqaməti | Apply Root Motion off; modelin üzü +Z olsun |
| Avatar yaradılmır | Sümük adları uyğun deyil | Rig → Configure → sümükləri əl ilə bağla (bölmə 7.1) |
| Paltar titrəyir / partlayır | Cloth parametrləri sərtdir, collider azdır | Stretching/Bending azalt (0.3–0.5), Damping artır, collider əlavə et, Max Distance ver |
| Cloth mesh "readable deyil" xəbərdarlığı | Read/Write söndürülüb | Model Inspector → Read/Write Enabled ✓ (həm FBX, həm GLB) |
| `ClothFromVertexColor`: "Mesh has no second UV channel" / "Vertex count mismatch" | Skript səhv obyektdə işlədilib və ya 2-ci UV yoxdur | `Player_Robe_Cloth`-u seç (üzərində Cloth + SkinnedMeshRenderer olan); `ClothMax` 2-ci UV-dir |
| Ev çox qaranlıqdır | Ambient sıfırdır, işıq yoxdur | Ambient 0.2–0.3; otaqlara Point Light; Light Probes bake et |
| FPS aşağıdır | Cloth, çox kölgə, böyük mesh collider | Cloth söndür, kölgələri azalt, Box Collider işlət |
| `Ritual_Rune` görünmür | Alpha blend + işıq azdır | Materialı Transparent saxla, emission gücləndir, arxasına qırmızı işıq qoy |
| Emissiv az parlayır | glTFast emissive strength-i tam ötürmür | Materialda Emission rəngini əl ilə qur, intensivliyi artır |

---

## 15. Faylları yenidən ixrac etmək

`.blend` faylında dəyişiklik etdikdən sonra (animasiyalar üçün `player_animations.py`, sonra export):

**Blender-də (Scripting tab → Open → Run Script):**
- `player_animations.py` — Idle / Walk / Run action-larını yenidən qurur
- `export_for_unity.py` — bütün faylları `UnityExport/`-ə yenidən yazır

**Komanda sətrində (Git Bash, Windows):**

```bash
BL="/c/Program Files/Blender Foundation/Blender 5.1/blender.exe"

# 1) Animasiyaları yenidən qur
"$BL" -b ThereIsNoGhost_AssetPack_fixed.blend --python player_animations.py

# 2) Hamısını ixrac et
"$BL" -b ThereIsNoGhost_AssetPack_fixed.blend --python export_for_unity.py

# Yalnız oyunçunu ixrac et (sürətli)
ONLY=Player "$BL" -b ThereIsNoGhost_AssetPack_fixed.blend --python export_for_unity.py
```

`ONLY=` dəyərləri: `Player`, `Map_House`, `Van_Exterior`, `Van_Interior`, `Ritual_Circle`, `Prop_` (bütün Item_/Prop_/VanProp_ faylları).

Export-dan sonra Unity-də eyni adlı faylları əvəz et və ya `Reimport` et.

---

## 16. Vacib xatırlatmalar

- **Mənbə həmişə `.blend`-dir.** Unity-yə yalnız `UnityExport/` faylları gedir.
- **Humanoid üçün `Player.fbx`**, sadə glTF üçün `Player.glb`.
- `Player.fbx`-də yalnız rəng və normal xəritəsi var; metallic/roughness xəritəsi FBX formatına yazılmır. Buna görə oyunçu materiallarında Metallic = 0, Smoothness ≈ 0.3 ver.
- Son tam export `ThereIsNoGhost_AssetPack_fixed.blend`-dən edilib (Player animasiyaları ilə). Əvvəlki vəziyyət `ThereIsNoGhost_AssetPack_fixed.before_reexport.blend`-də saxlanılıb.
- Oyunçu export-larında vertex rəngi yoxdur (model rənglənməsin deyə). Cloth maskası 2-ci UV kanalındadır (`ClothMax`).
- `export_for_unity (1).py` köhnə nüsxədir, işlətmə.
- Bu bələdçi Unity-də sınanmayıb; ilk dəfə quranda hər mərhələdən sonra Play edib yoxla.
