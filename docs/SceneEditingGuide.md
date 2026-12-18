# คู่มือแก้ฉากสำหรับเจ้าของเกม — `Assets/Scenes/Coop_Test.unity`

> อัปเดต 2026-12-17 (หลัง Scene integration: CraftingTable + SaveManager + Barn/Fence/props 38 จุด เข้าในฉากแล้ว)
> เอกสารนี้อ่านอย่างเดียวกับฉาก — ไม่มีอะไรในเกมเปลี่ยน

## กฎเหล็ก 3 ข้อ
1. **สำรอง `Coop_Test.unity` ก่อนแก้มือทุกครั้ง** (วิธีข้อ 3)
2. **อย่าลบ / ปิด (untick) / เปลี่ยนชื่อ / ลบ component** ของ object ในตารางข้อ 1 — ถ้าไม่แน่ใจ ถาม Belon musk / Cindy ก่อน
3. ฉากถูกสร้างจาก `Assets/Editor/CoopTestSceneBuilder.cs` (เมนู `ChromaDemo/Coop/Rebuild Coop_Test Scene`) — **ถ้ากด rebuild ฉาก การแก้มือทั้งหมดจะถูกสร้างใหม่ทับ** → backup ก่อนเสมอ (ทีมดูแล builder อยู่แล้ว)

---

## 1. Object สำคัญในฉาก — อะไรห้ามแตะ อะไรแก้ได้

### 1.1 ระบบหลัก (ห้ามลบ/ห้ามปิด/ห้ามเปลี่ยนชื่อ/ห้ามแก้ช่อง reference ใน Inspector)

| Object (Hierarchy) | Component สำคัญ | หน้าที่ | ทำได้ |
|---|---|---|---|
| `NetworkManager` | NetworkManager, UnityTransport, NetworkSession, DayNightBootstrap, FarmBootstrap, AudioBootstrap, EconomyBootstrap, DungeonBootstrap, LobbyBootstrap, **SaveManager** | หัวใจเน็ตเวิร์ก + ตัว spawn ระบบทั้งหมด + เซฟ/โหลด | ห้ามลบ component / ห้ามแก้ reference (`networkManager` ของ SaveManager ต้องชี้ NetworkManager ตัวนี้) |
| `ConnectionMenu` | ConnectionMenu (field `session` → NetworkSession) | เมนู Create Room / Join / Leave | ห้ามลบ field `session` |
| `DayNightHud` | DayNightHud | กล่อง Day/Phase/นาฬิกา | อ้างอิงจาก DayNightBootstrap |
| `DayNightBell` | DayNightBell | เสียงระฆังเปลี่ยนวัน/คืน | อ้างจาก bootstrap |
| `DayNightAtmosphere` | DayNightAtmosphere (field `lights[3]` → ไฟ 3 ดวง) | ปรับ ambient/fog/ความสว่างไฟตามวัน–คืน | อ้างจาก bootstrap |
| `FarmHud` / `EconomyHud` / `PlayerHud` / `DungeonHud` / `CombatHud` / `LobbyHud` / `DungeonRunView` | component ชื่อเดียวกัน | HUD/แผง UI (สร้างด้วยโค้ด) | ห้ามลบ/ปิด (bootstrap/lobby อ้างอยู่) • หน้าตาแก้ผ่านสคริปต์เท่านั้น |
| `AudioManager` | AudioManager (singleton) | ระบบเสียง (ผู้ใช้/lusiO ดูแลเอง) | ห้ามลบ • **ห้ามเพิ่มซ้ำ/ห้ามเพิ่ม AudioListener ซ้ำ** • ห้ามแตะไฟล์เสียง |
| `AudioDirector` | AudioDirector | คุม snapshot เสียง | อ้างจาก AudioBootstrap |

### 1.2 ไฟและสภาพแวดล้อม

| Object | Component | หมายเหตุ |
|---|---|---|
| `Lighting/Light_CeilingWarm`, `Light_AccentCyan`, `Light_AccentEmber` | Light | **ห้ามลบ 3 ดวงนี้** (DayNightAtmosphere อ้างอยู่) — เปลี่ยนสี/ความสว่างได้ (ค่าที่ตั้งเป็น base แล้ว atmosphere คูณตามวัน/คืน) • เพิ่มไฟตกแต่งใหม่ได้ |
| `Environment/Structure/{Floor,Ceiling,Wall_N,Wall_E,Wall_S,Wall_W}` | Mesh + BoxCollider | **ห้ามลบ collider** (พื้น/ผนัง) — เปลี่ยน material/สีได้ |
| `Environment/Pillars/*`, `Environment/Props/*` | Mesh + Collider | ของประดับ greybox — ย้าย/หมุน/ซ่อน/เปลี่ยน material ได้ • 4 ตัวที่ทับบาร์น (`Pillar_NW`, `Crate_Big`, `Crate_Small_OnTop`, `Step_Low_1`) ถูก **SetActive(false)** ไว้ใน builder (ยังอยู่ใน hierarchy) |

> อย่าแก้ ambient/fog ใน `Window > Rendering > Lighting` — `DayNightAtmosphere` จะ override ตอนกด Play

### 1.3 จุด interact (E) — ห้ามลบ component/BoxCollider บน root

| Object | Component + Collider | ตำแหน่ง (โดยประมาณ) |
|---|---|---|
| `Farm/Plots/Plot_0` … `Plot_7` (ลูก `Soil`, `Crop`) | `FarmPlotView` + BoxCollider | มุม SE: x 1.4–7.1, z −8.4 / −6.6 (เรียง 2×4) |
| `Economy/Stations/Station_SeedShop`, `Station_RiceBuyer`, `Station_TaxCollector` (+ลูก `Body`) | `EconomyStationView` + BoxCollider | ผนังใต้: (−6.8, 0, −8.9), (−4.4, 0, −8.9), (−2.0, 0, −8.9) |
| `ItemShop/Stations/Station_ManaPotion`, `WaterSprayer`, `StormStaff`, `ManaRootRing`, `BagUpgrade` (+ลูก `Body`) | `ItemShopView` + BoxCollider | ผนังเหนือ: x −6.8 … −1.2, z +8.9 |
| `CraftingTable` (อยู่ในฉากแล้ว — builder วางให้) | `CraftingTableView` + `CraftingStationController` (range 4) + BoxCollider + ลูก `CraftingHud`, `Body` | **(8.0, 0, 3.0) yaw 90** |

- **ห้ามลบ / ห้ามสลับลำดับ / ห้ามเปลี่ยนชื่อ** `Plot_0..7` (ระบบใช้ `plotIndex` 0–7 + `FarmBootstrap.views[]` ผูกตามลำดับ) • ย้ายทั้งแปลงได้ถ้าไม่บังกัน
- จุด interact ทุกตัว **raycast E ระยะ 4 ม.** — ต้องมีที่ยืนห่าง ~2 ม. และไม่มีของบังสายตา • ต้องมี BoxCollider บน object เดียวกับ component • ห้ามปิด collider

### 1.4 โซนบ้าน/ฟาร์ม (Dr.animal + builder)
| Object | หมายเหตุ |
|---|---|
| `Barn_01` | โรงนาหลังคาเตี้ย (สูงสุด 3.92 < เพดาน 4.0) ที่ (−5.2, 0, 3.6) yaw 0 — มี collider (เดินชนได้) |
| `Fence_FarmEnclosure` | รั้วรอบแปลงนา (0,0,0) — ช่องเปิดฝั่ง west 1.87 ม. (ทางเข้า-ออก) + ประตูเหนือ |
| `HomesteadProps` (root) | props โซนบ้าน/ฟาร์ม **38 จุด** (ฟาง, ถัง, ลัง, โคมไฟ 2 ดวงมี Light, รางน้ำ, หุ่นไล่กา, ป้าย, ม้านั่ง, เกวียน, ต้นไม้กระถาง, แผงผนังไม้, ทางเดิน/ก้อนหิน) |

### 1.5 Object ที่เกิดตอนกด Play/Host (ไม่ต้องหาใน Hierarchy ตอนไม่เล่น)
`DayNightCycle`, `FarmManager`, `EconomyManager`, `AudioNet`, `DungeonManager`, `LobbyManager`, `NetworkPlayer`, มอน, `DungeonRun`/`Floor_1..5` — เกิดจาก prefab ใน `Resources/` (ห้ามแก้ prefab เหล่านั้นด้วยมือ)

---

## 2. สิ่งที่ "ปลอดภัย" ต่อการแก้มือ + ข้อควรระวัง
- ✅ เปลี่ยน material/สี/Texture • เพิ่มโมเดล/ของตกแต่ง (ไม่มี collider หรือวางไม่ขวาง) • ย้าย/หมุน/scale ของตกแต่ง • เพิ่มไฟตกแต่งใหม่ • เปลี่ยนสี/ความสว่างไฟ 3 ดวงเดิม
- ⚠️ **ระยะ interact 4 ม.** — ย้ายสถานี/แปลง/โต๊ะคราฟต์ต้องมีที่ยืนและไม่ถูกบัง
- ⚠️ อย่าเพิ่ม Rigidbody ให้ของตกแต่ง (จะร่วง) • อย่าเปลี่ยน Tag/Layer ของ object ที่ระบบใช้
- ⚠️ อย่าแก้ไฟล์ `Assets/Scripts/**`, `Assets/Editor/**`, `Assets/Resources/**`, `Assets/Art/**` เอง — ถ้าต้องการของใหม่ copy ไปโฟลเดอร์แยก แล้วบอกทีม
- ⚠️ อย่าเพิ่ม `NetworkManager` / `AudioListener` / `EventSystem` ซ้ำ
- ⚠️ ห้ามแตะไฟล์เสียง (`Assets/Scripts/Audio/*`, audio assets/prefab/mixer) — ผู้ใช้ดูแลเอง

---

## 3. ขั้นตอนทีละขั้นสำหรับมือใหม่

**A. สำรองฉาก (ทำก่อนแก้มือทุกครั้ง)**
1. คัดลอก `Assets\Scenes\Coop_Test.unity` ไป `Backups\manual\Coop_Test_<วันที่>.unity.bak` (โฟลเดอร์ `Backups` อยู่นอก `Assets` — สร้างเองได้)

**B. ของที่ "อยู่ในฉากแล้ว" โดย builder (ไม่ต้องทำมือ)**
- `CraftingTable` @ (8,0,3) yaw 90 • `SaveManager` บน `NetworkManager` • `Barn_01` @ (-5.2,0,3.6) • `Fence_FarmEnclosure` @ (0,0,0) • `HomesteadProps` 38 จุด — ทั้งหมดถูกเพิ่มอัตโนมัติเมื่อ rebuild ฉากด้วย `CoopTestSceneBuilder`

**C. ตรวจ/edit ฉาก**
1. เปิด `Coop_Test.unity` (ดับเบิลคลิกใน Project) → แก้ตามต้องการ
2. **Ctrl+S** (File > Save)

**D. ทดสอบ**
1. กด **Play** → เปิด **Window > General > Console** → ต้องไม่มีแถบ **แดง (error)**
2. กด Create Room → Start → ลองเดิน กด E ที่แปลงนา/ร้าน/โต๊ะคราฟต์ • ลองปุ่ม Continue / New Game ใน lobby

**E. ย้อนกลับถ้าพลาด**
- ปิด Play → คัดลอก `.bak` กลับมาทับ `Assets\Scenes\Coop_Test.unity` → เปิด Unity ใหม่ (หรือ File > Reload Scene)

---

## 4. เมนู rebuild (`ChromaDemo/*`) — ระวังก่อนกด
ตอนนี้ทีมดูแล builder — ถ้าจะกดเอง **backup ฉาก/prefab ก่อน** เพราะเมนูเหล่านี้จะสร้างไฟล์ใหม่ทับของเดิม:
`ChromaDemo/Coop/Rebuild Coop_Test Scene` • `ChromaDemo/Network/Rebuild Network Player Prefab` • `ChromaDemo/Items/Rebuild Item Catalog` • `ChromaDemo/Items/Rebuild PlayerInventory Prefab` • `ChromaDemo/Crafting/Rebuild Craft Catalog` • `ChromaDemo/Plan8/Rebuild Plan 8 Prefabs` • `ChromaDemo/Day Night/Rebuild DayNightCycle Prefab` • `ChromaDemo/Farm/Rebuild FarmManager Prefab` • `ChromaDemo/Economy/Rebuild EconomyManager Prefab` • `ChromaDemo/Dungeon/Rebuild Dungeon Room Prefabs` • `ChromaDemo/Dungeon/Rebuild DungeonManager Prefab` • `ChromaDemo/Dungeon/Environment/Rebuild Dungeon Room Prefabs (Env)` • `ChromaDemo/Dungeon/Environment/Rebuild Dungeon Preview Scene` • `ChromaDemo/Dungeon/Environment/Capture Dungeon Preview Views` • `ChromaDemo/Combat/Rebuild Monster Catalog` • `ChromaDemo/Combat/Rebuild Monster Prefabs` • `ChromaDemo/Audio/Rebuild AudioNet Prefab` • `ChromaDemo/Lobby/Rebuild LobbyManager Prefab` • `ChromaDemo/Art/Rebuild Barn_01 Prefab` • `ChromaDemo/Art/Rebuild Barn Preview Scene` • `ChromaDemo/Art/Rebuild Fence Prefabs` • `ChromaDemo/Art/Rebuild Fence Preview Scene` • `ChromaDemo/Phase 1/Rebuild Phase1_Test Scene`

## 5. เช็กว่าฉากเสียหรือเปล่า (อาการที่พบบ่อย)
- Console มี error แดงตอน Play เช่น `NullReferenceException` / `MissingReference`
- กด Play แล้วไม่มี HUD Day 1 / Create Room แล้วไม่มีแผง LOBBY / กด Start ไม่เข้าเกม
- เดินแล้วตกพื้น = Floor collider หาย • เล็งแล้วไม่มี prompt E = ลบ component/BoxCollider หรือของบัง
- แก้ไม่ได้/ไม่แน่ใจ → คืน backup แล้วถาม Belon musk / Cindy

## 6. ถ้าไม่แน่ใจ — ถามก่อนทุกครั้ง
- จะลบ/ย้าย/เปลี่ยนชื่อ object ในหัวข้อ 1 • จะแก้ prefab/Resources • จะแก้ script • มี error ใน Console ที่คืน backup แล้วยังไม่หาย

---
*อัปเดต 2026-12-17: CraftingTable + SaveManager + Barn/Fence/HomesteadProps 38 จุด อยู่ในฉากแล้ว (PlayMode 543/543, Windows build ใหม่พร้อม) — โซน Forest pack / วัสดุโทนอุ่น จะตามมารอบถัดไป*
