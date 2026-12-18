# Items, Mana, Weight & Stamina (Midnight Harvest — Plan 5) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** ระบบไอเทมแบบ data-driven (ScriptableObject) 2 ประเภท (พาสซีฟ/แอ็กทีฟ) ระดับ rarity Common → Legendary → Mythic + ค่ามานา (ฟื้นช้า ๆ + ยามานา) + น้ำหนัก/Stamina (วิ่ง/กระโดดใช้ Stamina, แบกหนักลดเร็วขึ้น) + กระเป๋า/ช่องมือต่อผู้เล่นแบบ server-authoritative + HUD ขั้นต่ำ (Mana/Stamina/Weight/Hand/Potions/Hint + prompt) + ร้านไอเทม greybox ในฉาก `Coop_Test` ที่ซื้อด้วยเงินปกติของทีม (ผ่าน `EconomyManager.ServerSpendMoney`) และ API ซื้อด้วยเงินพิเศษในดันเจี้ยนสำหรับ Plan 6 (`ServerBuyWithSpecialMoney`) + สกิลเริ่มต้นที่ต่อกับนา (`คทาพายุ` เก็บข้าวทั้งแปลง, `ไอเทมพ่นน้ำ` รดน้ำทุกแปลงที่หว่านแล้ว, `แหวนรากน้ำ` พาสซีฟรดน้ำแปลงใกล้ตัวช้า ๆ กินมานา) ผ่าน `FarmManager.ServerApplyAction` (ActorClientId = ผู้ใช้)

**Architecture:** แยก "ข้อมูลไอเทม" (`ItemDefinition : ScriptableObject` + `ItemDatabase` โหลดจาก `Resources/Items` เรียงตาม Id) ออกจาก "กติกา" (`ItemTypes` + `ItemRules` แบบ static C# ล้วน ทดสอบได้ไม่ต้องรันเน็ตเวิร์ก) แล้วห่อด้วย `PlayerInventory : NetworkBehaviour` ที่อยู่บน prefab `NetworkPlayer` (สถานะต่อผู้เล่น 1 ชุด: `NetworkList<CarriedItem>` รายการไอเทม, `NetworkVariable` selected/hand index, mana, stamina, potions, bag level — **server เป็นผู้เขียนทุกตัว**) client ส่งได้แค่เจตนาผ่าน `[ServerRpc]` (RequireOwnership = true โดย default = เจ้าของตัวละครเท่านั้น) ได้แก่ cycle/drop/use selected, use mana potion, buy (ส่ง index ของ item), และรายงานสถานะวิ่ง/jump จาก `FirstPersonController` ส่วน server เป็นผู้คำนวณ drain/รีเจน/น้ำหนัก/ผลของสกิลด้วย `ServerTick(dt)` และ правилаใน `ItemRules` ฝั่ง client อ่านค่าที่ replicate แล้วเท่านั้น (ใช้ตัดสินว่าจะวิ่ง/กระโดดได้ไหมผ่าน `CanSprint`/`CanJump` และสร้าง prompt/ข้อความ HUD จาก `ItemRules` แบบเดียวกับ Plans 3–4) ฝั่ง UI ใช้ `PlayerHud` (uGUI สร้างด้วยโค้ด: แผงมุมซ้ายบน Mana/Stamina/Weight/Hand/Potions/Hint + prompt ล่างกลางจอ) และ `ItemInteractor` (บน prefab `NetworkPlayer` ทำงานเฉพาะ `IsOwner`: raycast 4 ม. หา `ItemShopView` กด **E** ซื้อ; ปุ่ม **F** ใช้ไอเทมที่เลือก, **Q** วนเลือกไอเทม, **G** ดื่มยามานา, **T** ทิ้งไอเทมที่เลือก) ส่วนฉาก `Coop_Test` ได้ `ItemShop` (แท่นขาย greybox 5 แท่นที่ผนังเหนือ) + `PlayerHud` และ `CoopTestSceneBuilder` เรียก `ItemCatalogBuilder.Build()` ให้ asset ไอเทมมีอยู่เสมอ

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่ ไม่แก้ asmdef** (ไม่ใช้ `Unity.Collections` — สถานะบนเน็ตเวิร์กเก็บเป็น index ของแคตตาล็อก ไม่ใช่ string)

**Spec:** `docs/superpowers/specs/2026-12-14-chromademo-design-v2.md` (GDD ฉบับล่าสุด — §4 ตาราง "ไอเทมสกิล" [2 ประเภท: พาสซีฟ/แอ็กทีฟ + ทุกชิ้นมีค่าสถานะและข้อดี-ข้อเสียต่างกัน], "มานา" [ฟื้นช้า ๆ เอง + ยามานา], "การแบกของ" [น้ำหนัก + Stamina: ยิ่งขนของเยอะ Stamina ยิ่งลดเร็วขึ้น], §5.3 ระบบไอเทม [rarity Common → Legendary → Mythic, คทาพายุ/ไอเทมพ่นน้ำ/แหวนรากน้ำ, สกิลใช้กับนา], §5.3.1 การแบกของ น้ำหนัก และ Stamina [วิ่ง/กระโดดใช้ Stamina, กระเป๋า/ความจุอัปเกรดได้], §5.4 มานา [ฟื้นช้า ๆ เอง, ยามานาซื้อหรือคราฟต์], §5.8 ทำคล่าว ๆ ก่อน/แยกข้อมูลเป็น ScriptableObject, §7 ตัวเลขที่ผู้ออกแบบตัดสินใจเอง) + "จุดต่อยอดกับ Plan 5" ใน `docs/superpowers/plans/2026-12-15-farming.md` และ `2026-12-15-economy-tax.md`

**ขอบเขตแผนนี้ (Plan 5 เท่านั้น):** ข้อมูลไอเทม ScriptableObject (3 ชิ้นเริ่มต้นตาม GDD + rarity ครบ 3 ระดับ) + กติกาน้ำหนัก/Stamina/มานา/กระเป๋า/ราคา/ข้อความ (`ItemRules`) + `PlayerInventory` ต่อผู้เล่น (server-authoritative, sync ผ่าน NGO, late-join ได้สถานะตัวเอง) + ผลของไอเทม 3 ชิ้นเริ่มต้นกับนา (ผ่าน `FarmManager.ServerApplyAction`/`Harvested.ActorClientId`) + มานา (regen + potion) + น้ำหนักเทียบความจุ + Stamina gating ใน `FirstPersonController` (วิ่ง/กระโดด) + `PlayerHud` + `ItemInteractor` + แท่นขาย greybox `ItemShop` ในฉาก + `ItemCatalogBuilder`/`ItemAreaBuilder` + เทสต์ PlayMode + ตรวจรับ 2 อินสแตนซ์
**ไม่อยู่ในแผนนี้:** ดันเจี้ยน/ห้อง/NPC ลึกลับตัวจริง/มอน/ดรอป/ร้านขายในดันเจี้ยน (Plan 6 — แผนนี้แค่ `ServerBuyWithSpecialMoney` ที่เช็ค `InDungeon`), มอน/ต่อสู้/ตาย-ร่าง-ชุบ/ไวป์ (Plan 7), คราฟต์ที่โต๊ะทำงาน/สูตรคราฟต์/สกิลส่งผลถึงเพื่อน-เป็นบริเวณ/แปรรูปชิ้นส่วนมอนเป็นปุ๋ย (Plan 8 — แผนนี้สกิลเริ่มต้นเป็นแบบ "ทั้งฟาร์ม"/รอบตัวผู้เล่นก่อน), เซฟ/โหลด (Plan 9), HUD/เมนูเต็มรูปแบบ/ปุ่มคลิก UI/โมเดล low-poly จริง/เสียง/เอฟเฟกต์/สมดุล (Plan 10), การทิ้งไอเทมลงพื้นเป็น world pickup (Plan 6 — แผนนี้ T = ไอเทมหายไปจากกระเป๋า), กระเป๋าเงินรายผู้เล่น (เงินยังกองกลางทีมเหมือนเดิม), ข้าวในกระเป๋ารายคน (ข้าวยังเป็น `FarmManager.RiceStock` ของทีมเหมือนเดิม), แก้ Movement speed ตามน้ำหนัก (แผนนี้น้ำหนักมีผลกับอัตราลด Stamina ตาม GDD §5.3.1 เท่านั้น)

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- **ห้ามเพิ่ม package** และห้ามแก้ `Packages/manifest.json`; ห้ามแก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests`) — ห้ามใช้ namespace `Unity.Collections` (asmdef ไม่ได้อ้างถึง) ให้เก็บ id ไอเทมบนเน็ตเวิร์กเป็น `ushort ItemIndex` (index ใน `ItemDatabase` ที่เรียงตาม `Id` แบบ ordinal) และส่ง index ผ่าน RPC แทน string
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรง IP:port พอร์ตดีฟอลต์ **7777**; ไม่มี dedicated server, ไม่มี Relay/Lobby
- **Server-authoritative (host-authoritative):** สถานะต่อผู้เล่นทั้งหมด (`_items`, `_selectedIndex`, `_mana`, `_stamina`, `_manaPotions`, `_bagLevel`) เป็น `NetworkVariable`/`NetworkList` ที่ write permission = Server บน `PlayerInventory` (อยู่บน prefab `NetworkPlayer` ซึ่ง owner = client เจ้าของตัวละคร — เขียนจาก server เท่านั้น); client ส่งได้แค่เจตนาผ่าน `[ServerRpc]` (RequireOwnership = true โดย default → เฉพาะเจ้าของตัวละครเรียกได้): `RequestCycleSelectionServerRpc`, `RequestDropSelectedServerRpc`, `RequestUseSelectedServerRpc`, `RequestUseManaPotionServerRpc`, `RequestBuyServerRpc(ShopOfferKind, int itemIndex)`, `SetSprintingServerRpc(bool)`, `RequestJumpServerRpc`; เมธอด `ServerCycleSelection`, `ServerDropSelected`, `ServerUseSelected`, `ServerUseManaPotion`, `ServerBuy`, `ServerBuyWithSpecialMoney`, `ServerTick`, `ServerSetSprinting`, `ServerApplyJump` เรียกได้เฉพาะบน server (ไม่ใช่ server → `ItemActionResult.NotServer` / `false`) — ไม่มี ClientRpc ที่เปลี่ยนสถานะ ไม่มีคีย์ลัดฝั่ง client ให้เพิ่มไอเทม/มานา/Stamina/เงิน
- **การเคลื่อนที่ยังเป็นแบบ Plan 1 (owner-driven):** `FirstPersonController` จำลองการเดิน/วิ่ง/กระโดดบน owner ผ่าน `CharacterController` + `NetworkTransform` (Owner authority) เหมือนเดิม; แผนนี้เพิ่มเพียง "ขออนุญาตจากค่าที่ replicate": วิ่งได้เมื่อ `CanSprint` (`Stamina > 0`), กระโดดได้เมื่อ `CanJump` (`Stamina + 0.0001 >= JumpDrainFor(weight, capacity)`) และรายงานสถานะวิ่ง (`NotifySprinting(bool)` เมื่อเปลี่ยน) / แจ้งกระโดด (`NotifyJump()` ขณะกระโดดจริง) ไป server — server เป็นผู้หัก/รีเจน Stamina เองด้วยนาฬิกาของ server ใน `ServerTick(dt)` (ไม่เชื่อ dt จาก client); เมื่อ `PlayerInventory` ไม่มีอยู่ (เช่นฉาก `Phase1_Test`) `FirstPersonController` ทำงานเหมือนเดิมทุกประการ (walk 4 / sprint 6.5 / jump 1.2)
- **ค่าตัวเลขทั้งหมด (pin ใน `ItemRules` ที่เดียว — ปรับสมดุลที่ Plan 10):**
  - มานา: `MaxMana = 100f`, `ManaRegenPerSecond = 2f`, `ManaPotionRestore = 40f`, `ManaPotionWeight = 0.5f`, `ManaPotionPrice = 10`
  - Stamina: `MaxStamina = 100f`, `SprintStaminaPerSecond = 10f`, `JumpStaminaCost = 12f`, `StaminaRegenPerSecond = 6f`, `StaminaRegenDelaySeconds = 1f`
  - น้ำหนัก/กระเป๋า: `WeightDrainPenalty = 0.75f`, `BaseCapacity = 10f`, `BagUpgradeCapacity = 5f`, `MaxBagLevel = 3`, `BagUpgradePrice = 25`, `WeightEpsilon = 0.0001f`
  - อื่น ๆ: `InteractRange = EconomyRules.InteractRange` (= 4f), `GameOverShopText = "Shop closed - game over"`, `NoHandText = "(none)"`
  - สูตร: `CapacityFor(bagLevel) = BaseCapacity + clamp(bagLevel, 0, MaxBagLevel) * BagUpgradeCapacity` (0→10, 1→15, 2→20, 3→25); `LoadMultiplier(weight, capacity)`: weight ≤ 0 → `1f`; capacity ≤ 0 → `1f + WeightDrainPenalty`; ไม่งั้น `1f + WeightDrainPenalty * clamp01(weight / capacity)` (ว่าง 1.0, เต็มความจุ 1.75); `SprintDrainPerSecond = SprintStaminaPerSecond * LoadMultiplier`; `JumpDrainFor = JumpStaminaCost * LoadMultiplier`; น้ำหนักเกินความจุเช็ค `weight + added > capacity + WeightEpsilon` (เท่ากันพอดีผ่าน)
  - `NextMana(mana, maxMana, dt, bonusPerSecond)`: maxMana ≤ 0 → 0; m = clamp(mana, 0, maxMana); dt ≤ 0 → m; ไม่งั้น `min(maxMana, m + (ManaRegenPerSecond + max(0, bonusPerSecond)) * dt)`
  - `NextManaAfterPotion(mana, maxMana)`: maxMana ≤ 0 → 0; ไม่งั้น `min(maxMana, max(0, mana) + ManaPotionRestore)`
  - `DrainSprint(stamina, dt, weight, capacity)`: s = max(0, stamina); dt ≤ 0 → s; ไม่งั้น `max(0, s - SprintDrainPerSecond * dt)`; `SpendJump`: `max(0, max(0, stamina) - JumpDrainFor)`; `RegenStamina(stamina, maxStamina, dt)`: maxStamina ≤ 0 → 0; s = clamp(stamina, 0, maxStamina); dt ≤ 0 → s; ไม่งั้น `min(maxStamina, s + StaminaRegenPerSecond * dt)`; `CanSprint(stamina) = stamina > 0f`; `CanJump(stamina, weight, capacity) = stamina + WeightEpsilon >= JumpDrainFor(weight, capacity)`
  - **ลำดับใน `ServerTick(dt)`:** (1) มานา: `NextMana(mana, MaxMana, dt, PassiveManaRegenBonus)` (2) ถ้า `_sprinting`: `DrainSprint(...)`, `_timeSinceDrain = 0`, ถ้า stamina ≤ 0 → `_sprinting = false`; ไม่งั้น `_timeSinceDrain += dt`, ถ้า `_timeSinceDrain >= StaminaRegenDelaySeconds` → `RegenStamina(..., dt)` (3) pulse ของพาสซีฟ (ดู Task 3)
- **ข้อมูลไอเทมเริ่มต้น (สร้างโดย `ItemCatalogBuilder` เป็น asset ที่ `Assets/Resources/Items/` — ค่าตรงตามตารางนี้เป๊ะ):**

| ฟิลด์ | `water_sprayer` | `storm_staff` | `mana_root_ring` |
|---|---|---|---|
| DisplayName | `Water Sprayer` | `Storm Staff` | `Mana Root Ring` |
| Rarity | `Common` | `Legendary` | `Mythic` |
| Type | `Active` | `Active` | `Passive` |
| Effect | `WaterAll` | `HarvestAll` | `WaterNearbyPulse` |
| Weight | `3f` | `8f` | `1.5f` |
| ManaCost | `20f` | `30f` | `8f` (ต่อ pulse) |
| Radius | `0f` | `0f` | `5f` |
| Interval | `0f` | `0f` | `2f` |
| ManaRegenBonus | `0f` | `0f` | `0.5f` |
| Price | `20` | `30` | `45` |
| Pros | `Waters every seeded plot at once.` | `Harvests every ripe plot at once.` | `Automatically waters nearby seeded plots while carried; +0.5 mana/s.` |
| Cons | `Costs 20 mana; 3 kg.` | `Heavy (8 kg) so stamina drains faster; costs 30 mana.` | `Drains 8 mana every 2 s while it waters; 1.5 kg.` |

  - Description (ไม่ทดสอบข้อความเป๊ะ แค่ต้องไม่ว่าง): sprayer `"Sprays a wide jet of water over every seeded plot on the farm."`, staff `"Calls a storm that harvests every ripe plot on the farm in one sweep."`, ring `"Water roots pulse around the wearer, slowly watering seeded plots and draining mana."`
  - ราคา/ของที่ขายในร้าน greybox (แท่น `ItemShop`): `ManaPotion` 10, `WaterSprayer` (Gear `water_sprayer`) 20, `StormStaff` (Gear `storm_staff`) 30, `ManaRootRing` (Gear `mana_root_ring`) 45, `BagUpgrade` 25 — จ่ายด้วยเงินปกติของทีมผ่าน `EconomyManager.ServerSpendMoney`
- **ผลของไอเทม (server-only, ผ่าน `FarmManager.ServerApplyAction(i, action, OwnerClientId)` เสมอ เพื่อให้ `FarmPlotChange.ActorClientId`/`FarmHarvest.ActorClientId` = ผู้ใช้ และเคารพ `IsFarmOpen`/`IsSeized` เดิม):**
  - `HarvestAll` (Active): ต้องเลือกไอเทมนี้ในช่องมือ (selected) + มานาพอ (`CheckUseActive`) + farm มีอยู่ (`NoFarm`) + `farm.IsFarmOpen` (`FarmClosed`) + มีแปลง `Grown` อย่างน้อย 1 → `ServerApplyAction(i, FarmAction.Harvest, OwnerClientId)` ทุกแปลง `Grown`, หักมานา `item.ManaCost` ครั้งเดียว, คืน `Ok`; ถ้าไม่มีแปลงให้ทำ → `NothingToDo` และ **ไม่**หักมานา
  - `WaterAll` (Active): เหมือนกันแต่เป้าเป็นแปลง `Seeded` → `FarmAction.Water`
  - `WaterNearbyPulse` (Passive — ได้ผลเมื่อ "พกไว้" โดยไม่ต้องเลือก): `_pulseTimer += dt`; ทุกครั้งที่ครบ `item.Interval` (2 วิ): ถ้ามานา + `WeightEpsilon` ≥ `item.ManaCost` และ farm มี + `IsFarmOpen` + มีแปลง `Seeded` ในระยะ `item.Radius` (5 ม.) จากตำแหน่งผู้เล่น (`transform.position` ของ `PlayerInventory` — player มี `NetworkTransform` แล้ว) → เลือกแปลงที่ใกล้สุด → `ServerApplyAction(index, FarmAction.Water, OwnerClientId)` สำเร็จ → หักมานา `item.ManaCost`; ถ้าเงื่อนไขใดไม่ครบ → ไม่ทำอะไร ไม่หักมานา (timer ยังเดินต่อ); ใช้ `FindObjectsByType<FarmPlotView>` หาตำแหน่งแปลง (ข้าม view ที่ `PlotIndex` นอกช่วง farm)
  - `BagUpgrade`: `bagLevel < MaxBagLevel`, จ่าย `BagUpgradePrice` แล้ว `_bagLevel + 1`
  - `ManaPotion`: `CheckPotionUse` (potions > 0, มานายังไม่เต็ม) → `_manaPotions - 1`, `_mana = NextManaAfterPotion`
- **การดรอป (T) แบบ greybox:** `ServerDropSelected` ลบไอเทมที่เลือกออกจาก `_items` ถาวร (Plan 6 จะเปลี่ยนเป็น world pickup); ไม่คืนเงิน; `_selectedIndex` ปรับให้อยู่ในช่วง (เหลือ 0 ชิ้น → `-1`; ถ้า index เกินจำนวนใหม่ → count - 1)
- **การซื้อ (`ServerBuy` เงินปกติ / `ServerBuyWithSpecialMoney` เงินพิเศษสำหรับ Plan 6):** ต้องมี `EconomyManager` (`NoEconomy`), ถ้าใช้เงินพิเศษต้อง `economy.InDungeon == true` (`NotInDungeon`); ตรวจ `ItemRules.CheckGearPurchase` / `CheckPotionPurchase` / `CheckBagUpgradePurchase` ด้วย `availableMoney` = `Money` หรือ `SpecialMoney` และ `gameOver = economy.IsGameOver` ก่อนจ่าย; จ่ายผ่าน `EconomyManager.ServerSpendMoney(price)` หรือ `ServerSpendSpecialMoney(price)` (price ≤ 0 → ไม่เรียก จ่ายฟรี); map `EconomyActionResult` → `ItemActionResult` (`Ok`, `InsufficientFunds`, `GameOver`, `NotInDungeon`, `NotServer`, อื่น ๆ → `InvalidOffer`); ซื้อ Gear ห้ามซ้ำ (`AlreadyOwned`); id ต้องอยู่ใน `ItemDatabase` (`InvalidItem`) และยาว ≤ 24 ตัวอักษร
- **ปุ่มควบคุม (Input System actions สร้างในโค้ด):** `E` = `<Keyboard>/e` ซื้อที่แท่น `ItemShopView` (raycast 4 ม. เหมือน `FarmInteractor`/`EconomyInteractor`), `F` = `<Keyboard>/f` ใช้ไอเทมที่เลือก (แอ็กทีฟ), `G` = `<Keyboard>/g` ดื่มยามานา, `Q` = `<Keyboard>/q` วนเลือกไอเทม (`SelectedIndex` 0→1→…→0; ว่าง → `-1`), `T` = `<Keyboard>/t` ทิ้งไอเทมที่เลือก; ทั้งหมดทำงานเฉพาะเมื่อ `CursorAllowsInteraction` (cursor ล็อกอยู่ — Esc ปลดล็อกแล้วทุกปุ่มไม่มีผลและ prompt หาย); `R` (restart ตอนเกมโอเวอร์) ยังเป็นของ `EconomyInteractor` เหมือนเดิม
- **ห้ามแตะไฟล์ของเพื่อนร่วมทีม (เสียง):** ห้ามแก้/ย้าย/ลบทุกไฟล์ใน `Assets/Scripts/Audio/` และ `Assets/Editor/AudioNetPrefabBuilder.cs`; `Assets/Editor/CoopTestSceneBuilder.cs` มี block เสียง (`AudioManager`/`AudioDirector`/`AudioBootstrap`/`AudioNetPrefabBuilder`) — **ห้ามเขียนทับ/ลบ/สลับบรรทัดเดิมทุกบรรทัด** แผนนี้เพิ่ม block ไอเทมต่อท้าย block เศรษฐกิจเท่านั้น; หลัง rebuild ฉาก `AudioSceneTests` ต้องผ่านเหมือนเดิม
- **ไฟล์เดิมที่แก้ได้ (เฉพาะที่ระบุ):** runtime: `Assets/Scripts/Player/FirstPersonController.cs` (เฉพาะ Stamina gating + notify — walk/sprint/jump ปกติต้องไม่เปลี่ยน); editor: `Assets/Editor/NetworkPlayerPrefabBuilder.cs` (เพิ่ม `PlayerInventory` + `ItemInteractor`), `Assets/Editor/CoopTestSceneBuilder.cs` (แทรก block ไอเทมต่อท้าย block เศรษฐกิจ); **ห้ามแก้ไฟล์ runtime อื่นทั้งหมด** (`Assets/Scripts/Network/*`, `DayNight/*`, `Farm/*`, `Economy/*`, `Audio/*`, `Player/` อื่น ๆ) และห้ามแก้ไฟล์เทสต์เดิมใด ๆ; ฉาก `Coop_Test.unity` และ prefab สร้างใหม่ผ่าน builder เท่านั้น (ห้ามแก้มือ)
- **เครื่องมือ/เครื่อง:** RAM 16GB — ก่อน rebuild prefab/ฉาก หรือรันเทสต์ ให้ตรวจ `unity status` และตรวจว่า Editor ว่าง (โหมด Play หยุดอยู่, ฉากไม่ dirty/บันทึกแล้ว, ไม่มีเพื่อนร่วมทีมค้างอยู่) ห้ามเปิด Unity instance ซ้อน; รัน builder ผ่าน Editor (`unity open "D:\Downloads\UnityProjects\ChromaDemo" --until-ready` แล้วเรียกเมนู `ChromaDemo > …` หรือ `unity command` ถ้ามีคำสั่งเรียกเมนู) และรันเทสต์ด้วย `unity test --mode PlayMode -o TestResults/<ชื่อ>.xml` (CLI ใช้ batchmode — ต้อง `unity close` Editor ของเราก่อน; ถ้ามี Editor ของเพื่อนร่วมทีมเปิด پروเจกต์อยู่ ห้ามเปิดซ้อน ให้ใช้ Test Runner ใน Editor หรือ `unity command` กับ instance ที่เปิดอยู่) หรือ Test Runner ใน Editor (Window > General > Test Runner > แท็บ PlayMode > Run All)
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-items/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; ไฟล์ runtime ใหม่อยู่ใน `Assets/Scripts/Items/`, editor ใหม่อยู่ใน `Assets/Editor/`
- UI ใช้ legacy uGUI (`Text`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; HUD ไม่มีปุ่ม/InputField จึงไม่ต้องสร้าง EventSystem เพิ่ม; ใช้ `Time.deltaTime` ตามสไตล์เดิม; ข้อความตัวเลขทุกอันใช้ `CultureInfo.InvariantCulture`
- ทุกชื่อคลาส/เมธอด/ค่า/ชื่อ GameObject/ข้อความ ที่ระบุในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — เทสต์เดิมทั้งหมดในโปรเจกต์ (262/262 รวมเทสต์ Audio ของเพื่อนร่วมทีม; อาจมีเทสต์ Audio เพิ่มจากเพื่อนร่วมทีมระหว่างทาง) + **46 test methods ใหม่** (ดูรายการในแต่ละ task)

## Review Focus

1. **ซื้อของตอนไม่มีเงิน / หนักเกินความจุ / มีอยู่แล้ว / เกมโอเวอร์** — server ต้องปฏิเสธ (`InsufficientFunds` / `Overweight` / `AlreadyOwned` / `GameOver`) โดยไม่หักเงิน ไม่เพิ่มไอเทม/ยา/เลเวลกระเป๋า; prompt ที่แท่นต้องแสดงเหตุผลและกด E ไม่มีผล; น้ำหนักเท่าความจุพอดีซื้อได้ (+0.01 เกินไม่ได้) → `ItemRulesTests.CheckGearPurchase_RespectsRules`, `CheckPotionAndBagUpgrade_RespectRules`, `ResolveShopPrompt_FormatsTexts` (Task 1), `PlayerInventoryHostTests.Host_BuyGear_DeductsMoney_AddsItem_AndBlocksDuplicate`, `Host_WeightLimit_BlocksOverweight_AndBagUpgradeRaisesCapacity`, `Host_BuyWithSpecialMoney_RequiresDungeonAndSpecialFunds` (Task 3), `EconomyInteractor`-style: `ItemInteractorTests.Interact_PotionStation_ShowsInsufficientFundsAndOverweight`, `Interact_BagUpgradeStation_BuysUpgrade_ThenMaxLevel` (Task 5)
2. **มานา/Stamina ไม่ติดลบ ไม่เกินเพดาน และรีเจนตามเวลา** — potion ตอนมานาเต็มต้องไม่ถูกกิน (`ManaFull`), ไม่มียาที่กดแล้วไม่หาย (`NoPotion`), stamina วิ่งถึง 0 ต้องหยุดวิ่งเองและกันการกระโดด, รีเจนหลังดีเลย์ 1 วิ, แบกหนัก drain เร็วขึ้น (`LoadMultiplier`) → `ItemRulesTests.ManaRegen_UsesBonusAndClamps`, `ManaPotion_RestoresAndValidates`, `LoadMultiplier_AndDrain_IncreaseWithWeight`, `SprintAndJumpStamina_NeverGoNegative_AndIgnoreNegativeDt` (Task 1), `PlayerInventoryHostTests.Host_ManaRegen_AndPotionUse`, `Host_StaminaDrain_ScalesWithLoad_JumpCost_AndRegenDelay` (Task 3), `PlayerStaminaMovementTests` (Task 5)
3. **ใช้สกิลแอ็กทีฟผิดจังหวะ/ไม่มีเป้า/ฟาร์มปิด/มานาไม่พอ** — ต้องไม่หักมานาและไม่เปลี่ยนแปลง: เลือกพาสซีฟแล้วกด F → `NotActive`; ไม่มีไอเทม → `NoSelection`; มานาไม่พอ → `NoMana`; ไม่มีแปลงให้ทำ → `NothingToDo`; ฟาร์มถูกยึด/ปิด → `FarmClosed`; เก็บเกี่ยวสำเร็จต้องผ่าน `FarmManager.Harvested` โดย `ActorClientId` = ผู้ใช้ → `ItemRulesTests.CheckUseActive_RequiresActiveItemAndMana` (Task 1), `PlayerInventoryHostTests.Host_UseSelected_RequiresActiveItem_AndSkipsEmptyTargets`, `Host_UseSelected_InsufficientMana_DoesNotChangePlots`, `Host_StormStaff_HarvestsAllRipePlots_WithActorId`, `Host_WaterSprayer_WatersAllSeededPlots` (Task 3)
4. **แหวนรากน้ำ (พาสซีฟ) ต้องรดเฉพาะแปลง Seeded ในระยะ หักมานาเมื่อรดจริงเท่านั้น และหยุดเมื่อมานาต่ำ/ฟาร์มปิด** — ไม่รดแปลงไกลเกิน 5 ม., ไม่หักมานาถ้าไม่มีเป้า, ไม่ทำตอน seized, pulse ทุก 2 วิ, passive regen +0.5/s ถูกคิด → `PlayerInventoryHostTests.Host_ManaRootRing_PulsesNearbySeededPlot_AndDrainsMana`, `Host_ManaRootRing_StopsWhenManaLowOrFarmClosed` (Task 3)
5. **สิทธิ์/server-authority + late join/leave/Esc + ของเดิมไม่พัง** — เมธอด `Server*` บน unspawned/ไม่ใช่ server ต้องได้ `NotServer`/`false`; การกระทำทุกอย่างเปลี่ยนผ่าน `[ServerRpc]` เท่านั้น; host ออกแล้ว `PlayerCanvas` ต้องซ่อนและ `PlayerInventory` หายจากฉาก; host ใหม่เริ่มสะอาด (Mana 100, Stamina 100, Weight 0.0/10.0, Hand (none), Potions 0); Esc ปลดล็อกเมาส์แล้ว E/F/Q/G/T ไม่ทำอะไรและ prompt หาย; ฉากต้องยังมี Audio block/`AudioBootstrap`/`EconomyBootstrap`/`FarmBootstrap`/`DayNightBootstrap` ครบ; Phase1_Test เดิน/วิ่ง/กระโดดเหมือนเดิม → `PlayerInventoryHostTests.Unspawned_RejectsCalls_AndExposesDefaults`, `Host_RequestRpcs_RouteOwnerIntents` (Task 3), `ItemInteractorTests.CursorUnlock_Esc_ClearsPrompt_AndBlocksKeys` (Task 5), `ItemSceneTests` (Task 6) + ตรวจ 2 อินสแตนซ์ (Task 6 Step 6) + `FirstPersonControllerPlayModeTests`/`AudioSceneTests` เดิม

## จุดต่อยอดกับ Plan 6–10 (ออกแบบไว้ในแผนนี้แล้ว)

- **Plan 6 — ดันเจี้ยน/NPC ลึกลับ:** NPC ในดันเจี้ยนขายของ/ยามานาด้วยเงินพิเศษ: เรียก `PlayerInventory.ServerBuyWithSpecialMoney(offerKind, itemId)` (ต้องมี `EconomyManager.ServerSetInDungeon(true)` แล้ว) — โปรโมท prompt ในดันเจี้ยนใช้ `ItemRules.ResolveShopPrompt` เดิมได้; การดรอปของ (`ServerDropSelected`) เปลี่ยนเป็น spawn world pickup ที่ตำแหน่งผู้เล่น; `ItemShopView` เป็น marker เดียวกับ `EconomyStationView` — NPC station สร้าง `ItemShopView` เพิ่มได้เลย; late join ระหว่างคืนได้สถานะกระเป๋า/มานา/Stamina ของตัวเองจาก NetworkVariable อยู่แล้ว
- **Plan 7 — มอน/ต่อสู้/ตาย-ชุบ/ไวป์:** ไวป์/รีสตาร์ตใช้ `EconomyManager.ServerRestartRun()` — Plan 7 เรียก `PlayerInventory.ServerResetForNewRun()` (ดู Task 3) เพิ่มให้ทุกผู้เล่นกลับค่าเริ่มต้น (มานาเต็ม, Stamina เต็ม, กระเป๋าว่าง, potion 0, bag level 0) หรือเพิ่มใน `ServerRestartRun` ผูก reason; การตาย/ร่าง: `PlayerInventory.ServerSetActive(bool)` ยังไม่ทำในแผนนี้ (Plan 7 เพิ่มได้)
- **Plan 8 — คราฟต์/สกิลเต็มรูปแบบ:** เพิ่ม `ItemEffectKind` ใหม่ + case ใน `PlayerInventory.ServerUseSelected`/`ServerTick` (สกิลเป็นบริเวณ/โดนเพื่อน/แปรรูปปุ๋ย → เรียก `FarmManager.ServerAddFertilizer(amount)` ตาม Plan 3 hook); สูตรคราฟต์สร้าง `ItemDefinition` asset ใหม่ผ่าน `ItemCatalogBuilder` (หรือ builder แยก) — `ItemDatabase` โหลดอัตโนมัติ (index เรียงตาม Id ใหม่ทั้งเซิร์ฟเวอร์/ไคลเอนต์จาก build เดียวกัน); ไอเทมชิ้นใหม่ใช้ `ItemDefinition.Configure(...)` + `ItemRules` เดิม
- **Plan 9 — เซฟ/โหลด:** ฟิลด์ที่ต้องเซฟต่อผู้เล่น = `_items` (เป็น id ผ่าน `GetItemId(i)`), `_selectedIndex`, `_mana`, `_stamina`, `_manaPotions`, `_bagLevel` (ทั้งหมด NetworkVariable/NetworkList บน `PlayerInventory`) + `PlayerInventory.ConfigureServer(mana, stamina, potions)` ใช้ตั้งค่าเริ่มต้นตอนโหลดได้; `_bagLevel` ใช้ `ServerRestoreState(...)` หรือเซ็ตผ่านเซิร์ฟเวอร์ตอน spawn
- **Plan 10 — HUD เต็ม/ศิลป์/เสียง:** แทนข้อความใน `ItemRules.Format*`/`ResolveShopPrompt`/`FormatActionHint`, โครงสร้าง UI ใน `PlayerHud`, วัสดุ/ทรงแท่นขายใน `ItemAreaBuilder`, ข้อมูลสมดุลใน `ItemRules` + asset `Assets/Resources/Items/*.asset`; event `FarmManager.Harvested`/`FarmPlotChange` (ActorClientId = ผู้ใช้) ใช้เล่นเสียง/เอฟเฟกต์ตอนใช้คทาพายุ/ไอเทมพ่นน้ำได้ทันที

---

## File Structure (Plan 5)

**สร้างใหม่ — runtime (`Assets/Scripts/Items/`)**
- `ItemTypes.cs` — `enum ItemRarity { Common, Legendary, Mythic }`, `enum ItemType { Passive, Active }`, `enum ItemEffectKind { None, HarvestAll, WaterAll, WaterNearbyPulse }`, `enum ShopOfferKind { None, Gear, ManaPotion, BagUpgrade }`, `enum ItemActionResult { Ok, NotServer, InvalidOffer, InvalidItem, AlreadyOwned, Overweight, InsufficientFunds, NoEconomy, GameOver, NotInDungeon, MaxBagLevel, NoSelection, NotActive, NoMana, NothingToDo, NoFarm, FarmClosed, NoPotion, ManaFull }`, `struct CarriedItem : IEquatable<CarriedItem>` (`ushort ItemIndex`), `readonly struct ShopPrompt`
- `ItemDefinition.cs` — `ScriptableObject` ข้อมูลไอเทม 1 ชิ้น (id, displayName, description, rarity, type, effect, weight, manaCost, radius, interval, manaRegenBonus, price, pros, cons) + `Configure(...)`
- `ItemRules.cs` — กติกาน้ำหนัก/Stamina/มานา/ราคา/การซื้อ/การใช้ active/potion + ข้อความ prompt/HUD/hint แบบ static ล้วน
- `ItemDatabase.cs` — static registry โหลด `Resources/Items` เรียงตาม `Id` (ordinal): `All`, `Count`, `Find(id)`, `FindByIndex(index)`, `IndexOf(id)`, `Reload()`
- `PlayerInventory.cs` — `NetworkBehaviour` ต่อผู้เล่น (on `NetworkPlayer` prefab): รายการไอเทม/ช่องมือ/มานา/Stamina/น้ำหนัก/ความจุ/potions, `ServerTick`, `Server*` operations, `Request*` RPCs, `NotifySprinting`/`NotifyJump`, effect ของไอเทมกับ farm, ซื้อด้วยเงินปกติ/เงินพิเศษ, ผูก `FarmManager`/`EconomyManager`
- `ItemShopView.cs` — marker บน GameObject แท่นขาย (`offerKind` + `itemId` + `Configure`)
- `PlayerHud.cs` — HUD ขั้นต่ำ uGUI: `PlayerCanvas/PlayerPanel/{ManaText,StaminaText,WeightText,HandText,PotionText,HintText}` (มุมซ้ายบน) + `PlayerPromptPanel/PromptText` (ล่างกลางจอ y=152 ซ่อนเมื่อว่าง), ซ่อนเมื่อยังไม่ผูก `PlayerInventory`
- `ItemInteractor.cs` — `NetworkBehaviour` บน prefab `NetworkPlayer` (ทำงานเฉพาะ `IsOwner`): raycast 4 ม. หา `ItemShopView` (E ซื้อ), F/Q/G/T, ผูก/ยกเลิกผูก `PlayerHud`, ส่ง prompt ไป HUD

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `ItemCatalogBuilder.cs` — สร้าง/อัปเดต `Assets/Resources/Items/{water_sprayer,storm_staff,mana_root_ring}.asset` (เมนู `ChromaDemo/Items/Rebuild Item Catalog`)
- `ItemAreaBuilder.cs` — สร้างวัสดุ `Assets/Materials/Items/*.mat` (5 วัสดุ) + แท่นขายฉาก `ItemShop/Stations/Station_ManaPotion|Station_WaterSprayer|Station_StormStaff|Station_ManaRootRing|Station_BagUpgrade` (BoxCollider + `ItemShopView` + ลูก `Body`) เรียกจาก `CoopTestSceneBuilder`

**สร้างใหม่ — generated by builders**
- `Assets/Resources/Items/water_sprayer.asset`, `storm_staff.asset`, `mana_root_ring.asset`
- `Assets/Materials/Items/M_ManaPotion.mat`, `M_WaterSprayer.mat`, `M_StormStaff.mat`, `M_ManaRootRing.mat`, `M_BagUpgrade.mat`
- `Assets/Resources/Network/NetworkPlayer.prefab` (สร้างใหม่ — ของเดิม + `PlayerInventory` + `ItemInteractor`)
- `Assets/Scenes/Coop_Test.unity` (สร้างใหม่ — เพิ่ม `ItemShop`, `PlayerHud`; **คง block เสียง + ของเดิมทุกบรรทัด**)

**แก้ไข**
- `Assets/Scripts/Player/FirstPersonController.cs` — เพิ่ม `_inventory` (cache `GetComponent<PlayerInventory>()` ใน `Awake`), `_reportedSprinting`, gating วิ่ง/กระโดดด้วย `CanSprint`/`CanJump` เมื่อ `_inventory` มีและ `IsSpawned`, รายงาน `NotifySprinting(bool)` เมื่อสถานะเปลี่ยน (รวมตอน `OnDisable`) และ `NotifyJump()` ตอนกระโดดจริง — walk/sprint/jump เดิมไม่เปลี่ยนเมื่อไม่มี `PlayerInventory`
- `Assets/Editor/NetworkPlayerPrefabBuilder.cs` — เพิ่ม `PlayerInventory` + `ItemInteractor` (ผูก `playerCamera`) บน root (ไม่แตะส่วนอื่น)
- `Assets/Editor/CoopTestSceneBuilder.cs` — แทรก block ไอเทมต่อท้าย block เศรษฐกิจ (ก่อน `EditorSceneManager.MarkSceneDirty(scene);`): `ItemCatalogBuilder.Build();` + `ItemAreaBuilder.BuildStations();` + GameObject `PlayerHud` (`AddComponent<PlayerHud>()`) — ของเดิมทุกบรรทัดรวม block เสียงคงไว้

**Tests (`Assets/Tests/PlayMode/` — ไฟล์ใหม่ทั้งหมด ไม่แตะไฟล์เดิม)**
- Task 1: `ItemRulesTests.cs` (13 methods)
- Task 2: `ItemCatalogTests.cs` (2 methods)
- Task 3: `PlayerInventoryHostTests.cs` (15 methods)
- Task 4: `PlayerHudTests.cs` (2 methods)
- Task 5: `ItemInteractorTests.cs` (10 methods), `PlayerStaminaMovementTests.cs` (2 methods)
- Task 6: `ItemSceneTests.cs` (2 methods)
- รวม **46 methods ใหม่**; พอร์ตเทสต์ใหม่: 47912 (`PlayerInventoryHostTests`), 47913 (`PlayerHudTests`), 47914 (`ItemInteractorTests`), 47915 (`PlayerStaminaMovementTests`), 47916 (`ItemSceneTests`)

---

### Task 1: ข้อมูล/ชนิด/กติกาไอเทม — `ItemTypes` + `ItemDefinition` + `ItemRules` (C# ล้วน)

**Files:**
- Create: `Assets/Scripts/Items/ItemTypes.cs`, `Assets/Scripts/Items/ItemDefinition.cs`, `Assets/Scripts/Items/ItemRules.cs`
- Test: `Assets/Tests/PlayMode/ItemRulesTests.cs`

**Interfaces:**
- Consumes: `EconomyRules.InteractRange` (Plan 4, มีอยู่แล้ว)
- Produces:
  - `ChromaDemo.ItemRarity : byte` — `Common = 0`, `Legendary = 1`, `Mythic = 2`
  - `ChromaDemo.ItemType : byte` — `Passive = 0`, `Active = 1`
  - `ChromaDemo.ItemEffectKind : byte` — `None = 0`, `HarvestAll = 1`, `WaterAll = 2`, `WaterNearbyPulse = 3`
  - `ChromaDemo.ShopOfferKind : byte` — `None = 0`, `Gear = 1`, `ManaPotion = 2`, `BagUpgrade = 3`
  - `ChromaDemo.ItemActionResult` — `Ok = 0`, `NotServer = 1`, `InvalidOffer = 2`, `InvalidItem = 3`, `AlreadyOwned = 4`, `Overweight = 5`, `InsufficientFunds = 6`, `NoEconomy = 7`, `GameOver = 8`, `NotInDungeon = 9`, `MaxBagLevel = 10`, `NoSelection = 11`, `NotActive = 12`, `NoMana = 13`, `NothingToDo = 14`, `NoFarm = 15`, `FarmClosed = 16`, `NoPotion = 17`, `ManaFull = 18`
  - `ChromaDemo.CarriedItem` (`public struct CarriedItem : IEquatable<CarriedItem>` — unmanaged, ไม่ใช้ `INetworkSerializable`/`FixedString`): `public ushort ItemIndex;` · ctor `CarriedItem(int itemIndex)` (clamp < 0 → 0) · `Equals(CarriedItem other)` เทียบ `ItemIndex` · `Equals(object)` / `GetHashCode()` (`ItemIndex`)
  - `ChromaDemo.ShopPrompt` (`readonly struct`): `public static readonly ShopPrompt None = new ShopPrompt(false, ShopOfferKind.None, string.Empty, ItemActionResult.Ok, string.Empty);` · `public readonly bool HasTarget; public readonly ShopOfferKind OfferKind; public readonly string ItemId; public readonly ItemActionResult Status; public readonly string Text;` · `public bool IsActionable => HasTarget && Status == ItemActionResult.Ok;` · ctor `ShopPrompt(bool hasTarget, ShopOfferKind offerKind, string itemId, ItemActionResult status, string text)` (text/itemId null → `string.Empty`)
  - `ChromaDemo.ItemDefinition : ScriptableObject` (`[CreateAssetMenu(menuName = "ChromaDemo/Item Definition")]`):
    - serialized private fields: `id`, `displayName`, `description`, `rarity` (`ItemRarity`), `type` (`ItemType`), `effect` (`ItemEffectKind`), `weight` (float), `manaCost` (float), `radius` (float), `interval` (float), `manaRegenBonus` (float), `price` (int), `pros` (string), `cons` (string)
    - read-only properties: `public string Id => id;` `DisplayName`, `Description`, `Rarity`, `Type`, `Effect`, `Weight`, `ManaCost`, `Radius`, `Interval`, `ManaRegenBonus`, `Price`, `Pros`, `Cons`
    - `public void Configure(string id, string displayName, string description, ItemRarity rarity, ItemType type, ItemEffectKind effect, float weight, float manaCost, float radius, float interval, float manaRegenBonus, int price, string pros, string cons)` — ตั้งค่าทั้งหมด; clamp: `weight = Math.Max(0f, weight)`, `manaCost = Math.Max(0f, manaCost)`, `radius = Math.Max(0f, radius)`, `interval = Math.Max(0f, interval)`, `manaRegenBonus = Math.Max(0f, manaRegenBonus)`, `price = Math.Max(0, price)`, string null → `string.Empty`
  - `ChromaDemo.ItemRules` (`public static class`):
    - constants: `MaxMana = 100f`, `ManaRegenPerSecond = 2f`, `ManaPotionRestore = 40f`, `ManaPotionWeight = 0.5f`, `ManaPotionPrice = 10`, `MaxStamina = 100f`, `SprintStaminaPerSecond = 10f`, `JumpStaminaCost = 12f`, `StaminaRegenPerSecond = 6f`, `StaminaRegenDelaySeconds = 1f`, `WeightDrainPenalty = 0.75f`, `BaseCapacity = 10f`, `BagUpgradeCapacity = 5f`, `MaxBagLevel = 3`, `BagUpgradePrice = 25`, `WeightEpsilon = 0.0001f`, `InteractRange = EconomyRules.InteractRange`, `GameOverShopText = "Shop closed - game over"`, `NoHandText = "(none)"`
    - `public static float CapacityFor(int bagLevel)` · `public static float TotalWeight(IReadOnlyList<ItemDefinition> items, int manaPotions)` (null list = ไม่มีไอเทม; potions ≤ 0 → 0; null item ข้าม) · `public static float LoadMultiplier(float weight, float capacity)` · `public static float SprintDrainPerSecond(float weight, float capacity)` · `public static float JumpDrainFor(float weight, float capacity)` · `public static float DrainSprint(float stamina, float dt, float weight, float capacity)` · `public static float SpendJump(float stamina, float weight, float capacity)` · `public static float RegenStamina(float stamina, float maxStamina, float dt)` · `public static bool CanSprint(float stamina)` · `public static bool CanJump(float stamina, float weight, float capacity)` · `public static float NextMana(float mana, float maxMana, float dt, float bonusPerSecond)` · `public static float NextManaAfterPotion(float mana, float maxMana)` — ตามสูตรใน Global Constraints
    - checks: `public static ItemActionResult CheckGearPurchase(ItemDefinition item, bool alreadyOwned, float currentWeight, float capacity, int money, bool gameOver)` — ลำดับ: gameOver → `GameOver`; item == null → `InvalidItem`; alreadyOwned → `AlreadyOwned`; money < item.Price → `InsufficientFunds`; currentWeight + item.Weight > capacity + WeightEpsilon → `Overweight`; ไม่งั้น `Ok`
    - `public static ItemActionResult CheckPotionPurchase(float currentWeight, float capacity, int money, bool gameOver)` — gameOver → `GameOver`; money < ManaPotionPrice → `InsufficientFunds`; currentWeight + ManaPotionWeight > capacity + WeightEpsilon → `Overweight`; `Ok`
    - `public static ItemActionResult CheckBagUpgradePurchase(int bagLevel, int money, bool gameOver)` — gameOver → `GameOver`; bagLevel >= MaxBagLevel → `MaxBagLevel`; money < BagUpgradePrice → `InsufficientFunds`; `Ok`
    - `public static ItemActionResult CheckUseActive(ItemDefinition item, float mana)` — item == null → `NoSelection`; item.Type != Active → `NotActive`; mana + WeightEpsilon < item.ManaCost → `NoMana`; `Ok`
    - `public static ItemActionResult CheckPotionUse(int manaPotions, float mana, float maxMana)` — manaPotions <= 0 → `NoPotion`; mana >= maxMana - WeightEpsilon → `ManaFull`; `Ok`
    - `public static int RoundToInt(float value)` — `(int)Math.Round(value, MidpointRounding.AwayFromZero)`
    - `public static ShopPrompt ResolveShopPrompt(ShopOfferKind offerKind, string itemId, ItemDefinition item, int money, bool gameOver, float currentWeight, float capacity, bool alreadyOwned, int bagLevel, int maxBagLevel = MaxBagLevel)`:
      - `offerKind` ไม่ใช่ Gear/ManaPotion/BagUpgrade → `ShopPrompt.None`; `offerKind == Gear && item == null` → `ShopPrompt.None`; `id` ที่ส่งเข้า prompt = `itemId ?? string.Empty` (Gear) หรือ `string.Empty` (อื่น ๆ)
      - `gameOver` → `ShopPrompt(true, offerKind, id, GameOver, GameOverShopText)`
      - Gear: `AlreadyOwned` → `"{DisplayName}: Already owned"`; `InsufficientFunds` → `"{DisplayName}: Not enough money (need {Price})"`; `Overweight` → `"{DisplayName}: Too heavy ({item.Weight:0.0} kg, carry {currentWeight + item.Weight:0.0}/{capacity:0.0})"`; `Ok` → `"{DisplayName} ({Rarity}): [E] Buy ({Price}) {item.Weight:0.0} kg"` (Rarity = `item.Rarity.ToString()`)
      - ManaPotion: `InsufficientFunds` → `"Mana potion: Not enough money (need {ManaPotionPrice})"`; `Overweight` → `"Mana potion: Too heavy (carry {currentWeight + ManaPotionWeight:0.0}/{capacity:0.0})"`; `Ok` → `"Mana potion: [E] Buy ({ManaPotionPrice}) {ManaPotionWeight:0.0} kg (+{ManaPotionRestore:0} mana)"`
      - BagUpgrade: `MaxBagLevel` (bagLevel >= maxBagLevel) → `"Bag: Max level"`; `InsufficientFunds` → `"Bag upgrade: Not enough money (need {BagUpgradePrice})"`; `Ok` → `"Bag upgrade Lv {bagLevel} -> {bagLevel + 1}: [E] Buy ({BagUpgradePrice}) (+{BagUpgradeCapacity:0.0} kg)"`
      - ทุก format ใช้ `CultureInfo.InvariantCulture`; Status ใน prompt = ผล check ตามลำดับเดียวกับ `Check*`
    - format: `FormatManaLine(float mana, float maxMana)` → `"Mana: {RoundToInt(mana)}/{RoundToInt(maxMana)}"` · `FormatStaminaLine(float stamina, float maxStamina)` → `"Stamina: {RoundToInt(stamina)}/{RoundToInt(maxStamina)}"` · `FormatWeightLine(float weight, float capacity)` → `"Weight: {weight:0.0}/{capacity:0.0}"` · `FormatHandLine(ItemDefinition selected)` → `selected == null ? "Hand: (none)" : "Hand: " + selected.DisplayName` · `FormatPotionsLine(int potions)` → `"Potions: {Math.Max(0, potions)}"` · `FormatActionHint(ItemDefinition selected, float mana, int potions)`:
      - `selected == null` → `"No items"`
      - `selected.Type == Passive` → `"{DisplayName} (passive)  [Q] Next  [T] Drop"`
      - Active และ `mana + WeightEpsilon >= selected.ManaCost` → `"{DisplayName}: [F] Use ({RoundToInt(ManaCost)} mana)  [Q] Next  [T] Drop"`
      - Active และมานาไม่พอ → `"{DisplayName}: Not enough mana (need {RoundToInt(ManaCost)})  [Q] Next  [T] Drop"`
      - ถ้า `potions > 0` ต่อท้ายด้วย `"  [G] Drink potion"` (เว้นวรรค 2 ช่องตามตัวอย่าง)

- [ ] **Step 1: สำรองโฟลเดอร์ก่อนแก้ (ไม่มี git)**

คัดลอก `Assets/`, `Packages/`, `ProjectSettings/` ไปไว้ที่ `Backups/2026-12-15-pre-items/` (root ของโปรเจกต์ นอก `Assets`) — ถ้ามีโฟลเดอร์นี้แล้วให้ข้าม

- [ ] **Step 2: เขียน failing test `Assets/Tests/PlayMode/ItemRulesTests.cs`**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemRulesTests
    {
        private static ItemDefinition MakeItem(string id, string name, ItemRarity rarity, ItemType type, ItemEffectKind effect,
            float weight, float manaCost, float radius = 0f, float interval = 0f, float manaRegenBonus = 0f, int price = 0)
        {
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure(id, name, "desc", rarity, type, effect, weight, manaCost, radius, interval, manaRegenBonus, price, "pros", "cons");
            return item;
        }

        [Test]
        public void Defaults_MatchDesignNumbers()
        {
            Assert.AreEqual(100f, ItemRules.MaxMana);
            Assert.AreEqual(2f, ItemRules.ManaRegenPerSecond);
            Assert.AreEqual(40f, ItemRules.ManaPotionRestore);
            Assert.AreEqual(0.5f, ItemRules.ManaPotionWeight);
            Assert.AreEqual(10, ItemRules.ManaPotionPrice);
            Assert.AreEqual(100f, ItemRules.MaxStamina);
            Assert.AreEqual(10f, ItemRules.SprintStaminaPerSecond);
            Assert.AreEqual(12f, ItemRules.JumpStaminaCost);
            Assert.AreEqual(6f, ItemRules.StaminaRegenPerSecond);
            Assert.AreEqual(1f, ItemRules.StaminaRegenDelaySeconds);
            Assert.AreEqual(0.75f, ItemRules.WeightDrainPenalty);
            Assert.AreEqual(10f, ItemRules.BaseCapacity);
            Assert.AreEqual(5f, ItemRules.BagUpgradeCapacity);
            Assert.AreEqual(3, ItemRules.MaxBagLevel);
            Assert.AreEqual(25, ItemRules.BagUpgradePrice);
            Assert.AreEqual(EconomyRules.InteractRange, ItemRules.InteractRange, 0.0001f);
            Assert.AreEqual("Shop closed - game over", ItemRules.GameOverShopText);
        }

        [Test]
        public void CapacityFor_ScalesWithBagLevel_AndClamps()
        {
            Assert.AreEqual(10f, ItemRules.CapacityFor(-1), 0.0001f);
            Assert.AreEqual(10f, ItemRules.CapacityFor(0), 0.0001f);
            Assert.AreEqual(15f, ItemRules.CapacityFor(1), 0.0001f);
            Assert.AreEqual(20f, ItemRules.CapacityFor(2), 0.0001f);
            Assert.AreEqual(25f, ItemRules.CapacityFor(3), 0.0001f);
            Assert.AreEqual(25f, ItemRules.CapacityFor(4), 0.0001f);
        }

        [Test]
        public void LoadMultiplier_AndDrain_IncreaseWithWeight()
        {
            Assert.AreEqual(1f, ItemRules.LoadMultiplier(0f, 10f), 0.0001f);
            Assert.AreEqual(1.375f, ItemRules.LoadMultiplier(5f, 10f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(10f, 10f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(15f, 10f), 0.0001f);
            Assert.AreEqual(1f, ItemRules.LoadMultiplier(0f, 0f), 0.0001f);
            Assert.AreEqual(1.75f, ItemRules.LoadMultiplier(5f, 0f), 0.0001f);
            Assert.AreEqual(10f, ItemRules.SprintDrainPerSecond(0f, 10f), 0.0001f);
            Assert.AreEqual(13.75f, ItemRules.SprintDrainPerSecond(5f, 10f), 0.0001f);
            Assert.AreEqual(17.5f, ItemRules.SprintDrainPerSecond(10f, 10f), 0.0001f);
            Assert.AreEqual(12f, ItemRules.JumpDrainFor(0f, 10f), 0.0001f);
            Assert.AreEqual(16.5f, ItemRules.JumpDrainFor(5f, 10f), 0.0001f);
            Assert.AreEqual(21f, ItemRules.JumpDrainFor(10f, 10f), 0.0001f);
        }

        [Test]
        public void SprintAndJumpStamina_NeverGoNegative_AndIgnoreNegativeDt()
        {
            Assert.AreEqual(0f, ItemRules.DrainSprint(1f, 1f, 0f, 10f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.DrainSprint(0f, 0.5f, 5f, 10f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.DrainSprint(50f, -1f, 0f, 10f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.SpendJump(5f, 0f, 10f), 0.0001f);
            Assert.AreEqual(8f, ItemRules.SpendJump(20f, 0f, 10f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.RegenStamina(99f, 100f, 1f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.RegenStamina(100f, 100f, 1f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.RegenStamina(50f, 100f, -1f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.RegenStamina(50f, 0f, 1f), 0.0001f);
        }

        [Test]
        public void CanSprint_And_CanJump_UseReplicatedStamina()
        {
            Assert.IsTrue(ItemRules.CanSprint(0.01f));
            Assert.IsFalse(ItemRules.CanSprint(0f));
            Assert.IsFalse(ItemRules.CanSprint(-1f));
            Assert.IsTrue(ItemRules.CanJump(12f, 0f, 10f));
            Assert.IsFalse(ItemRules.CanJump(11.9f, 0f, 10f));
            Assert.IsTrue(ItemRules.CanJump(21f, 10f, 10f));
            Assert.IsFalse(ItemRules.CanJump(20.9f, 10f, 10f));
        }

        [Test]
        public void ManaRegen_UsesBonusAndClamps()
        {
            Assert.AreEqual(2f, ItemRules.NextMana(0f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextMana(99.5f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(52.5f, ItemRules.NextMana(50f, 100f, 1f, 0.5f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextMana(100f, 100f, 5f, 2f), 0.0001f);
            Assert.AreEqual(2f, ItemRules.NextMana(-10f, 100f, 1f, 0f), 0.0001f);
            Assert.AreEqual(50f, ItemRules.NextMana(50f, 100f, 0f, 0f), 0.0001f);
            Assert.AreEqual(52f, ItemRules.NextMana(50f, 100f, 1f, -5f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.NextMana(50f, 0f, 1f, 0f), 0.0001f);
        }

        [Test]
        public void ManaPotion_RestoresAndValidates()
        {
            Assert.AreEqual(50f, ItemRules.NextManaAfterPotion(10f, 100f), 0.0001f);
            Assert.AreEqual(100f, ItemRules.NextManaAfterPotion(90f, 100f), 0.0001f);
            Assert.AreEqual(0f, ItemRules.NextManaAfterPotion(50f, 0f), 0.0001f);
            Assert.AreEqual(ItemActionResult.NoPotion, ItemRules.CheckPotionUse(0, 10f, 100f));
            Assert.AreEqual(ItemActionResult.ManaFull, ItemRules.CheckPotionUse(1, 100f, 100f));
            Assert.AreEqual(ItemActionResult.ManaFull, ItemRules.CheckPotionUse(1, 99.99995f, 100f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckPotionUse(1, 99f, 100f));
        }

        [Test]
        public void TotalWeight_CountsItemsAndPotions()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            var items = new List<ItemDefinition> { staff, ring, null };
            Assert.AreEqual(11f, ItemRules.TotalWeight(items, 3), 0.0001f);
            Assert.AreEqual(8f, ItemRules.TotalWeight(new List<ItemDefinition> { staff }, -2), 0.0001f);
            Assert.AreEqual(1f, ItemRules.TotalWeight(null, 2), 0.0001f);
            Assert.AreEqual(0f, ItemRules.TotalWeight(null, -1), 0.0001f);
        }

        [Test]
        public void CheckGearPurchase_RespectsRules()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 100, true));
            Assert.AreEqual(ItemActionResult.InvalidItem, ItemRules.CheckGearPurchase(null, false, 0f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.AlreadyOwned, ItemRules.CheckGearPurchase(staff, true, 0f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 29, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckGearPurchase(staff, false, 2.5f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckGearPurchase(staff, false, 2.001f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckGearPurchase(staff, false, 2f, 10f, 30, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckGearPurchase(staff, false, 0f, 10f, 100, false));
        }

        [Test]
        public void CheckPotionAndBagUpgrade_RespectRules()
        {
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckPotionPurchase(0f, 10f, 100, true));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckPotionPurchase(0f, 10f, 9, false));
            Assert.AreEqual(ItemActionResult.Overweight, ItemRules.CheckPotionPurchase(9.8f, 10f, 100, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckPotionPurchase(9.5f, 10f, 10, false));
            Assert.AreEqual(ItemActionResult.GameOver, ItemRules.CheckBagUpgradePurchase(0, 100, true));
            Assert.AreEqual(ItemActionResult.MaxBagLevel, ItemRules.CheckBagUpgradePurchase(3, 100, false));
            Assert.AreEqual(ItemActionResult.InsufficientFunds, ItemRules.CheckBagUpgradePurchase(1, 24, false));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckBagUpgradePurchase(2, 25, false));
        }

        [Test]
        public void CheckUseActive_RequiresActiveItemAndMana()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            Assert.AreEqual(ItemActionResult.NoSelection, ItemRules.CheckUseActive(null, 100f));
            Assert.AreEqual(ItemActionResult.NotActive, ItemRules.CheckUseActive(ring, 100f));
            Assert.AreEqual(ItemActionResult.NoMana, ItemRules.CheckUseActive(staff, 29.9f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckUseActive(staff, 30f));
            Assert.AreEqual(ItemActionResult.Ok, ItemRules.CheckUseActive(staff, 100f));
        }

        [Test]
        public void ResolveShopPrompt_FormatsTexts()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);

            Assert.IsFalse(ItemRules.ResolveShopPrompt(ShopOfferKind.None, "", null, 40, false, 0f, 10f, false, 0).HasTarget);
            Assert.IsFalse(ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "missing", null, 40, false, 0f, 10f, false, 0).HasTarget);

            ShopPrompt ok = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 0f, 10f, false, 0);
            Assert.IsTrue(ok.HasTarget);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(ShopOfferKind.Gear, ok.OfferKind);
            Assert.AreEqual("storm_staff", ok.ItemId);
            Assert.AreEqual(ItemActionResult.Ok, ok.Status);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30) 8.0 kg", ok.Text);

            ShopPrompt owned = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 8f, 10f, true, 0);
            Assert.IsFalse(owned.IsActionable);
            Assert.AreEqual(ItemActionResult.AlreadyOwned, owned.Status);
            Assert.AreEqual("Storm Staff: Already owned", owned.Text);

            ShopPrompt poor = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 29, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, poor.Status);
            Assert.AreEqual("Storm Staff: Not enough money (need 30)", poor.Text);

            ShopPrompt heavy = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 40, false, 2.5f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.Overweight, heavy.Status);
            Assert.AreEqual("Storm Staff: Too heavy (8.0 kg, carry 10.5/10.0)", heavy.Text);

            ShopPrompt over = ItemRules.ResolveShopPrompt(ShopOfferKind.Gear, "storm_staff", staff, 100, true, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.GameOver, over.Status);
            Assert.AreEqual("Shop closed - game over", over.Text);

            ShopPrompt potionOk = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 40, false, 0f, 10f, false, 0);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", potionOk.Text);
            ShopPrompt potionPoor = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 9, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, potionPoor.Status);
            Assert.AreEqual("Mana potion: Not enough money (need 10)", potionPoor.Text);
            ShopPrompt potionHeavy = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 40, false, 9.8f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.Overweight, potionHeavy.Status);
            Assert.AreEqual("Mana potion: Too heavy (carry 10.3/10.0)", potionHeavy.Text);
            ShopPrompt potionOver = ItemRules.ResolveShopPrompt(ShopOfferKind.ManaPotion, "", null, 100, true, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.GameOver, potionOver.Status);

            ShopPrompt bagOk = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 25, false, 0f, 10f, false, 0);
            Assert.AreEqual("Bag upgrade Lv 0 -> 1: [E] Buy (25) (+5.0 kg)", bagOk.Text);
            ShopPrompt bagMax = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 100, false, 0f, 25f, false, 3);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, bagMax.Status);
            Assert.AreEqual("Bag: Max level", bagMax.Text);
            ShopPrompt bagPoor = ItemRules.ResolveShopPrompt(ShopOfferKind.BagUpgrade, "", null, 24, false, 0f, 10f, false, 0);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, bagPoor.Status);
            Assert.AreEqual("Bag upgrade: Not enough money (need 25)", bagPoor.Text);
        }

        [Test]
        public void FormatLines_AndActionHint()
        {
            ItemDefinition staff = MakeItem("storm_staff", "Storm Staff", ItemRarity.Legendary, ItemType.Active, ItemEffectKind.HarvestAll, 8f, 30f, price: 30);
            ItemDefinition ring = MakeItem("mana_root_ring", "Mana Root Ring", ItemRarity.Mythic, ItemType.Passive, ItemEffectKind.WaterNearbyPulse, 1.5f, 8f, 5f, 2f, 0.5f, 45);
            Assert.AreEqual("Mana: 45/100", ItemRules.FormatManaLine(45.4f, 100f));
            Assert.AreEqual("Stamina: 100/100", ItemRules.FormatStaminaLine(99.6f, 100f));
            Assert.AreEqual("Weight: 8.5/10.0", ItemRules.FormatWeightLine(8.5f, 10f));
            Assert.AreEqual("Hand: (none)", ItemRules.FormatHandLine(null));
            Assert.AreEqual("Hand: Storm Staff", ItemRules.FormatHandLine(staff));
            Assert.AreEqual("Potions: 0", ItemRules.FormatPotionsLine(0));
            Assert.AreEqual("Potions: 3", ItemRules.FormatPotionsLine(3));
            Assert.AreEqual("Potions: 0", ItemRules.FormatPotionsLine(-2));
            Assert.AreEqual("No items", ItemRules.FormatActionHint(null, 100f, 0));
            Assert.AreEqual("No items  [G] Drink potion", ItemRules.FormatActionHint(null, 100f, 2));
            Assert.AreEqual("Mana Root Ring (passive)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(ring, 100f, 0));
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(staff, 100f, 0));
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop", ItemRules.FormatActionHint(staff, 29.9f, 0));
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop  [G] Drink potion", ItemRules.FormatActionHint(staff, 100f, 1));
        }
    }
}
```

- [ ] **Step 3: รัน test เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemRulesTests -o TestResults/item-rules-fail.xml` (ตรวจ `unity status` ก่อน; ถ้า Editor เปิดอยู่ให้ใช้ Test Runner > PlayMode > filter `ItemRulesTests`)
Expected: compile error — `The type or namespace name 'ItemRules' / 'ItemDefinition' could not be found`

- [ ] **Step 4: เขียน `ItemTypes.cs`, `ItemDefinition.cs`, `ItemRules.cs` ตาม Interfaces**

- `ItemTypes.cs` — enums/structs ตาม Interfaces (ไม่ต้อง `using Unity.Collections`; `CarriedItem` เป็น unmanaged struct ธรรมดา)
- `ItemDefinition.cs` — ScriptableObject + `Configure` (clamp ตาม Interfaces)
- `ItemRules.cs` — constants + ฟังก์ชัน/formula/ข้อความตาม Interfaces และ Global Constraints; ใช้ `System` + `System.Globalization` (`CultureInfo.InvariantCulture`) เท่านั้น (ไม่ต้องใช้ UnityEngine)

- [ ] **Step 5: รัน test เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemRulesTests -o TestResults/item-rules-pass.xml`
Expected: PASS 13/13

- [ ] **Step 6: บันทึกผล** (ไม่มี git — ไม่ต้อง commit; จดจำนวนผ่าน/ล้มเหลวไว้ในรายงานท้ายแผน)

---

### Task 2: แคตตาล็อกไอเทม — `ItemDatabase` + `ItemCatalogBuilder` + asset ชุดเริ่มต้น 3 ชิ้น

**Files:**
- Create: `Assets/Scripts/Items/ItemDatabase.cs`
- Create: `Assets/Editor/ItemCatalogBuilder.cs`
- Generated: `Assets/Resources/Items/water_sprayer.asset`, `Assets/Resources/Items/storm_staff.asset`, `Assets/Resources/Items/mana_root_ring.asset`
- Test: `Assets/Tests/PlayMode/ItemCatalogTests.cs`

**Interfaces:**
- Consumes: `ItemDefinition`, `ItemRarity`, `ItemType`, `ItemEffectKind` (Task 1)
- Produces:
  - `ChromaDemo.ItemDatabase` (`public static class`):
    - `public const string ResourcesFolder = "Items";`
    - `public static int Count` — จำนวนไอเทมในแคตตาล็อก (load ถ้ายังไม่โหลด)
    - `public static IReadOnlyList<ItemDefinition> All` — เรียงตาม `Id` ด้วย `StringComparer.Ordinal` (โหลดจาก `Resources.LoadAll<ItemDefinition>(ResourcesFolder)`; cache ภายใน static; ข้าม asset ที่ `Id` ว่าง/null)
    - `public static ItemDefinition Find(string id)` — null/empty/ไม่พบ → null
    - `public static ItemDefinition FindByIndex(int index)` — `index < 0 || index >= Count` → null
    - `public static int IndexOf(string id)` — ไม่พบ → `-1`
    - `public static void Reload()` — ล้าง cache แล้วโหลดใหม่ทั้งชุด (index ยังเรียงตาม `Id` เหมือนเดิม)
    - การโหลดครั้งแรกทำแบบ lazy อัตโนมัติ (thread-safe สำหรับ main thread ธรรมดา), `All` คืน list เดิมทุกครั้งไม่คืน null
  - `ChromaDemo.EditorTools.ItemCatalogBuilder` (`public static class`):
    - `public const string ItemsDir = "Assets/Resources/Items";`
    - `public const string WaterSprayerId = "water_sprayer";` · `StormStaffId = "storm_staff";` · `ManaRootRingId = "mana_root_ring";`
    - `public const string WaterSprayerPath = ItemsDir + "/water_sprayer.asset";` · `StormStaffPath = ItemsDir + "/storm_staff.asset";` · `ManaRootRingPath = ItemsDir + "/mana_root_ring.asset";`
    - `[MenuItem("ChromaDemo/Items/Rebuild Item Catalog")] public static void RebuildFromMenu()` → `Build();`
    - `public static ItemDefinition[] Build()` — `Directory.CreateDirectory(ItemsDir); AssetDatabase.Refresh();` สร้าง/โหลด asset เดิมที่ path (มีอยู่ → อัปเดต; ไม่มี → `ScriptableObject.CreateInstance<ItemDefinition>()` + `AssetDatabase.CreateAsset`) แล้วเรียก `item.Configure(...)` ด้วยค่าตารางใน Global Constraints (Description ตาม Global Constraints), `EditorUtility.SetDirty(item)`; จบด้วย `AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); Debug.Log("[ItemCatalogBuilder] Built " + ItemsDir);` คืน array `{ sprayer, staff, ring }`
  - asset 3 ไฟล์ที่ `Assets/Resources/Items/` (สร้างโดย builder)

- [ ] **Step 1: เขียน failing test `Assets/Tests/PlayMode/ItemCatalogTests.cs`**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class ItemCatalogTests
    {
        [Test]
        public void StarterItems_ExistInResources_WithExpectedData()
        {
            ItemDatabase.Reload();
            ItemDefinition sprayer = ItemDatabase.Find("water_sprayer");
            ItemDefinition staff = ItemDatabase.Find("storm_staff");
            ItemDefinition ring = ItemDatabase.Find("mana_root_ring");
            Assert.IsNotNull(sprayer, "Missing Resources/Items water_sprayer asset (run ChromaDemo/Items/Rebuild Item Catalog).");
            Assert.IsNotNull(staff, "Missing Resources/Items storm_staff asset (run ChromaDemo/Items/Rebuild Item Catalog).");
            Assert.IsNotNull(ring, "Missing Resources/Items mana_root_ring asset (run ChromaDemo/Items/Rebuild Item Catalog).");

            Assert.AreEqual("Water Sprayer", sprayer.DisplayName);
            Assert.AreEqual(ItemRarity.Common, sprayer.Rarity);
            Assert.AreEqual(ItemType.Active, sprayer.Type);
            Assert.AreEqual(ItemEffectKind.WaterAll, sprayer.Effect);
            Assert.AreEqual(3f, sprayer.Weight, 0.0001f);
            Assert.AreEqual(20f, sprayer.ManaCost, 0.0001f);
            Assert.AreEqual(0f, sprayer.Radius, 0.0001f);
            Assert.AreEqual(0f, sprayer.Interval, 0.0001f);
            Assert.AreEqual(0f, sprayer.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(20, sprayer.Price);

            Assert.AreEqual("Storm Staff", staff.DisplayName);
            Assert.AreEqual(ItemRarity.Legendary, staff.Rarity);
            Assert.AreEqual(ItemType.Active, staff.Type);
            Assert.AreEqual(ItemEffectKind.HarvestAll, staff.Effect);
            Assert.AreEqual(8f, staff.Weight, 0.0001f);
            Assert.AreEqual(30f, staff.ManaCost, 0.0001f);
            Assert.AreEqual(30, staff.Price);

            Assert.AreEqual("Mana Root Ring", ring.DisplayName);
            Assert.AreEqual(ItemRarity.Mythic, ring.Rarity);
            Assert.AreEqual(ItemType.Passive, ring.Type);
            Assert.AreEqual(ItemEffectKind.WaterNearbyPulse, ring.Effect);
            Assert.AreEqual(1.5f, ring.Weight, 0.0001f);
            Assert.AreEqual(8f, ring.ManaCost, 0.0001f);
            Assert.AreEqual(5f, ring.Radius, 0.0001f);
            Assert.AreEqual(2f, ring.Interval, 0.0001f);
            Assert.AreEqual(0.5f, ring.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(45, ring.Price);

            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Description));
            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(sprayer.Cons));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Description));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(staff.Cons));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Description));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Pros));
            Assert.IsFalse(string.IsNullOrEmpty(ring.Cons));

            Assert.GreaterOrEqual(ItemDatabase.Count, 3);
            Assert.IsNull(ItemDatabase.Find("missing_item"));
            Assert.IsNull(ItemDatabase.Find(""));
            Assert.IsNull(ItemDatabase.Find(null));
            Assert.IsNull(ItemDatabase.FindByIndex(-1));
            Assert.IsNull(ItemDatabase.FindByIndex(ItemDatabase.Count));
            int index = ItemDatabase.IndexOf("storm_staff");
            Assert.GreaterOrEqual(index, 0);
            Assert.AreSame(staff, ItemDatabase.FindByIndex(index));
            Assert.AreEqual(-1, ItemDatabase.IndexOf("missing_item"));
        }

        [Test]
        public void Definition_ConfigureStoresValues_AndClampsNegatives()
        {
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure("test_id", "Test Item", "desc", ItemRarity.Common, ItemType.Active, ItemEffectKind.WaterAll,
                -2f, -3f, -1f, -4f, -0.5f, -9, null, null);
            Assert.AreEqual("test_id", item.Id);
            Assert.AreEqual("Test Item", item.DisplayName);
            Assert.AreEqual("desc", item.Description);
            Assert.AreEqual(ItemRarity.Common, item.Rarity);
            Assert.AreEqual(ItemType.Active, item.Type);
            Assert.AreEqual(ItemEffectKind.WaterAll, item.Effect);
            Assert.AreEqual(0f, item.Weight, 0.0001f);
            Assert.AreEqual(0f, item.ManaCost, 0.0001f);
            Assert.AreEqual(0f, item.Radius, 0.0001f);
            Assert.AreEqual(0f, item.Interval, 0.0001f);
            Assert.AreEqual(0f, item.ManaRegenBonus, 0.0001f);
            Assert.AreEqual(0, item.Price);
            Assert.AreEqual("", item.Pros);
            Assert.AreEqual("", item.Cons);
            Object.DestroyImmediate(item);
        }
    }
}
```

> หมายเหตุ: test ใช้ string literal ของ id โดยตรง (ไม่อ้างคลาสใน `Assets/Editor` เพราะ PlayMode test assembly อ้าง assembly ของ editor ไม่ได้ — ห้ามแก้ asmdef)

- [ ] **Step 2: รัน test เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemCatalogTests -o TestResults/item-catalog-fail.xml`
Expected: compile error — `ItemDatabase` / `ItemCatalogBuilder` not found

- [ ] **Step 3: เขียน `ItemDatabase.cs` และ `ItemCatalogBuilder.cs` ตาม Interfaces**

- [ ] **Step 4: รัน builder สร้าง asset ไอเทม**

ตรวจ `unity status` ว่า Editor ว่าง/ไม่มี instance ซ้อน → เปิด Editor (`unity open "D:\Downloads\UnityProjects\ChromaDemo" --until-ready`) → เมนู **ChromaDemo > Items > Rebuild Item Catalog** (หรือ `unity command` ถ้ามีคำสั่งเรียกเมนู)
Expected: Console แสดง `[ItemCatalogBuilder] Built Assets/Resources/Items` ไม่มี error; มีไฟล์ `Assets/Resources/Items/water_sprayer.asset`, `storm_staff.asset`, `mana_root_ring.asset` (มี `.meta` ครบ); เปิดดู Inspector ของ `storm_staff` เห็น Rarity = Legendary, Weight = 8, ManaCost = 30

- [ ] **Step 5: รัน test เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemCatalogTests -o TestResults/item-catalog-pass.xml` (ปิด Editor ของเราก่อนถ้าใช้ CLI batchmode — `unity close "D:\Downloads\UnityProjects\ChromaDemo"`)
Expected: PASS 2/2 (และ `ItemRulesTests` 13/13 ยังผ่าน)

- [ ] **Step 6: บันทึกผล**

---

### Task 3: `PlayerInventory` (NetworkBehaviour ต่อผู้เล่น, server-authoritative) — มานา/Stamina/น้ำหนัก/กระเป๋า/ช่องมือ/effect

**Files:**
- Create: `Assets/Scripts/Items/PlayerInventory.cs`
- Test: `Assets/Tests/PlayMode/PlayerInventoryHostTests.cs`

**Interfaces:**
- Consumes: `ItemRules`, `ItemTypes` (`ItemEffectKind`, `ShopOfferKind`, `ItemActionResult`, `CarriedItem`) (Task 1), `ItemDatabase`, `ItemDefinition` (Task 2), `EconomyManager` (`Money`, `SpecialMoney`, `InDungeon`, `IsGameOver`, `ServerSpendMoney(int)`, `ServerSpendSpecialMoney(int)` — Plan 4), `FarmManager` (`PlotCount`, `GetPlot(int)`, `IsFarmOpen`, `ServerApplyAction(int, FarmAction, ulong)`, `Harvested` — Plan 3), `FarmPlotView` (`PlotIndex`, `transform.position` — Plan 3)
- Produces:
  - `ChromaDemo.PlayerInventory : NetworkBehaviour` (`[RequireComponent(typeof(NetworkObject))]`, อยู่บน prefab `NetworkPlayer` ใน Task 5; แต่ละผู้เล่นมี 1 ตัว; `OwnerClientId` = client เจ้าของตัวละคร)
    - serialized private fields (ชื่อ field สำหรับ `SerializedObject`/`ConfigureServer`): `startingMana = ItemRules.MaxMana` (float), `startingStamina = ItemRules.MaxStamina` (float), `startingManaPotions = 0` (int)
    - Network state (ทุกตัว `ReadPermission.Everyone`, `WritePermission.Server`; `_items` เป็น `NetworkList<CarriedItem>` สร้างด้วย `new NetworkList<CarriedItem>(null, Everyone, Server)`):
      - `_items` — ไอเทมที่พก (ไม่ซ้ำกันต่อ itemId; 1 ชิ้น = 1 รายการ)
      - `_selectedIndex` — `NetworkVariable<int>` default `-1` (index ใน `_items` ของ "ช่องมือ/ไอเทมที่เลือก"; `-1` = ไม่มี/ว่าง)
      - `_mana` — `NetworkVariable<float>` default `0f`; `_stamina` — `NetworkVariable<float>` default `0f`
      - `_manaPotions` — `NetworkVariable<int>` default `0`; `_bagLevel` — `NetworkVariable<int>` default `0`
    - อ่านค่าฝั่ง client ได้: `ItemCount` (int), `SelectedIndex` (int), `GetItem(int index)` (`ItemDefinition`, index นอกช่วง/ไม่พบ → null), `GetItemId(int index)` (`string`, ไม่พบ → `string.Empty`), `SelectedItem` (`ItemDefinition`, null ถ้าไม่มี/ไม่พบ), `HasItem(string itemId)` (bool, เทียบ `Id`), `Weight` (float — `ItemRules.TotalWeight(รายการไอเทมทั้งหมด, ManaPotions)` คำนวณสดทุกครั้ง), `Capacity` (float — `ItemRules.CapacityFor(_bagLevel.Value)`), `BagLevel` (int), `Mana` (float), `MaxMana` (`ItemRules.MaxMana`), `Stamina` (float), `MaxStamina` (`ItemRules.MaxStamina`), `ManaPotions` (int), `PassiveManaRegenBonus` (float — ผลรวม `ManaRegenBonus` ของไอเทม `Type == Passive` ที่พกอยู่), `CanSprint` (bool — `ItemRules.CanSprint(_stamina.Value)`), `CanJump` (bool — `ItemRules.CanJump(_stamina.Value, Weight, Capacity)`), `IsSprinting` (bool — server-only flag `_sprinting`; client เห็น `false`), `BoundFarm` (`FarmManager`), `BoundEconomy` (`EconomyManager`)
    - `public void ConfigureServer(float newStartingMana, float newStartingStamina, int newStartingManaPotions = 0)` — ตั้งค่าเริ่มต้น (clamp mana 0..MaxMana, stamina 0..MaxStamina, potions ≥ 0); ใช้ตอน `OnNetworkSpawn` ฝั่ง server
    - `public void BindFarm(FarmManager farm)` · `public void BindEconomy(EconomyManager economy)` (ไม่ผูก event; `EnsureFarm`/`EnsureEconomy` หาเองแบบ `EconomyManager.EnsureFarm`: ถ้า null/`!IsSpawned`/`NetworkManager` ไม่ตรง → `FindObjectsByType<…>` หาตัวที่ `IsSpawned && NetworkManager == NetworkManager` แล้ว bind)
    - lifecycle:
      - `OnNetworkSpawn()`: ถ้า `!IsServer` return; `_items.Clear(); _selectedIndex.Value = -1; _mana.Value = Mathf.Clamp(startingMana, 0f, ItemRules.MaxMana); _stamina.Value = Mathf.Clamp(startingStamina, 0f, ItemRules.MaxStamina); _manaPotions.Value = Mathf.Max(0, startingManaPotions); _bagLevel.Value = 0; _sprinting = false; _timeSinceDrain = 0f; _pulseTimer = 0f;`
      - `OnNetworkDespawn()`: `_farm = null; _economy = null; _sprinting = false;`
      - `Update()`: `if (!IsSpawned || !IsServer) return; float dt = Time.deltaTime; if (dt > 0f) ServerTick(dt);`
    - `public void ServerTick(float dt)` — server-only (ถ้า `!IsSpawned || !IsServer || dt <= 0f` return); ทำตามลำดับ Global Constraints: (1) มานา `_mana.Value = ItemRules.NextMana(_mana.Value, ItemRules.MaxMana, dt, PassiveManaRegenBonus)` (2) Stamina: ถ้า `_sprinting` → `_stamina.Value = ItemRules.DrainSprint(_stamina.Value, dt, Weight, Capacity); _timeSinceDrain = 0f; if (_stamina.Value <= 0f) _sprinting = false;` ไม่งั้น `_timeSinceDrain += dt; if (_timeSinceDrain >= ItemRules.StaminaRegenDelaySeconds) _stamina.Value = ItemRules.RegenStamina(_stamina.Value, ItemRules.MaxStamina, dt);` (3) pulse พาสซีฟ: หาไอเทมแรกที่ `Type == Passive && Effect == WaterNearbyPulse` (ถ้าไม่มี → `_pulseTimer = 0f; return;`); ถ้า `item.Interval <= 0f` return; `_pulseTimer += dt; while (_pulseTimer >= item.Interval) { _pulseTimer -= item.Interval; TryPulse(item); }`; `TryPulse`: ถ้า `_mana.Value + ItemRules.WeightEpsilon < item.ManaCost` → false; `farm = EnsureFarm()`; ถ้า farm null หรือ `!farm.IsFarmOpen` → false; หาแปลง `Seeded` ที่ใกล้สุดในระยะ `item.Radius` จาก `transform.position` โดยวน `FindObjectsByType<FarmPlotView>(FindObjectsSortMode.None)` (index ต้อง `< farm.PlotCount`; เทียบระยะ squared ≤ radius²) → ไม่มี → false; `farm.ServerApplyAction(index, FarmAction.Water, OwnerClientId) != Ok` → false; `_mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost); return true;`
    - server operations (คืน `ItemActionResult`; `!IsSpawned || !IsServer` → `NotServer`):
      - `public ItemActionResult ServerCycleSelection()` — ว่าง → `_selectedIndex.Value = -1; return Ok;`; ไม่งั้น `_selectedIndex.Value = current < 0 ? 0 : (current + 1) % count; return Ok;`
      - `public ItemActionResult ServerDropSelected()` — selected นอกช่วง → `NoSelection`; `_items.RemoveAt(index)`; count == 0 → `_selectedIndex.Value = -1`; ไม่งั้นถ้า `_selectedIndex.Value >= count` → `count - 1`; `Ok`
      - `public ItemActionResult ServerUseSelected()` — selected นอกช่วง → `NoSelection`; item = `SelectedItem`; null → `InvalidItem`; `check = ItemRules.CheckUseActive(item, _mana.Value)`; != Ok → return check; switch `item.Effect`: `HarvestAll` → `ServerUseFarmArea(item, FarmAction.Harvest, FarmPlotStage.Grown)`; `WaterAll` → `ServerUseFarmArea(item, FarmAction.Water, FarmPlotStage.Seeded)`; อื่น ๆ → `InvalidItem`. `ServerUseFarmArea(item, action, stage)`: `farm = EnsureFarm()`; null → `NoFarm`; `!farm.IsFarmOpen` → `FarmClosed`; วน `i = 0..farm.PlotCount-1` ถ้า `farm.GetPlot(i).Stage == stage` และ `farm.ServerApplyAction(i, action, OwnerClientId) == Ok` → `affected++`; ถ้า `affected == 0` → `NothingToDo` (ไม่หักมานา); `_mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost); return Ok;`
      - `public ItemActionResult ServerUseManaPotion()` — `check = ItemRules.CheckPotionUse(_manaPotions.Value, _mana.Value, ItemRules.MaxMana)`; != Ok → check; `_manaPotions.Value -= 1; _mana.Value = ItemRules.NextManaAfterPotion(_mana.Value, ItemRules.MaxMana); return Ok;`
      - `public ItemActionResult ServerBuy(ShopOfferKind offerKind, string itemId = "")` → `ServerBuyCore(offerKind, string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId), false)`
      - `public ItemActionResult ServerBuyWithSpecialMoney(ShopOfferKind offerKind, string itemId = "")` → `ServerBuyCore(..., true)` (Plan 6 API)
      - `ServerBuyCore(ShopOfferKind offerKind, int itemIndex, bool useSpecialMoney)`: `!IsServer` → `NotServer`; offerKind ไม่ใช่ Gear/ManaPotion/BagUpgrade → `InvalidOffer`; `economy = EnsureEconomy()`; null → `NoEconomy`; ถ้า `useSpecialMoney && !economy.InDungeon` → `NotInDungeon`; `available = useSpecialMoney ? economy.SpecialMoney : economy.Money; gameOver = economy.IsGameOver;` switch:
        - Gear: `item = ItemDatabase.FindByIndex(itemIndex)`; null → `InvalidItem`; `item.Id.Length > 24` → `InvalidItem`; `check = ItemRules.CheckGearPurchase(item, HasItem(item.Id), Weight, Capacity, available, gameOver)`; != Ok → check; `pay = Pay(economy, item.Price, useSpecialMoney)`; != Ok → `MapEconomyResult(pay)`; `int stored = ItemDatabase.IndexOf(item.Id); if (stored < 0) return InvalidItem; _items.Add(new CarriedItem(stored)); if (_selectedIndex.Value < 0) _selectedIndex.Value = _items.Count - 1; return Ok;`
        - ManaPotion: `check = ItemRules.CheckPotionPurchase(Weight, Capacity, available, gameOver)`; != Ok → check; `Pay(economy, ItemRules.ManaPotionPrice, useSpecialMoney)`; != Ok → map; `_manaPotions.Value += 1; return Ok;`
        - BagUpgrade: `check = ItemRules.CheckBagUpgradePurchase(_bagLevel.Value, available, gameOver)`; != Ok → check; `Pay(economy, ItemRules.BagUpgradePrice, useSpecialMoney)`; != Ok → map; `_bagLevel.Value += 1; return Ok;`
        - `Pay(economy, price, special)`: `price <= 0 ? EconomyActionResult.Ok : (special ? economy.ServerSpendSpecialMoney(price) : economy.ServerSpendMoney(price))`; `MapEconomyResult`: `Ok→Ok`, `InsufficientFunds→InsufficientFunds`, `GameOver→GameOver`, `NotInDungeon→NotInDungeon`, `NotServer→NotServer`, อื่น ๆ → `InvalidOffer`
      - `public bool ServerSetSprinting(bool sprinting)` — `!IsSpawned || !IsServer` → false; `_sprinting = sprinting; return true;`
      - `public bool ServerApplyJump()` — `!IsSpawned || !IsServer` → false; `float weight = Weight, capacity = Capacity; if (!ItemRules.CanJump(_stamina.Value, weight, capacity)) return false; _stamina.Value = ItemRules.SpendJump(_stamina.Value, weight, capacity); _timeSinceDrain = 0f; return true;`
    - owner-facing requests (เรียกโดย owner เท่านั้น — `FirstPersonController`/`ItemInteractor`):
      - `public void RequestCycleSelection()` → `[ServerRpc] RequestCycleSelectionServerRpc()` → `ServerCycleSelection()`
      - `public void RequestDropSelected()` → `[ServerRpc] RequestDropSelectedServerRpc()` → `ServerDropSelected()`
      - `public void RequestUseSelected()` → `[ServerRpc] RequestUseSelectedServerRpc()` → `ServerUseSelected()`
      - `public void RequestUseManaPotion()` → `[ServerRpc] RequestUseManaPotionServerRpc()` → `ServerUseManaPotion()`
      - `public void RequestBuy(ShopOfferKind offerKind, string itemId = "")` — `int itemIndex = string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId);` → `[ServerRpc] RequestBuyServerRpc(ShopOfferKind offerKind, int itemIndex)` → `ServerBuyCore(offerKind, itemIndex, false)`
      - `public void NotifySprinting(bool sprinting)` — ถ้า `!IsSpawned || !IsOwner` return; ถ้า `IsServer` → `ServerSetSprinting(sprinting)` ไม่งั้น `[ServerRpc] SetSprintingServerRpc(bool sprinting)` → `ServerSetSprinting(sprinting)`
      - `public void NotifyJump()` — ถ้า `!IsSpawned || !IsOwner` return; ถ้า `IsServer` → `ServerApplyJump()` ไม่งั้น `[ServerRpc] RequestJumpServerRpc()` → `ServerApplyJump()`
      - ทุก `Request*` ต้อง guard `if (!IsSpawned) return;` ก่อนเรียก RPC (กัน error บน prefab ที่ยังไม่ spawn)
      - ServerRpc ทั้งหมดใช้ default (`RequireOwnership = true`) — เจ้าของตัวละครเท่านั้นเรียกได้

- [ ] **Step 1: เขียน failing test `Assets/Tests/PlayMode/PlayerInventoryHostTests.cs`**

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryHostTests
    {
        private const ushort TestPort = 47912;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private readonly List<GameObject> _extras = new List<GameObject>();
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            bool spawnFarm = true,
            int startingMoney = 40,
            float startingMana = ItemRules.MaxMana,
            float startingStamina = ItemRules.MaxStamina,
            int startingPotions = 0)
        {
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            if (spawnFarm)
            {
                _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
                _farm = _farmGo.GetComponent<FarmManager>();
                _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
                _farmGo.GetComponent<NetworkObject>().Spawn(true);
            }

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventory = SpawnInventory(Vector3.zero, startingMana, startingStamina, startingPotions, "PlayerInventory");
        }

        private PlayerInventory SpawnInventory(Vector3 position, float mana, float stamina, int potions, string name)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.AddComponent<NetworkObject>();
            PlayerInventory inventory = go.AddComponent<PlayerInventory>();
            inventory.ConfigureServer(mana, stamina, potions);
            go.GetComponent<NetworkObject>().Spawn(true);
            _extras.Add(go);
            return inventory;
        }

        private FarmPlotView CreatePlotView(int index, Vector3 position)
        {
            var go = new GameObject("TestPlotView_" + index);
            go.transform.position = position;
            FarmPlotView view = go.AddComponent<FarmPlotView>();
            view.Configure(index, null, null, null, null, null, null, null, null);
            _extras.Add(go);
            return view;
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            for (int i = 0; i < _extras.Count; i++)
            {
                if (_extras[i] != null) UnityEngine.Object.Destroy(_extras[i]);
            }
            _extras.Clear();
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [Test]
        public void Unspawned_RejectsCalls_AndExposesDefaults()
        {
            var go = new GameObject("UnspawnedInventory");
            PlayerInventory inv = go.AddComponent<PlayerInventory>();
            Assert.AreEqual(0, inv.ItemCount);
            Assert.AreEqual(-1, inv.SelectedIndex);
            Assert.IsNull(inv.SelectedItem);
            Assert.AreEqual("", inv.GetItemId(0));
            Assert.IsNull(inv.GetItem(0));
            Assert.IsFalse(inv.HasItem("storm_staff"));
            Assert.AreEqual(0f, inv.Weight, 0.0001f);
            Assert.AreEqual(10f, inv.Capacity, 0.0001f);
            Assert.AreEqual(0, inv.BagLevel);
            Assert.AreEqual(0f, inv.Mana, 0.0001f);
            Assert.AreEqual(100f, inv.MaxMana, 0.0001f);
            Assert.AreEqual(0f, inv.Stamina, 0.0001f);
            Assert.AreEqual(100f, inv.MaxStamina, 0.0001f);
            Assert.AreEqual(0, inv.ManaPotions);
            Assert.AreEqual(0f, inv.PassiveManaRegenBonus, 0.0001f);
            Assert.IsFalse(inv.CanSprint);
            Assert.IsFalse(inv.CanJump);
            Assert.IsFalse(inv.IsSprinting);
            Assert.IsNull(inv.BoundFarm);
            Assert.IsNull(inv.BoundEconomy);
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerCycleSelection());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerDropSelected());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerUseSelected());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerUseManaPotion());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuyWithSpecialMoney(ShopOfferKind.ManaPotion));
            Assert.IsFalse(inv.ServerApplyJump());
            Assert.IsFalse(inv.ServerSetSprinting(true));
            inv.ServerTick(1f);
            inv.RequestCycleSelection();
            inv.RequestDropSelected();
            inv.RequestUseSelected();
            inv.RequestUseManaPotion();
            inv.RequestBuy(ShopOfferKind.ManaPotion);
            inv.NotifySprinting(true);
            inv.NotifyJump();
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_Spawn_InitializesManaStaminaAndCapacity()
        {
            StartHost();
            yield return null;
            yield return null;
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(100f, _inventory.Stamina, 0.01f);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(10f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.IsTrue(_inventory.CanSprint);
            Assert.IsTrue(_inventory.CanJump);
        }

        [UnityTest]
        public IEnumerator Host_BuyGear_DeductsMoney_AddsItem_AndBlocksDuplicate()
        {
            StartHost(startingMoney: 40);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.IsNotNull(_inventory.SelectedItem);
            Assert.AreEqual("storm_staff", _inventory.SelectedItem.Id);
            Assert.AreEqual("storm_staff", _inventory.GetItemId(0));
            Assert.IsTrue(_inventory.HasItem("storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);

            Assert.AreEqual(ItemActionResult.AlreadyOwned, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(ItemActionResult.InvalidItem, _inventory.ServerBuy(ShopOfferKind.Gear, "missing"));
            Assert.AreEqual(ItemActionResult.InvalidItem, _inventory.ServerBuy(ShopOfferKind.Gear, ""));
            Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuy(ShopOfferKind.None));
            Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuy((ShopOfferKind)99));
            Assert.AreEqual(10, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_WeightLimit_BlocksOverweight_AndBagUpgradeRaisesCapacity()
        {
            StartHost(startingMoney: 120);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 120 - 30 = 90, 8 kg
            Assert.AreEqual(90, _economy.Money);
            Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 8 + 3 > 10
            Assert.AreEqual(90, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // 90 - 25 = 65, lvl 1
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(65, _economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 65 - 20 = 45, 11 kg
            Assert.AreEqual(11f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual(45, _economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 45 - 45 = 0, 12.5 kg
            Assert.AreEqual(12.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(3, _inventory.ItemCount);
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0.5f, _inventory.PassiveManaRegenBonus, 0.0001f);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // lvl 2, 75
            Assert.AreEqual(2, _inventory.BagLevel);
            Assert.AreEqual(20f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // lvl 3, 50
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(50, _economy.Money, "A rejected bag upgrade must not spend money.");
        }

        [UnityTest]
        public IEnumerator Host_ManaRegen_AndPotionUse()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 70, potions 1, 3.5 kg
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(3.5f, _inventory.Weight, 0.0001f);

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 -> Seeded
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            _inventory.ServerTick(1f);
            Assert.AreEqual(82f, _inventory.Mana, 0.0001f, "Mana regenerates at 2/s with no passive bonus.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseManaPotion());
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemActionResult.NoPotion, _inventory.ServerUseManaPotion());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(ItemActionResult.ManaFull, _inventory.ServerUseManaPotion());
            Assert.AreEqual(1, _inventory.ManaPotions, "A potion must not be consumed at full mana.");
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_UseSelected_RequiresActiveItem_AndSkipsEmptyTargets()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerUseSelected());
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, selected 0
            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f, "An empty farm costs no mana.");
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 35

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected()); // sprayer waters plot 0
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection()); // selects ring
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);
            Assert.AreEqual(ItemActionResult.NotActive, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected()); // drops ring, sprayer remains
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow plot 1
            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.AreEqual(ItemActionResult.FarmClosed, _inventory.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_UseSelected_InsufficientMana_DoesNotChangePlots()
        {
            StartHost(startingMoney: 100, startingMana: 10f);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            Assert.AreEqual(ItemActionResult.NoMana, _inventory.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.AreEqual(10f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_StormStaff_HarvestsAllRipePlots_WithActorId()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // water 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // sow 2 (stays Seeded)
            Assert.AreEqual(2, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(2).Stage);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, selected 0
            var harvests = new List<FarmHarvest>();
            _farm.Harvested += harvests.Add;

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(2).Stage, "Only ripe plots are harvested.");
            Assert.AreEqual(8, _farm.RiceStock);
            Assert.AreEqual(2, harvests.Count);
            Assert.AreEqual(0, harvests[0].PlotIndex);
            Assert.AreEqual(1, harvests[1].PlotIndex);
            Assert.AreEqual(actor, harvests[0].ActorClientId);
            Assert.AreEqual(actor, harvests[1].ActorClientId);
            Assert.AreEqual(4, harvests[0].Amount);

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f, "Nothing left to harvest costs no mana.");
            Assert.AreEqual(8, _farm.RiceStock);
        }

        [UnityTest]
        public IEnumerator Host_WaterSprayer_WatersAllSeededPlots()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // sow 2

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(2).Stage);

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_ManaRootRing_PulsesNearbySeededPlot_AndDrainsMana()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            CreatePlotView(0, new Vector3(3f, 0f, 0f));
            CreatePlotView(1, new Vector3(6f, 0f, 0f));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow near plot 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow far plot 1
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(0.5f, _inventory.PassiveManaRegenBonus, 0.0001f);

            Assert.AreEqual(ItemActionResult.NotActive, _inventory.ServerUseSelected());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);

            _inventory.ServerTick(2f); // regen (2 + 0.5) * 2 clamps at 100, then pulse costs 8
            Assert.AreEqual(92f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage, "Plot 1 is outside the 5 m pulse radius.");

            _inventory.ServerTick(2f); // no seeded plot in radius: only regen +5 -> 97
            Assert.AreEqual(97f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);
        }

        [UnityTest]
        public IEnumerator Host_ManaRootRing_StopsWhenManaLowOrFarmClosed()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            CreatePlotView(1, new Vector3(2f, 0f, 0f));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 (no view: not pulseable)
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55
            Assert.IsTrue(_farm.ServerSetSeized(true));
            _inventory.ServerTick(2f);
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f, "A closed farm blocks the pulse without spending mana.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);

            Assert.IsTrue(_farm.ServerSetSeized(false));
            PlayerInventory low = SpawnInventory(Vector3.zero, 0f, ItemRules.MaxStamina, 0, "LowManaInventory");
            Assert.AreEqual(ItemActionResult.Ok, low.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55 - 45 = 10
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow plot 1

            low.ServerTick(2f); // regen (2 + 0.5) * 2 = 5 mana < 8: no pulse
            Assert.AreEqual(5f, low.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);

            low.ServerTick(2f); // regen 5 + 5 = 10 >= 8: pulse waters plot 1 and costs 8 -> 2
            Assert.AreEqual(2f, low.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
        }

        [UnityTest]
        public IEnumerator Host_CycleSelection_DropSelected_AndSelectionClamps()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerDropSelected());

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, selected 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 50, selected stays 0
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.AreEqual("storm_staff", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.AreEqual(1, _inventory.SelectedIndex);
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected()); // drops sprayer, clamps to 0
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual("storm_staff", _inventory.GetItemId(0));
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.IsFalse(_inventory.HasItem("water_sprayer"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(50, _economy.Money, "Dropping does not refund money.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.IsNull(_inventory.SelectedItem);
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerDropSelected());
        }

        [UnityTest]
        public IEnumerator Host_BuyWithSpecialMoney_RequiresDungeonAndSpecialFunds()
        {
            StartHost(startingMoney: 0);
            yield return null;
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(ItemActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            Assert.AreEqual(ItemActionResult.NotInDungeon, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(50, _economy.SpecialMoney);

            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(20, _economy.SpecialMoney);
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.ManaPotion));
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(10, _economy.SpecialMoney);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(10, _economy.SpecialMoney);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.ManaPotion), "Normal money is still empty.");
            Assert.AreEqual(10, _economy.SpecialMoney);
        }

        [UnityTest]
        public IEnumerator Host_StaminaDrain_ScalesWithLoad_JumpCost_AndRegenDelay()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            Assert.AreEqual(90f, _inventory.Stamina, 0.0001f, "Empty load drains 10/s.");
            Assert.IsTrue(_inventory.IsSprinting);

            Assert.IsTrue(_inventory.ServerSetSprinting(false));
            _inventory.ServerTick(0.5f);
            Assert.AreEqual(90f, _inventory.Stamina, 0.0001f, "No regen during the 1 s delay.");
            _inventory.ServerTick(0.5f);
            Assert.AreEqual(93f, _inventory.Stamina, 0.0001f);
            _inventory.ServerTick(1f);
            Assert.AreEqual(99f, _inventory.Stamina, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(16f, ItemRules.SprintDrainPerSecond(_inventory.Weight, _inventory.Capacity), 0.0001f);
            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            Assert.AreEqual(83f, _inventory.Stamina, 0.0001f, "8 kg of 10 kg capacity drains 16/s.");
            Assert.AreEqual(19.2f, ItemRules.JumpDrainFor(_inventory.Weight, _inventory.Capacity), 0.0001f);
            Assert.IsTrue(_inventory.ServerApplyJump());
            Assert.AreEqual(63.8f, _inventory.Stamina, 0.0001f);

            _inventory.ServerTick(10f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.0001f);
            Assert.IsFalse(_inventory.IsSprinting, "Hitting zero stamina clears the sprint state.");
            Assert.IsFalse(_inventory.CanSprint);
            _inventory.ServerTick(1f);
            Assert.AreEqual(6f, _inventory.Stamina, 0.0001f, "Regen resumes once the delay has elapsed.");
            Assert.IsFalse(_inventory.CanJump);
            Assert.IsFalse(_inventory.ServerApplyJump());
            Assert.AreEqual(6f, _inventory.Stamina, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_RequestRpcs_RouteOwnerIntents()
        {
            StartHost(startingMoney: 40);
            yield return null;
            ulong actor = _manager.LocalClientId;
            _inventory.RequestBuy(ShopOfferKind.Gear, "water_sprayer");
            yield return WaitUntil(() => _inventory.ItemCount == 1 && _economy.Money == 20, 3f);
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            _inventory.RequestUseSelected();
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            Assert.That(_inventory.Mana, Is.InRange(78f, 90f));

            _inventory.RequestCycleSelection();
            yield return null;
            Assert.AreEqual(0, _inventory.SelectedIndex, "Cycling a single item wraps back to itself.");

            _inventory.RequestBuy(ShopOfferKind.ManaPotion);
            yield return WaitUntil(() => _inventory.ManaPotions == 1 && _economy.Money == 10, 3f);
            _inventory.RequestUseManaPotion();
            yield return WaitUntil(() => _inventory.ManaPotions == 0 && _inventory.Mana > 99f, 3f);

            _inventory.RequestDropSelected();
            yield return WaitUntil(() => _inventory.ItemCount == 0, 3f);
            Assert.AreEqual(-1, _inventory.SelectedIndex);

            _inventory.NotifySprinting(true);
            yield return WaitUntil(() => _inventory.IsSprinting, 3f);
            _inventory.NotifySprinting(false);
            yield return WaitUntil(() => !_inventory.IsSprinting, 3f);

            float beforeJump = _inventory.Stamina;
            _inventory.NotifyJump();
            yield return WaitUntil(() => _inventory.Stamina < beforeJump - 10f, 3f);
            Assert.GreaterOrEqual(_inventory.Stamina, 0f);
        }
    }
}
```

- [ ] **Step 2: รัน test เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryHostTests -o TestResults/inventory-fail.xml`
Expected: compile error — `PlayerInventory` not found

- [ ] **Step 3: เขียน `Assets/Scripts/Items/PlayerInventory.cs` ตาม Interfaces**

ระวัง: (1) ทุก RPC ต้องมี `if (!IsSpawned) return;` ในเมธอด `Request*`/`Notify*` ฝั่ง caller (2) `[ServerRpc]` ไม่ระบุ `RequireOwnership` → default true = owner เท่านั้น (3) `ServerBuyCore` ตรวจทุกเงื่อนไขก่อนเรียก `EconomyManager.ServerSpendMoney`/`ServerSpendSpecialMoney` และถ้า `Pay` ไม่ `Ok` ต้องไม่ mutate inventory (4) `EnsureFarm`/`EnsureEconomy` หาตัว spawned ที่ `NetworkManager` ตรงกันแบบเดียวกับ `EconomyManager` (5) ไม่มี `using Unity.Collections`

- [ ] **Step 4: รัน test เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerInventoryHostTests -o TestResults/inventory-pass.xml`
Expected: PASS 15/15 (Task 1–2 tests ยังผ่าน)

- [ ] **Step 5: บันทึกผล**

---

### Task 4: `PlayerHud` — HUD ขั้นต่ำ (Mana/Stamina/Weight/Hand/Potions/Hint + prompt)

**Files:**
- Create: `Assets/Scripts/Items/PlayerHud.cs`
- Test: `Assets/Tests/PlayMode/PlayerHudTests.cs`

**Interfaces:**
- Consumes: `PlayerInventory` (`Mana`, `MaxMana`, `Stamina`, `MaxStamina`, `Weight`, `Capacity`, `SelectedItem`, `ManaPotions`, `BoundInventory`/`IsSpawned` — Task 3), `ItemRules` (`FormatManaLine`, `FormatStaminaLine`, `FormatWeightLine`, `FormatHandLine`, `FormatPotionsLine`, `FormatActionHint` — Task 1), `ItemDefinition`, `EconomyManager`/`FarmManager` prefabs (tests เท่านั้น)
- Produces:
  - `ChromaDemo.PlayerHud : MonoBehaviour` (โครงเดียวกับ `EconomyHud`/`FarmHud`):
    - constants ชื่อ UI: `CanvasName = "PlayerCanvas"`, `PanelName = "PlayerPanel"`, `ManaTextName = "ManaText"`, `StaminaTextName = "StaminaText"`, `WeightTextName = "WeightText"`, `HandTextName = "HandText"`, `PotionTextName = "PotionText"`, `HintTextName = "HintText"`, `PromptPanelName = "PlayerPromptPanel"`, `PromptTextName = "PromptText"`
    - properties: `public PlayerInventory BoundInventory => _inventory;` · `public string PromptText => _promptText != null ? _promptText.text : string.Empty;` · `public bool IsPromptVisible => _promptPanel != null && _promptPanel.activeSelf;`
    - static formatters (delegate ไป `ItemRules`): `FormatMana(float mana, float maxMana)`, `FormatStamina(float stamina, float maxStamina)`, `FormatWeight(float weight, float capacity)`, `FormatHand(ItemDefinition selected)`, `FormatPotions(int potions)`, `FormatHint(ItemDefinition selected, float mana, int potions)`
    - `public void Bind(PlayerInventory inventory)` — `_inventory = inventory`; ถ้า null → `Unbind()`; ไม่งั้น `SetVisible(true); Refresh();`
    - `public void Unbind()` — `_inventory = null; SetPrompt(string.Empty);` เคลียร์ข้อความทุกบรรทัดเป็น `string.Empty`; `SetVisible(false);`
    - `public void SetPrompt(string text)` — `_promptText.text = text ?? string.Empty;` และ `_promptPanel.SetActive(!string.IsNullOrEmpty(_promptText.text));`
    - `Awake()`: `BuildUi(); SetPrompt(string.Empty); SetVisible(false);` · `OnDestroy()`: `Unbind();`
    - `Update()`: ถ้า `_inventory == null` return; ถ้า `!_inventory.IsSpawned` → `Unbind(); return;` ไม่งั้น `Refresh();`
    - `Refresh()`: `_manaText.text = FormatMana(_inventory.Mana, _inventory.MaxMana);` `_staminaText.text = FormatStamina(_inventory.Stamina, _inventory.MaxStamina);` `_weightText.text = FormatWeight(_inventory.Weight, _inventory.Capacity);` `_handText.text = FormatHand(_inventory.SelectedItem);` `_potionText.text = FormatPotions(_inventory.ManaPotions);` `_hintText.text = FormatHint(_inventory.SelectedItem, _inventory.Mana, _inventory.ManaPotions);`
    - `BuildUi()` (uGUI สร้างด้วยโค้ด, ฟอนต์ `LegacyRuntime.ttf`, สีขาว, `raycastTarget = false`, `horizontalOverflow = Overflow`, `verticalOverflow = Overflow` เหมือน HUD อื่น):
      - `PlayerCanvas` (child ของ GameObject นี้): `Canvas` (ScreenSpaceOverlay) + `CanvasScaler` + `GraphicRaycaster`
      - `PlayerPanel` (child ของ canvas, top-left anchor ที่ `x=16, y=16, width=560, height=164`): `Image` สี `(0, 0, 0, 0.55f)`
      - ลูกของ `PlayerPanel` (anchor top-left, `alignment = TextAnchor.MiddleLeft`, fontSize 16 ยกเว้น HintText = 14): `ManaText` `(12, 8, 536, 24)` · `StaminaText` `(12, 32, 536, 24)` · `WeightText` `(12, 56, 536, 24)` · `HandText` `(12, 80, 536, 24)` · `PotionText` `(12, 104, 536, 24)` · `HintText` `(12, 130, 536, 24)` (fontSize 14)
      - `PlayerPromptPanel` (child ของ canvas, bottom-center anchor `y=152, width=560, height=44`): `Image` สี `(0, 0, 0, 0.55f)`; ลูก `PromptText` stretch เต็ม panel (`offsetMin (8,4)`, `offsetMax (-8,-4)`, pivot 0.5,0.5), fontSize 20, `TextAnchor.MiddleCenter`; เริ่มต้น panel ปิด (`SetActive(false)` ผ่าน `SetPrompt("")`)
      - ไม่มีปุ่ม/InputField → ไม่ต้องมี EventSystem

- [ ] **Step 1: เขียน failing test `Assets/Tests/PlayMode/PlayerHudTests.cs`**

```csharp
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class PlayerHudTests
    {
        private const ushort TestPort = 47913;
        private GameObject _hudGo;
        private PlayerHud _hud;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _inventoryGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private void StartHost(int startingMoney = 100, float startingMana = 10f)
        {
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventoryGo = new GameObject("PlayerInventory");
            _inventoryGo.AddComponent<NetworkObject>();
            _inventory = _inventoryGo.AddComponent<PlayerInventory>();
            _inventory.ConfigureServer(startingMana, ItemRules.MaxStamina, 0);
            _inventoryGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_inventoryGo != null) Object.Destroy(_inventoryGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_hudGo != null) Object.Destroy(_hudGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                Object.Destroy(leftover.gameObject);
            }
            EconomyManager leftoverEconomy = Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("PlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();
            yield return null;

            Assert.AreEqual("Mana: 45/100", PlayerHud.FormatMana(45.4f, 100f));
            Assert.AreEqual("Stamina: 100/100", PlayerHud.FormatStamina(99.6f, 100f));
            Assert.AreEqual("Weight: 8.5/10.0", PlayerHud.FormatWeight(8.5f, 10f));
            Assert.AreEqual("Hand: (none)", PlayerHud.FormatHand(null));
            Assert.AreEqual("Potions: 2", PlayerHud.FormatPotions(2));
            Assert.AreEqual("No items", PlayerHud.FormatHint(null, 100f, 0));

            Transform canvasTransform = _hudGo.transform.Find("PlayerCanvas");
            Assert.IsNotNull(canvasTransform, "PlayerCanvas must be a child of PlayerHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Player HUD must be hidden until bound to an inventory.");

            const string panel = "PlayerCanvas/PlayerPanel/";
            Assert.IsNotNull(_hudGo.transform.Find(panel + "ManaText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "StaminaText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "WeightText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "HandText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "PotionText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "HintText").GetComponent<Text>());
            Transform promptPanel = _hudGo.transform.Find("PlayerCanvas/PlayerPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(promptPanel.Find("PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.gameObject.activeSelf, "Prompt panel starts hidden.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
            Assert.IsNull(_hud.BoundInventory);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToInventory_ShowsAndUpdatesLines_Prompt_Hint_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("PlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();
            StartHost(startingMoney: 100, startingMana: 10f);
            yield return null;
            yield return null;

            _hud.Bind(_inventory);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Text manaText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/ManaText").GetComponent<Text>();
            Text staminaText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/StaminaText").GetComponent<Text>();
            Text weightText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/WeightText").GetComponent<Text>();
            Text handText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/HandText").GetComponent<Text>();
            Text potionText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/PotionText").GetComponent<Text>();
            Text hintText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/HintText").GetComponent<Text>();
            Text promptText = _hudGo.transform.Find("PlayerCanvas/PlayerPromptPanel/PromptText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_inventory, _hud.BoundInventory);
            Assert.AreEqual(PlayerHud.FormatMana(_inventory.Mana, _inventory.MaxMana), manaText.text);
            Assert.AreEqual(PlayerHud.FormatStamina(_inventory.Stamina, _inventory.MaxStamina), staminaText.text);
            Assert.AreEqual("Weight: 0.0/10.0", weightText.text);
            Assert.AreEqual("Hand: (none)", handText.text);
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.AreEqual("No items", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 30 -> 70, 8 kg
            yield return null;
            Assert.AreEqual("Weight: 8.0/10.0", weightText.text);
            Assert.AreEqual("Hand: Storm Staff", handText.text);
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 70 -> 60, potions 1, 8.5 kg
            yield return null;
            Assert.AreEqual("Weight: 8.5/10.0", weightText.text);
            Assert.AreEqual("Potions: 1", potionText.text);
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop  [G] Drink potion", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseManaPotion()); // 10 + ~0 + 40 = ~50
            yield return null;
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.That(_inventory.Mana, Is.InRange(49f, 60f));
            Assert.AreEqual(PlayerHud.FormatMana(_inventory.Mana, _inventory.MaxMana), manaText.text);
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", hintText.text);

            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            yield return null;
            Assert.AreEqual(PlayerHud.FormatStamina(_inventory.Stamina, _inventory.MaxStamina), staminaText.text);
            Assert.That(_inventory.Stamina, Is.LessThan(91f));
            Assert.IsTrue(_inventory.ServerSetSprinting(false));

            _hud.SetPrompt("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)");
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", promptText.text);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", _hud.PromptText);
            Assert.IsTrue(_hud.IsPromptVisible);
            _hud.SetPrompt(null);
            Assert.AreEqual("", promptText.text);
            Assert.IsFalse(_hud.IsPromptVisible);

            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled, "HUD must hide after unbind.");
            Assert.IsNull(_hud.BoundInventory);
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }
    }
}
```

- [ ] **Step 2: รัน test เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerHudTests -o TestResults/hud-fail.xml`
Expected: compile error — `PlayerHud` not found

- [ ] **Step 3: เขียน `Assets/Scripts/Items/PlayerHud.cs` ตาม Interfaces**

- [ ] **Step 4: รัน test เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.PlayerHudTests -o TestResults/hud-pass.xml`
Expected: PASS 2/2

- [ ] **Step 5: บันทึกผล**

---

### Task 5: `ItemShopView` + `ItemInteractor` + Stamina gate ใน `FirstPersonController` + prefab `NetworkPlayer`

**Files:**
- Create: `Assets/Scripts/Items/ItemShopView.cs`, `Assets/Scripts/Items/ItemInteractor.cs`
- Modify: `Assets/Scripts/Player/FirstPersonController.cs` (เฉพาะ Stamina gating + notify)
- Modify: `Assets/Editor/NetworkPlayerPrefabBuilder.cs` (เพิ่ม `PlayerInventory` + `ItemInteractor`)
- Generated by builder: `Assets/Resources/Network/NetworkPlayer.prefab` (สร้างใหม่)
- Test: `Assets/Tests/PlayMode/ItemInteractorTests.cs`, `Assets/Tests/PlayMode/PlayerStaminaMovementTests.cs`

**Interfaces:**
- Consumes: `ItemRules`, `ShopOfferKind`, `ShopPrompt`, `ItemActionResult` (Task 1), `ItemDatabase`, `ItemDefinition` (Task 2), `PlayerInventory` (`RequestBuy`, `RequestUseSelected`, `RequestCycleSelection`, `RequestUseManaPotion`, `RequestDropSelected`, `NotifySprinting`, `NotifyJump`, `ServerBuy`, `CanSprint`, `CanJump`, `Mana`, `Stamina`, `Weight`, `Capacity`, `BagLevel`, `SelectedIndex`, `ManaPotions`, `IsSprinting` — Task 3), `PlayerHud` (Task 4), `EconomyManager` (`Money`, `IsGameOver` — Plan 4), `FirstPersonController` (`IsCursorLocked`, `HorizontalSpeed`, `IsGrounded`), `NetworkPlayer` prefab
- Produces:
  - `ChromaDemo.ItemShopView : MonoBehaviour` — marker บน collider ของแท่นขาย (เหมือน `EconomyStationView`):
    - `[SerializeField] private ShopOfferKind offerKind = ShopOfferKind.None;` · `[SerializeField] private string itemId = string.Empty;`
    - `public ShopOfferKind OfferKind => offerKind;` · `public string ItemId => itemId;`
    - `public void Configure(ShopOfferKind kind, string id = "")` — `offerKind = kind; itemId = id ?? string.Empty;`
  - `ChromaDemo.ItemInteractor : NetworkBehaviour` (`[RequireComponent(typeof(NetworkPlayer))]`, อยู่บน prefab `NetworkPlayer`; ทำเหมือน `EconomyInteractor` ทุกอย่าง):
    - `public const float DefaultInteractRange = ItemRules.InteractRange;`
    - serialized: `[SerializeField] private Camera playerCamera;` · `[SerializeField] private float interactRange = DefaultInteractRange;`
    - properties: `InteractRange` (get/set clamp ≥ 0.1f), `BoundInventory` (`PlayerInventory`), `BoundEconomy` (`EconomyManager`), `CurrentPrompt` (`ShopPrompt`, default `ShopPrompt.None`), `CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked`
    - Awake: `_fpc = GetComponent<FirstPersonController>(); _inventory = GetComponent<PlayerInventory>(); if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);` สร้าง `InputAction` 5 ตัว (Button): `ItemInteract` = `"<Keyboard>/e"`, `ItemUse` = `"<Keyboard>/f"`, `ItemPotion` = `"<Keyboard>/g"`, `ItemCycle` = `"<Keyboard>/q"`, `ItemDrop` = `"<Keyboard>/t"`
    - `OnEnable()`: ถ้า `IsSpawned && IsOwner` → `EnableActions();`
    - `OnNetworkSpawn()`: `enabled = IsOwner; if (IsOwner) EnableActions();`
    - `OnDisable()`: `DisableActions(); CurrentPrompt = ShopPrompt.None; if (_hud != null) { if (_hud.BoundInventory == _inventory) _hud.Unbind(); _hud = null; }`
    - `OnDestroy()`: `DisableActions();` dispose actions ทั้ง 5; `base.OnDestroy();`
    - `public void BindEconomy(EconomyManager economy)` · `public void Unbind()` (`_economy = null; CurrentPrompt = ShopPrompt.None; PushPrompt();`)
    - `Update()`: ถ้า `!IsSpawned || !IsOwner` return; ถ้า `!_actionsEnabled` → `EnableActions();` `EnsureHud();` ถ้า `!CursorAllowsInteraction` → `CurrentPrompt = ShopPrompt.None; PushPrompt(); return;` `ShopPrompt prompt = RefreshPrompt();` แล้ว: ถ้า `prompt.IsActionable && _interactAction.WasPressedThisFrame() && _inventory != null` → `_inventory.RequestBuy(prompt.OfferKind, prompt.ItemId);`; `_useAction.WasPressedThisFrame()` → `_inventory.RequestUseSelected();`; `_potionAction.WasPressedThisFrame()` → `_inventory.RequestUseManaPotion();`; `_cycleAction.WasPressedThisFrame()` → `_inventory.RequestCycleSelection();`; `_dropAction.WasPressedThisFrame()` → `_inventory.RequestDropSelected();` (ทุกปุ่ม guard `_inventory != null` / action != null; ใช้ if แยกกัน ปุ่มละครั้งต่อเฟรม — **ห้ามใช้ else if** เพราะ test 10 กดหลายปุ่มพร้อมกัน)
    - `public ShopPrompt EvaluatePrompt()` — ถ้า `_inventory == null || !_inventory.IsSpawned || playerCamera == null || !playerCamera.gameObject.activeInHierarchy` → `CurrentPrompt = ShopPrompt.None; return None;`; ray จาก `playerCamera.transform.position` ทิศ `forward`; `Physics.RaycastNonAlloc(ray, _hitBuffer, InteractRange, ~0, QueryTriggerInteraction.Ignore)` (buffer 16), ข้าม collider ของตัวเอง (`IsOwnCollider`: `owner == transform || owner.IsChildOf(transform)`), เลือก collider ใกล้สุด; ถ้าเจอ: `ItemShopView view = nearest.GetComponentInParent<ItemShopView>();` ถ้า `view != null && view.OfferKind != ShopOfferKind.None`: `EnsureEconomy(); int money = _economy != null ? _economy.Money : 0; bool gameOver = _economy != null && _economy.IsGameOver; ItemDefinition item = view.OfferKind == ShopOfferKind.Gear ? ItemDatabase.Find(view.ItemId) : null; prompt = ItemRules.ResolveShopPrompt(view.OfferKind, view.ItemId, item, money, gameOver, _inventory.Weight, _inventory.Capacity, view.OfferKind == ShopOfferKind.Gear && _inventory.HasItem(view.ItemId), _inventory.BagLevel);`; `CurrentPrompt = prompt; return prompt;`
    - `public bool TryInteract()` — `ShopPrompt prompt = EvaluatePrompt(); if (!IsSpawned || !IsOwner || !CursorAllowsInteraction || !prompt.IsActionable || _inventory == null) return false; _inventory.RequestBuy(prompt.OfferKind, prompt.ItemId); return true;`
    - `public ShopPrompt RefreshPrompt()` — ถ้า `!IsSpawned || !IsOwner` → `ShopPrompt.None`; `EnsureEconomy(); EnsureHud();` ถ้า `!CursorAllowsInteraction` → `CurrentPrompt = ShopPrompt.None; PushPrompt(); return ShopPrompt.None;` `ShopPrompt prompt = EvaluatePrompt(); PushPrompt(); return prompt;`
    - `EnsureEconomy()`: ถ้า `_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager` → หา `EconomyManager` ใน `FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)` ที่ `IsSpawned && NetworkManager == NetworkManager` แล้ว `BindEconomy(found)`
    - `EnsureHud()`: ถ้า `_hud == null` → `_hud = FindFirstObjectByType<PlayerHud>(); if (_hud != null && _inventory != null) _hud.Bind(_inventory);`
    - `PushPrompt()`: `if (_hud != null) _hud.SetPrompt(CurrentPrompt.Text ?? string.Empty);`
  - `ChromaDemo.FirstPersonController` (การเปลี่ยนแปลงเฉพาะ — signature ภายใน):
    - เพิ่ม field `private PlayerInventory _inventory;` (cache ใน `Awake`: `_inventory = GetComponent<PlayerInventory>();`) และ `private bool _reportedSprinting;`
    - `OnDisable()`: ก่อน `UnlockCursor()` → `if (_reportedSprinting && _inventory != null && _inventory.IsSpawned) { _inventory.NotifySprinting(false); } _reportedSprinting = false;`
    - ใน `UpdateMovement(dt)`:
      - jump: เงื่อนไขเป็น `if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && (_inventory == null || !_inventory.IsSpawned || _inventory.CanJump))` และหลังตั้ง `_verticalVelocity` + reset timers → `if (_inventory != null && _inventory.IsSpawned) _inventory.NotifyJump();`
      - sprint: `bool wantsSprint = _sprintAction.IsPressed() && move.y > 0.1f; bool sprinting = wantsSprint && (_inventory == null || !_inventory.IsSpawned || _inventory.CanSprint);` แล้ว `if (_inventory != null && _inventory.IsSpawned && sprinting != _reportedSprinting) { _reportedSprinting = sprinting; _inventory.NotifySprinting(sprinting); }` — `targetSpeed = sprinting ? sprintSpeed : walkSpeed;` ที่เหลือเหมือนเดิม
      - เมื่อไม่มี `PlayerInventory` หรือ `!IsSpawned`: พฤติกรรมเหมือน Plan 1 ทุกประการ (walk 4, sprint 6.5, jump 1.2)
  - `NetworkPlayerPrefabBuilder.Build()` — หลัง block สร้าง `EconomyInteractor` (ก่อน `camGo.SetActive(false);`) แทรก:
    ```csharp
                root.AddComponent<PlayerInventory>();

                ItemInteractor itemInteractor = root.AddComponent<ItemInteractor>();
                var itemInteractorSo = new SerializedObject(itemInteractor);
                itemInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
                itemInteractorSo.ApplyModifiedPropertiesWithoutUndo();
    ```
    ห้ามแก้ส่วนอื่นของ builder

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/ItemInteractorTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class ItemInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47914;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private GameObject _obstacleGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private ItemInteractor _interactor;
        private ItemShopView _station;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(int startingMoney = 40)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _stationGo = new GameObject("TestItemStation");
            _stationGo.transform.position = Vector3.zero;
            BoxCollider stationCollider = _stationGo.AddComponent<BoxCollider>();
            stationCollider.center = new Vector3(0f, 0.8f, 0f);
            stationCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            _station = _stationGo.AddComponent<ItemShopView>();
            _station.Configure(ShopOfferKind.Gear, "water_sprayer");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _interactor = null;
            _inventory = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _interactor = _player.GetComponent<ItemInteractor>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _interactor == null || _inventory == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "ItemInteractor missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction, 3f);
            yield return WaitUntil(() => _inventory.IsSpawned, 3f);
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_obstacleGo != null) UnityEngine.Object.Destroy(_obstacleGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_NoTarget_ReturnsNone()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing +Z, away from the station at the origin
            yield return null;
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_GearStation_BuysItem_ThroughCameraRaycast()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.Gear, "storm_staff");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f); // look down at the station
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "Camera raycast must hit the station collider.");
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);
            Assert.AreEqual("storm_staff", prompt.ItemId);
            Assert.AreEqual(ItemActionResult.Ok, prompt.Status);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30) 8.0 kg", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.IsTrue(_inventory.HasItem("storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(ItemActionResult.AlreadyOwned, prompt.Status);
            Assert.AreEqual("Storm Staff: Already owned", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
        }

        [UnityTest]
        public IEnumerator PressE_LookingAtStation_BuysThroughInput()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.OfferKind == ShopOfferKind.ManaPotion, 3f);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _inventory.ManaPotions == 1 && _economy.Money == 30, 3f);
            Release(_keyboard.eKey);
            yield return null;
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(30, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_PotionStation_ShowsInsufficientFundsAndOverweight()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, 8 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 60, 8.5 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 50, 9.0 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 40, 9.5 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 30, 10.0 kg
            Assert.AreEqual(4, _inventory.ManaPotions);

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            ShopPrompt heavy = _interactor.RefreshPrompt();
            Assert.IsTrue(heavy.HasTarget);
            Assert.IsFalse(heavy.IsActionable);
            Assert.AreEqual(ItemActionResult.Overweight, heavy.Status);
            Assert.AreEqual("Mana potion: Too heavy (carry 10.5/10.0)", heavy.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(4, _inventory.ManaPotions);
            Assert.AreEqual(30, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(25)); // money 5
            ShopPrompt poor = _interactor.EvaluatePrompt();
            Assert.IsTrue(poor.HasTarget);
            Assert.IsFalse(poor.IsActionable);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, poor.Status);
            Assert.AreEqual("Mana potion: Not enough money (need 10)", poor.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(5, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_BagUpgradeStation_BuysUpgrade_ThenMaxLevel()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.BagUpgrade, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(ShopOfferKind.BagUpgrade, prompt.OfferKind);
            Assert.AreEqual("Bag upgrade Lv 0 -> 1: [E] Buy (25) (+5.0 kg)", prompt.Text);
            Assert.IsTrue(prompt.IsActionable);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(75, _economy.Money);

            Assert.IsTrue(_interactor.TryInteract()); // lvl 2 -> 50
            Assert.IsTrue(_interactor.TryInteract()); // lvl 3 -> 25
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(25, _economy.Money);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, prompt.Status);
            Assert.AreEqual("Bag: Max level", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_OutOfRange_ReturnsNone_AndRangeClamps()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 9f), 180f, 5f);
            yield return null;
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "The station is ~9 m away, beyond the default 4 m range.");
            Assert.IsFalse(_interactor.TryInteract());

            _interactor.InteractRange = 11f;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);
            _interactor.InteractRange = 1f;
            Assert.AreEqual(1f, _interactor.InteractRange, 0.0001f);
            _interactor.InteractRange = 0f;
            Assert.AreEqual(0.1f, _interactor.InteractRange, 0.0001f, "InteractRange clamps to a positive minimum.");
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_SkipsOwnCapsule_AndRespectsObstacles()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.IsNotNull(_player.GetComponent<CharacterController>());
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget, "The local player's own CharacterController must never block the item raycast.");
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);

            _obstacleGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacleGo.name = "TestObstacle";
            _obstacleGo.transform.position = new Vector3(0f, 0.8f, 1.5f);
            _obstacleGo.transform.localScale = new Vector3(2.5f, 2.5f, 0.5f);
            Physics.SyncTransforms();
            yield return null;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "A solid obstacle between the camera and the station blocks the prompt.");
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator PressKeys_FUse_QCycle_GDrink_TDrop_WorkThroughInput()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg, selected 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 35, 4.5 kg, selected 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 -> Seeded
            yield return null;

            Press(_keyboard.fKey);
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            Release(_keyboard.fKey);
            yield return null;
            Assert.That(_inventory.Mana, Is.InRange(78f, 90f), "Water Sprayer costs 20 mana.");

            Press(_keyboard.qKey);
            yield return WaitUntil(() => _inventory.SelectedIndex == 1, 3f);
            Release(_keyboard.qKey);
            yield return null;
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);

            Press(_keyboard.fKey);
            yield return null;
            yield return null;
            Release(_keyboard.fKey);
            yield return null;
            Assert.AreEqual(2, _inventory.ItemCount, "F on a passive item must not change the inventory.");
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);

            Press(_keyboard.qKey);
            yield return WaitUntil(() => _inventory.SelectedIndex == 0, 3f);
            Release(_keyboard.qKey);
            yield return null;
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 25, potions 1
            yield return null;
            Press(_keyboard.gKey);
            yield return WaitUntil(() => _inventory.ManaPotions == 0, 3f);
            Release(_keyboard.gKey);
            yield return null;
            Assert.IsTrue(_inventory.Mana > 95f, "Potion restores 40 mana, clamped to 100.");

            Press(_keyboard.tKey);
            yield return WaitUntil(() => _inventory.ItemCount == 1, 3f);
            Release(_keyboard.tKey);
            yield return null;
            Assert.IsFalse(_inventory.HasItem("water_sprayer"));
            Assert.IsTrue(_inventory.HasItem("mana_root_ring"));
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);
        }

        [UnityTest]
        public IEnumerator RefreshPrompt_WritesPromptToHud_AndClearsWhenLookingAway()
        {
            _hudGo = new GameObject("PlayerHud");
            PlayerHud hud = _hudGo.AddComponent<PlayerHud>();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", hud.PromptText);
            Assert.IsTrue(hud.IsPromptVisible);
            Assert.AreSame(_inventory, hud.BoundInventory, "ItemInteractor binds the PlayerHud to the local inventory.");

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", hud.PromptText);
            Assert.IsFalse(hud.IsPromptVisible);
        }

        [UnityTest]
        public IEnumerator CursorUnlock_Esc_ClearsPrompt_AndBlocksKeys()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable, 3f);

            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(_player.GetComponent<FirstPersonController>().IsCursorLocked, "Esc unlocks the cursor.");

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);

            Press(_keyboard.eKey);
            Press(_keyboard.gKey);
            Press(_keyboard.qKey);
            Press(_keyboard.fKey);
            Press(_keyboard.tKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            Release(_keyboard.gKey);
            Release(_keyboard.qKey);
            Release(_keyboard.fKey);
            Release(_keyboard.tKey);
            yield return null;
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.ManaPotions);

            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsTrue(_player.GetComponent<FirstPersonController>().IsCursorLocked, "Left click re-locks the cursor.");
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
        }
    }
}
```

- [ ] **Step 2: เขียน failing tests `Assets/Tests/PlayMode/PlayerStaminaMovementTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerStaminaMovementTests : InputTestFixture
    {
        private const ushort TestPort = 47915;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private NetworkPlayer _player;
        private FirstPersonController _fpc;
        private PlayerInventory _inventory;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _fpc = null;
            _inventory = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _fpc == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _fpc = _player.GetComponent<FirstPersonController>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _fpc == null || _inventory == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_fpc, "FirstPersonController missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsTrue(_inventory.IsOwner);
            yield return WaitUntil(() => _fpc.enabled && _fpc.IsCursorLocked && _fpc.IsGrounded, 3f);
            yield return WaitUntil(() => Mathf.Abs(_inventory.Stamina - ItemRules.MaxStamina) < 1f, 3f);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Sprint_WithShift_DrainsStamina_StopsAtZero_AndRecovers()
        {
            StartHost();
            yield return WaitForPlayer();
            Assert.AreEqual(100f, _inventory.Stamina, 1f);

            Press(_keyboard.wKey);
            yield return null;
            Press(_keyboard.leftShiftKey);
            yield return WaitUntil(() => _inventory.IsSprinting && _fpc.HorizontalSpeed > 6f, 3f);
            Assert.AreEqual(6.5f, _fpc.HorizontalSpeed, 0.1f);

            // Drain deterministically to zero through the server tick while sprinting.
            _inventory.ServerTick(10f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.001f);
            Assert.IsFalse(_inventory.IsSprinting);
            Assert.IsFalse(_inventory.CanSprint);
            yield return WaitUntil(() => Mathf.Abs(_fpc.HorizontalSpeed - 4f) < 0.1f, 2f);
            Assert.AreEqual(4f, _fpc.HorizontalSpeed, 0.1f, "Zero stamina forces walking speed.");

            Release(_keyboard.leftShiftKey);
            Release(_keyboard.wKey);
            yield return null;
            yield return null;

            _inventory.ServerTick(1f);
            _inventory.ServerTick(1f);
            Assert.GreaterOrEqual(_inventory.Stamina, 11f, "Stamina regenerates after the 1 s delay.");
            Assert.IsTrue(_inventory.CanSprint);

            Press(_keyboard.wKey);
            yield return null;
            Press(_keyboard.leftShiftKey);
            yield return WaitUntil(() => _inventory.IsSprinting && _fpc.HorizontalSpeed > 6f, 3f);
            Assert.AreEqual(6.5f, _fpc.HorizontalSpeed, 0.1f, "Sprinting is allowed again once stamina has recovered.");
            Release(_keyboard.leftShiftKey);
            Release(_keyboard.wKey);
        }

        [UnityTest]
        public IEnumerator Jump_SpendsStamina_AndIsBlockedWhenExhausted()
        {
            StartHost();
            yield return WaitForPlayer();
            float baseY = _player.transform.position.y;
            Assert.GreaterOrEqual(_inventory.Stamina, 99f);

            Press(_keyboard.spaceKey);
            bool airborne = false;
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_player.transform.position.y > baseY + 0.3f) airborne = true;
                if (airborne && _fpc.IsGrounded) break;
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsTrue(airborne, "Jump must work at full stamina.");
            Assert.AreEqual(88f, _inventory.Stamina, 2f, "Jump costs 12 stamina at zero load.");
            yield return WaitUntil(() => _fpc.IsGrounded, 2f);

            _inventory.ServerSetSprinting(true);
            _inventory.ServerTick(100f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.001f);
            Assert.IsFalse(_inventory.CanJump);

            Press(_keyboard.spaceKey);
            bool jumpedWhileExhausted = false;
            float waitEnd = Time.realtimeSinceStartup + 0.35f;
            while (Time.realtimeSinceStartup < waitEnd)
            {
                if (_player.transform.position.y > baseY + 0.2f) jumpedWhileExhausted = true;
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsFalse(jumpedWhileExhausted, "Jump must be blocked at zero stamina.");
            yield return null;

            _inventory.ServerTick(1f);
            Assert.That(_inventory.Stamina, Is.InRange(5.5f, 9f));
            Assert.IsFalse(_inventory.CanJump, "6 stamina is below the 12 stamina jump cost.");
            Press(_keyboard.spaceKey);
            yield return null;
            yield return null;
            bool jumpedAtSix = _player.transform.position.y > baseY + 0.2f;
            Release(_keyboard.spaceKey);
            Assert.IsFalse(jumpedAtSix, "Jump needs 12 stamina.");
            yield return null;

            _inventory.ServerTick(1f);
            Assert.GreaterOrEqual(_inventory.Stamina, 11.9f);
            Assert.IsTrue(_inventory.CanJump);
            Press(_keyboard.spaceKey);
            bool jumpedAfterRegen = false;
            deadline = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_player.transform.position.y > baseY + 0.3f)
                {
                    jumpedAfterRegen = true;
                    break;
                }
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsTrue(jumpedAfterRegen, "Jump becomes available once stamina reaches the cost.");
        }
    }
}
```

- [ ] **Step 3: รัน tests เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemInteractorTests -o TestResults/interactor-fail.xml` (และ `--filter ChromaDemo.Tests.PlayerStaminaMovementTests`)
Expected: compile error — `ItemInteractor`/`ItemShopView` not found / `PlayerInventory` not found (prefab ยังไม่มี component)

- [ ] **Step 4: เขียน `ItemShopView.cs`, `ItemInteractor.cs`, แก้ `FirstPersonController.cs` และ `NetworkPlayerPrefabBuilder.cs` ตาม Interfaces**

- [ ] **Step 5: rebuild prefab `NetworkPlayer`**

ตรวจ `unity status` ว่า Editor ว่าง/ไม่มี instance ซ้อน → เปิด Editor → เมนู **ChromaDemo > Network > Rebuild Network Player Prefab**
Expected: Console แสดง `[NetworkPlayerPrefabBuilder] Built Assets/Resources/Network/NetworkPlayer.prefab` ไม่มี error; เปิด prefab เห็น `NetworkObject`, `NetworkTransform`, `NetworkPlayer`, `FirstPersonController` (disabled), `FarmInteractor`, `EconomyInteractor`, `PlayerInventory`, `ItemInteractor` (playerCamera ผูกกับ Main Camera); `Main Camera` ยัง inactive บน prefab

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode -o TestResults/after-task5.xml` (ปิด Editor ของเราก่อนถ้าใช้ CLI batchmode)
Expected: **passed ทั้งหมด 0 failed** — `ItemInteractorTests` 10/10, `PlayerStaminaMovementTests` 2/2 + ทุกเทสต์เดิมของ Plan 1–4/Audio (โดยเฉพาะ `FirstPersonControllerPlayModeTests` 6/6, `NetworkPlayerTests` 3/3, `EconomyInteractorTests`, `FarmInteractorTests`, `EconomySceneTests`, `AudioSceneTests` ต้องผ่านเหมือนเดิม)

- [ ] **Step 7: บันทึกผล**

---

### Task 6: ต่อเข้าฉาก `Coop_Test` (`ItemShop` stations + `PlayerHud` + เรียก `ItemCatalogBuilder`) + ตรวจรับ 2 อินสแตนซ์

**Files:**
- Create: `Assets/Scripts/...` (ไม่มี runtime ใหม่ใน task นี้)
- Create: `Assets/Editor/ItemAreaBuilder.cs`
- Modify: `Assets/Editor/CoopTestSceneBuilder.cs` (**เพิ่ม block ไอเทมต่อท้าย block เศรษฐกิจเท่านั้น — ห้ามแตะ/ลบ/สลับบรรทัดเสียงเดิมหรือบรรทัดเดิมอื่น ๆ**)
- Generated by builders: `Assets/Materials/Items/M_ManaPotion.mat`, `M_WaterSprayer.mat`, `M_StormStaff.mat`, `M_ManaRootRing.mat`, `M_BagUpgrade.mat`, `Assets/Scenes/Coop_Test.unity` (สร้างใหม่), `Assets/Resources/Items/*.asset` (ยืนยันว่ามีอยู่)
- Test: `Assets/Tests/PlayMode/ItemSceneTests.cs`

**Interfaces:**
- Consumes: `ItemCatalogBuilder` (`Build`, `ItemsDir`, `WaterSprayerId`, `StormStaffId`, `ManaRootRingId` — Task 2), `ItemDatabase` (Task 2), `PlayerHud` (Task 4), `ItemInteractor`/`ItemShopView`/`PlayerInventory` (Task 3, 5), `EconomyBootstrap`/`EconomyManager`/`FarmBootstrap`/`FarmManager`/`FarmHud`/`DayNightBootstrap`, `NetworkSession`, `AudioBootstrap`/`AudioManager`/`AudioDirector` (ของเพื่อนร่วมทีม — ห้ามแก้ แค่คงไว้), `CoopTestSceneBuilder`
- Produces:
  - `ChromaDemo.EditorTools.ItemAreaBuilder` (`public static class`):
    - constants: `MaterialsDir = "Assets/Materials/Items"`, `ShopRootName = "ItemShop"`, `StationsParentName = "Stations"`, `StationWidth = 1.0f`, `StationHeight = 1.2f`, `StationDepth = 0.8f`, `StationFirstX = -6.8f`, `StationPitchX = 1.4f`, `StationZ = 8.9f`, `ManaPotionStationName = "Station_ManaPotion"`, `WaterSprayerStationName = "Station_WaterSprayer"`, `StormStaffStationName = "Station_StormStaff"`, `ManaRootRingStationName = "Station_ManaRootRing"`, `BagUpgradeStationName = "Station_BagUpgrade"`
    - `public static Vector3 StationPosition(int index)` → `new Vector3(StationFirstX + index * StationPitchX, 0f, StationZ)` (x = -6.8, -5.4, -4.0, -2.6, -1.2; เรียงตามผนังเหนือ หันเข้าหาห้อง — ไม่ทับ `PlayerSlots` slot 3 `(0, 0.05, 8.2)` (ระยะห่างจากแท่นสุดท้าย ≥ 1.1 ม.), ไม่ทับ `Step_Low_1/2` ที่ z ≈ 6.6, ไม่ทับเสา `Pillar_NW/NE` ที่ z = 5)
    - `public static ItemShopView[] BuildStations()` — `Directory.CreateDirectory(MaterialsDir); AssetDatabase.Refresh();` สร้าง/อัปเดตวัสดุ 5 ตัว (URP/Lit fallback Standard, `_BaseColor`, `_Smoothness = 0.05f`, `_Metallic = 0f`, `EditorUtility.SetDirty`): `M_ManaPotion.mat` `(0.20f, 0.45f, 0.85f)` · `M_WaterSprayer.mat` `(0.20f, 0.70f, 0.75f)` · `M_StormStaff.mat` `(0.55f, 0.30f, 0.80f)` · `M_ManaRootRing.mat` `(0.25f, 0.65f, 0.45f)` · `M_BagUpgrade.mat` `(0.55f, 0.42f, 0.25f)`; สร้าง `ItemShop` root + ลูก `Stations`; สร้างแท่นตามลำดับ (index 0..4): `Station_ManaPotion` (`ShopOfferKind.ManaPotion`, `""`, วัสดุน้ำเงิน), `Station_WaterSprayer` (`Gear`, `"water_sprayer"`, ฟ้า), `Station_StormStaff` (`Gear`, `"storm_staff"`, ม่วง), `Station_ManaRootRing` (`Gear`, `"mana_root_ring"`, เขียว), `Station_BagUpgrade` (`BagUpgrade`, `""`, น้ำตาล) — แต่ละแท่น: `BoxCollider` center `(0, StationHeight * 0.5f, 0)` size `(StationWidth, StationHeight, StationDepth)`; ลูก `Body` primitive cube `localPosition (0, StationHeight * 0.5f, 0)`, `localScale (StationWidth, StationHeight, StationDepth)`, `DestroyImmediate(GetComponent<Collider>())`, `sharedMaterial` = วัสดุของแท่น; `ItemShopView view = stationGo.AddComponent<ItemShopView>(); view.Configure(kind, itemId);` คืน array ตามลำดับ
  - ฉาก `Assets/Scenes/Coop_Test.unity` (สร้างใหม่): เพิ่ม GameObject root `ItemShop` (ลูก `Stations/Station_ManaPotion|Station_WaterSprayer|Station_StormStaff|Station_ManaRootRing|Station_BagUpgrade`) + GameObject `PlayerHud` (`PlayerHud` component); `NetworkManager` ยังมี `NetworkConfig.PlayerPrefab` = prefab `NetworkPlayer` (มี `PlayerInventory` + `ItemInteractor` แล้วจาก Task 5) และรายการ prefab เดิมครบ (`DayNightCycle`, `FarmManager`, `EconomyManager`, `AudioNet`); ของเดิมทุกอย่าง (Environment/Lighting/Farm/Economy/DayNight/Audio block/ConnectionMenu/Build Settings) คงเดิมทุกบรรทัด; ไม่มี `PlayerInventory`/`ItemInteractor`/`PlayerHud` binding ในฉากก่อนกด Host

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/ItemSceneTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class ItemSceneTests
    {
        private const ushort TestPort = 47916;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening)
                {
                    candidate.Shutdown();
                }
            }

            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null)
                {
                    UnityEngine.Object.Destroy(candidate.gameObject);
                }
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasItemWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            PlayerHud hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            Assert.IsNotNull(hud, "PlayerHud missing from Coop_Test.");
            Canvas canvas = hud.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.IsFalse(canvas.enabled, "Player HUD must stay hidden before a host starts.");
            Assert.IsNull(hud.BoundInventory);

            string[] names = { "Station_ManaPotion", "Station_WaterSprayer", "Station_StormStaff", "Station_ManaRootRing", "Station_BagUpgrade" };
            ShopOfferKind[] kinds = { ShopOfferKind.ManaPotion, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.BagUpgrade };
            string[] ids = { "", "water_sprayer", "storm_staff", "mana_root_ring", "" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject stationGo = GameObject.Find("ItemShop/Stations/" + names[i]);
                Assert.IsNotNull(stationGo, "Missing ItemShop/Stations/" + names[i]);
                ItemShopView view = stationGo.GetComponent<ItemShopView>();
                Assert.IsNotNull(view, names[i] + " needs ItemShopView for raycast interaction.");
                Assert.AreEqual(kinds[i], view.OfferKind);
                Assert.AreEqual(ids[i], view.ItemId);
                Assert.IsNotNull(stationGo.GetComponent<BoxCollider>(), "Each item station needs a BoxCollider for the FPS raycast.");
            }

            Assert.AreEqual(5, UnityEngine.Object.FindObjectsByType<ItemShopView>(FindObjectsSortMode.None).Length);
            Assert.IsNotNull(ItemDatabase.Find("water_sprayer"));
            Assert.IsNotNull(ItemDatabase.Find("storm_staff"));
            Assert.IsNotNull(ItemDatabase.Find("mana_root_ring"));

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            GameObject playerPrefab = nm.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(playerPrefab.GetComponent<NetworkPlayer>());
            Assert.IsNotNull(playerPrefab.GetComponent<FirstPersonController>());
            Assert.IsNotNull(playerPrefab.GetComponent<FarmInteractor>());
            Assert.IsNotNull(playerPrefab.GetComponent<EconomyInteractor>());
            Assert.IsNotNull(playerPrefab.GetComponent<PlayerInventory>(), "NetworkPlayer prefab must carry PlayerInventory.");
            Assert.IsNotNull(playerPrefab.GetComponent<ItemInteractor>(), "NetworkPlayer prefab must carry ItemInteractor.");

            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>(), "EconomyBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>(), "FarmBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>(), "DayNightBootstrap must stay in Coop_Test.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<PlayerInventory>(), "PlayerInventory only exists after a player spawns.");

            // Teammate audio wiring (block in CoopTestSceneBuilder) must survive the scene rebuild.
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsPlayerWithInventory_BindsPlayerHud_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            PlayerHud hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
            Assert.IsNotNull(hud);
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));

            yield return WaitUntil(() =>
            {
                NetworkPlayer p = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (p == null || !p.IsOwner) return false;
                PlayerInventory found = p.GetComponent<PlayerInventory>();
                return found != null && found.IsSpawned && hud.BoundInventory == found;
            }, 5f);

            NetworkPlayer localPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            PlayerInventory inv = localPlayer.GetComponent<PlayerInventory>();
            ItemInteractor itemInteractor = localPlayer.GetComponent<ItemInteractor>();
            Assert.IsNotNull(itemInteractor);
            Canvas canvas = hud.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Assert.IsTrue(canvas.enabled);
            Text manaText = GameObject.Find("PlayerCanvas/PlayerPanel/ManaText").GetComponent<Text>();
            Text staminaText = GameObject.Find("PlayerCanvas/PlayerPanel/StaminaText").GetComponent<Text>();
            Text weightText = GameObject.Find("PlayerCanvas/PlayerPanel/WeightText").GetComponent<Text>();
            Text handText = GameObject.Find("PlayerCanvas/PlayerPanel/HandText").GetComponent<Text>();
            Text potionText = GameObject.Find("PlayerCanvas/PlayerPanel/PotionText").GetComponent<Text>();
            Text hintText = GameObject.Find("PlayerCanvas/PlayerPanel/HintText").GetComponent<Text>();
            yield return null;
            yield return null;

            Assert.AreEqual(100f, inv.Mana, 0.5f);
            Assert.AreEqual(100f, inv.Stamina, 0.5f);
            Assert.AreEqual("Mana: 100/100", manaText.text);
            Assert.AreEqual("Stamina: 100/100", staminaText.text);
            Assert.AreEqual("Weight: 0.0/10.0", weightText.text);
            Assert.AreEqual("Hand: (none)", handText.text);
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.AreEqual("No items", hintText.text);

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(farmBootstrap);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned
                && farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            Assert.AreEqual(40, economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, inv.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 30 -> 10
            Assert.AreEqual(10, economy.Money);
            yield return null;
            Assert.AreEqual("Weight: 8.0/10.0", weightText.text);
            Assert.AreEqual("Hand: Storm Staff", handText.text);
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", hintText.text);

            ulong actor = nm.LocalClientId;
            Assert.IsTrue(farm.ServerAddSeeds(2));
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, farm.ServerStartNewDay());
            Assert.AreEqual(FarmPlotStage.Grown, farm.GetPlot(0).Stage);
            Assert.AreEqual(ItemActionResult.Ok, inv.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Empty, farm.GetPlot(0).Stage);
            Assert.AreEqual(4, farm.RiceStock);
            Assert.That(inv.Mana, Is.InRange(69.5f, 74f));
            yield return null;
            Assert.AreEqual(PlayerHud.FormatMana(inv.Mana, inv.MaxMana), manaText.text);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "Player HUD must hide after the host leaves.");
            Assert.IsNull(hud.BoundInventory);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<PlayerInventory>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: `unity test --mode PlayMode --filter ChromaDemo.Tests.ItemSceneTests -o TestResults/item-scene-fail.xml`
Expected: FAIL — `PlayerHud missing from Coop_Test` / `Missing ItemShop/Stations/Station_ManaPotion` (compile ผ่านเพราะคลาสมีอยู่แล้ว)

- [ ] **Step 3: เขียน `ItemAreaBuilder.cs` และแก้ `CoopTestSceneBuilder.cs`**

- `ItemAreaBuilder.cs` (`namespace ChromaDemo.EditorTools`, `using System.IO; using UnityEditor; using UnityEngine;`) — ตาม Interfaces (helper `CreateOrUpdateMaterial` + `CreateStation` แบบเดียวกับ `EconomyAreaBuilder`)
- `CoopTestSceneBuilder.cs` — **ก่อนแก้ให้เปิดไฟล์อ่านยืนยันว่า block เสียง (`audioManagerGo`/`audioDirectorGo`/`audioBootstrap`/`audioNetPrefab`) และ block เศรษฐกิจยังอยู่เหมือนเดิม; ห้ามลบ/แก้/ย้ายบรรทัดใด ๆ ที่มีอยู่ — แทรกจุดเดียวหลัง `economyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` (บรรทัดสุดท้ายของ block เศรษฐกิจ) และก่อน `EditorSceneManager.MarkSceneDirty(scene);`:**
```csharp
            ItemCatalogBuilder.Build();
            ItemAreaBuilder.BuildStations();
            var playerHudGo = new GameObject("PlayerHud");
            playerHudGo.AddComponent<PlayerHud>();
```
  ห้ามแก้บรรทัดอื่น (โดยเฉพาะ block เสียง, คำสั่งบันทึกฉาก/`RegisterSceneInBuildSettings()`/log เดิม, block `Farm`, `Economy`, `DayNight`)

- [ ] **Step 4: รัน builder (rebuild ฉาก `Coop_Test`)**

ตรวจ `unity status` ว่า Editor ว่าง/ไม่มี instance ซ้อน → เมนู **ChromaDemo > Coop > Rebuild Coop_Test Scene**
Expected: Console แสดง `[ItemCatalogBuilder] Built Assets/Resources/Items` และ `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity` ไม่มี error; เปิดฉาก `Coop_Test` เห็นใน Hierarchy: `Environment`, `Lighting`, `Farm`, `Economy`, `ItemShop` (ลูก `Stations/Station_ManaPotion`, `Station_WaterSprayer`, `Station_StormStaff`, `Station_ManaRootRing`, `Station_BagUpgrade`), `FarmHud`, `EconomyHud`, `PlayerHud`, `NetworkManager` (มี `DayNightBootstrap` + `FarmBootstrap` + `EconomyBootstrap` + `AudioBootstrap`), `ConnectionMenu`, `DayNightHud`, `DayNightBell`, `DayNightAtmosphere`, `AudioManager`, `AudioDirector`; ไม่มี `PlayerInventory`/`PlayerHud` ที่ผูกแล้วในฉาก; ไฟล์วัสดุ `Assets/Materials/Items/*.mat` 5 ไฟล์ถูกสร้าง

- [ ] **Step 5: รัน tests เพื่อยืนยันว่าผ่าน**

Run: `unity test --mode PlayMode -o TestResults/after-task6.xml` (ปิด Editor ของเราก่อนถ้าใช้ CLI batchmode)
Expected: **passed ทั้งหมด 0 failed** — `ItemSceneTests` 2/2 + ทุกเทสต์ของ Task 1–5 (46 methods ใหม่) + เทสต์เดิมทั้งหมดของ Plan 1–4 และ Audio (โดยเฉพาะ `FarmSceneTests`, `EconomySceneTests`, `DayNightSceneTests`, `CoopSceneTests`, `CoopHostPlayModeTests`, `NetworkPlayerTests`, `AudioSceneTests`, `AudioNetTests` ต้องผ่านเหมือนเดิม)

- [ ] **Step 6: ตรวจรับด้วยมือ — 2 อินสแตนซ์ (host Editor + client Windows build)**

1. ตรวจว่า Unity Editor ว่าง → build Windows ใหม่: **File > Build Profiles > Windows > Build** ไปที่ `Builds/Windows/MidnightHarvest.exe` (`Coop_Test` เป็นฉาก index 0 — ต้อง rebuild เพราะ prefab/ฉาก/assets เปลี่ยน)
2. เปิดฉาก `Coop_Test` ใน Editor กด **Play** → คลิก **Host** (พอร์ต 7777) → มุมซ้ายบนเห็นแผง `PlayerPanel`: `Mana: 100/100`, `Stamina: 100/100`, `Weight: 0.0/10.0`, `Hand: (none)`, `Potions: 0`, `No items` (แผงขวาบน Day/Farm/Economy เหมือนเดิม)
3. เดินไปผนังเหนือ (ฝั่งตรงข้ามแปลงนา) เห็นแท่น 5 สีเรียงกัน: น้ำเงิน (`ManaPotion`), ฟ้า (`WaterSprayer`), ม่วง (`StormStaff`), เขียว (`ManaRootRing`), น้ำตาล (`BagUpgrade`)
4. มองแท่นน้ำเงิน → ขึ้น `Mana potion: [E] Buy (10) 0.5 kg (+40 mana)` → กด **E** → `Money: 30`, `Potions: 1`, `Weight: 0.5/10.0`, hint ต่อท้าย `  [G] Drink potion`; มองแท่นม่วง → `Storm Staff (Legendary): [E] Buy (30) 8.0 kg` → กด **E** → `Money: 0`, `Weight: 8.5/10.0`, `Hand: Storm Staff`, hint `Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop  [G] Drink potion`; มองแท่นเดิมอีกครั้ง → `Storm Staff: Already owned`; แท่นฟ้า → `Water Sprayer: Not enough money (need 20)`
5. เก็บข้าวขายให้มีเงิน (ซื้อเมล็ด 20 → หว่าน/รด → DEV: End Night → เก็บ → ขาย) → ตอนนี้ `Weight: 8.5/10.0` (Storm Staff 8 + ยา 1 ขวด 0.5); มองแท่นฟ้า `Water Sprayer` → ขึ้น `Water Sprayer: Too heavy (3.0 kg, carry 11.5/10.0)` กด **E** ไม่มีผล (`Weight` ยัง `8.5/10.0`, Money ไม่ลด) → มองแท่นน้ำตาล ซื้อ `Bag upgrade Lv 0 -> 1` (Money -25) → `Weight: 8.5/15.0` → มองแท่นฟ้า กด **E** สำเร็จ (Money -20) → `Weight: 11.5/15.0`, `Hand: Storm Staff` (ของแรกที่ซื้อคือ index 0 — ของใหม่ยังไม่ถูกเลือก) → กด **Q** วนดู `Hand:` สลับ Water Sprayer → Storm Staff
6. ทดสอบสกิลกับนา: หว่านเมล็ด 2 แปลง (Seeded) → เลือก `Water Sprayer` (กด **Q** จน `Hand: Water Sprayer`) → กด **F** → ทั้ง 2 แปลงเป็น Watered ทันที, Mana ลด 20 (`Mana: 80/100`); ซื้อ/พก `Mana Root Ring` (Mythic 45) → ยืนใกล้แปลงที่ Seeded (≤ 5 ม.) → ทุก 2 วิ แปลงจะถูกทำให้เป็น Watered ช้า ๆ ทีละแปลง และ `Mana` ลด 8 ต่อครั้ง (regen +2.5/s จากกติกา + แหวน); เดินออกห่าง > 5 ม. → มานาเพิ่มขึ้นเรื่อย ๆ; รอถึงเช้าวันถัดไปแปลงรดแล้วสุก → เลือก `Storm Staff` → กด **F** → เก็บทุกแปลงที่สุกทีเดียว (`Rice` เพิ่มตามจำนวน, `Mana` ลด 30); กด F ซ้ำตอนไม่มีแปลงสุก → ไม่มีมานาลด
7. ทดสอบมานา/Stamina: กด **G** ดื่มยา (`Potions` ลด 1, `Mana` +40 ไม่เกิน 100; ตอนมานาเต็มกด G ไม่กินยา); กด **G** ตอน `Potions: 0` → ไม่มีผล; ถือ **Shift+W** วิ่ง → `Stamina` ลดเร็วขึ้นเมื่อแบกของหนัก (พก Storm Staff 8 กก. ≈ 16/วิ vs ไม่พก 10/วิ), ปล่อย Shift แล้วรอ ~1 วิ → Stamina ฟื้น +6/วิ; วิ่งจน Stamina 0 → ความเร็วตกเป็นเดิน (4 m/s) วิ่งไม่ได้; กระโดด (Space) ลด 12 (ไม่พกของ) และกระโดดไม่ได้ตอน Stamina ไม่พอ; กด **T** ทิ้งไอเทมที่เลือก → `Weight` ลดลงและไอเทมหายจาก Hand; กด **Q** วนไอเทมครบ loop
8. เปิด `MidnightHarvest.exe` → Address `127.0.0.1` พอร์ต `7777` → **Join** → client เห็น HUD มุมซ้ายบนของตัวเอง (`Mana: 100/100`, `Stamina: 100/100`, `Weight: 0.0/10.0`, `Hand: (none)`, `Potions: 0`), เห็น Money สต็อกนา/เศรษฐกิจ/Day ตรงกับ host; client เดินไปซื้อของที่แท่น → host เห็น `Money` ลดลง (กองกลางทีม) แต่ HUD กระเป๋า/น้ำหนัก/hand ของ host ไม่เปลี่ยน; client ใช้ Water Sprayer รดน้ำทั้งฟาร์ม → host เห็นแปลงเป็น Watered และ Mana (ของ client ฝั่ง client) ลด; host วิ่ง/กระโดด → client เห็นตัวละคร host เคลื่อนที่เหมือนเดิม (NetworkTransform) ไม่มี error ใน Console
9. ทดสอบ Esc: กด **Esc** ปลดล็อกเมาส์ → prompt ที่แท่นหาย, กด E/F/Q/G/T ไม่มีผล; คลิกซ้ายล็อกเมาส์กลับ → prompt กลับมาและปุ่มทำงานอีกครั้ง
10. late-join: ให้ host ซื้อของ/ใช้น้ำบางส่วน/มี Stamina ไม่เต็ม แล้วให้ client join ใหม่ → client เห็น HUD กระเป๋าของตัวเองเริ่มสะอาด (Mana 100, Stamina 100, Weight 0.0/10.0, Hand (none), Potions 0) และเห็น Money/สต็อก/Day ตรงกับ host; ของในกระเป๋า host ยังอยู่ครบ (Weight/Hand เดิม)
11. ตรวจว่าเสียงยังทำงานเหมือนเดิม (ไม่มี error ใน Console เกี่ยวกับ AudioManager/AudioBootstrap/AudioNet; `AudioSceneTests` ผ่าน)
12. กด **Esc** แล้วคลิก **Leave** ที่ host → `PlayerCanvas` หายทั้งสองฝั่ง (host และ client), ไม่มี `PlayerInventory`/`EconomyManager`/`FarmManager` ค้าง; host คลิก **Host** ใหม่ → เริ่ม `Mana: 100/100`, `Stamina: 100/100`, `Weight: 0.0/10.0`, `Hand: (none)`, `Potions: 0`, `Money: 40`, `Seeds: 0` สะอาด

- [ ] **Step 7: ตรวจว่า Phase1 เดิมไม่เสีย**

Run: เปิดฉาก `Phase1_Test` กด Play 1 ครั้ง (หรือดู `FirstPersonControllerPlayModeTests` ใน Step 5)
Expected: ตัวละคร FPS เดิมเดิน/วิ่ง 6.5/กระโดด ~1.2/มองได้เหมือนเดิม ไม่มี `PlayerHud`/`PlayerInventory`/`ItemInteractor` โผล่ในฉาก

- [ ] **Step 8: บันทึกผลลงในรายงาน (ไม่ต้อง commit — ไม่มี git)**

รายงาน: จำนวน test ที่ผ่าน/ล้มเหลว (คาด 0 failed, เทสต์เดิมทั้งหมด + 46 methods ใหม่), ผลตรวจ 2 อินสแตนซ์ (รวม late-join, Esc, สกิลกับนา, น้ำหนัก/กระเป๋า, มานา/Stamina, เสียง), ไฟล์ที่สร้าง/แก้ และบั๊กที่เจอ/แก้ (ถ้ามี)

---

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §5.3 "rarity Common → Legendary → Mythic" → `ItemRarity` + asset 3 ชิ้นครบทั้ง 3 ระดับ (Task 1, 2); "ทุกชิ้นมีค่าสถานะของตัวเอง + ข้อดี-ข้อเสียต่างกัน" → ฟิลด์ weight/manaCost/radius/interval/manaRegenBonus/price/pros/cons ใน `ItemDefinition` + ตาราง starter items (Task 1, 2); "2 ประเภท: พาสซีฟ (พก/สวมไว้ได้ผลตลอด) / แอ็กทีฟ (ถือขึ้นมือแล้วกดใช้ กินมานา)" → `ItemType`, `_selectedIndex` + `ServerUseSelected` (F) + `WaterNearbyPulse` ทำงานเมื่อพก (Task 3, 5); "คทาพายุ เก็บข้าวทั้งแปลง / ไอเทมพ่นน้ำ / แหวนรากน้ำ รดน้ำรอบตัวช้า ๆ กินมานาเรื่อย ๆ" → 3 starter items + effect ตาม Global Constraints (Task 1, 2, 3); "สกิลใช้กับนาได้" → `ServerUseFarmArea`/pulse ผ่าน `FarmManager.ServerApplyAction` + `Harvested` (Task 3); §5.3.1 "ของพกมีน้ำหนัก ยิ่งขนเยอะ Stamina ยิ่งลดเร็ว (วิ่ง/กระโดดใช้ Stamina)" → `Weight`, `LoadMultiplier`, `DrainSprint`, `SpendJump`, `FirstPersonController` gating (Task 1, 3, 5); "กระเป๋า/ความจุอัปเกรดได้" → `_bagLevel`, `CapacityFor`, `BagUpgrade` offer + `ServerBuy`/prompt (Task 1, 3, 5, 6); §5.4 "มานาฟื้นช้า ๆ เอง + ยามานา (ซื้อ)" → `NextMana`, `ServerTick`, `ManaPotion` offer + `ServerUseManaPotion` (G) + `ServerBuyWithSpecialMoney` สำหรับ Plan 6 + HUD แสดง mana (Task 1, 3, 4, 5, 6); §5.8 "ทำคล่าว ๆ ก่อน/ข้อมูลเป็น ScriptableObject" → `ItemDefinition` assets + builder, greybox stations/HUD primitive (Task 2, 4, 6); §4 ตารางไอเทม/มานา/การแบกของ → ครบใน Global Constraints; "จุดต่อยอดกับ Plan 5" ของ Plans 3–4 (`FarmManager.Harvested/ActorClientId`, `EconomyManager.ServerSpendMoney`/`ServerSpendSpecialMoney`/`InDungeon`/`IsGameOver`) → Task 3; GDD §6 ของเดิม (FPS, Phase1_Test, เทสต์เดิม, Audio ของเพื่อนร่วมทีม) → Task 5 Step 6, Task 6 Step 5/7
- **Step scan:** ทุก task มี failing tests (โค้ดเต็ม) → run fail → implement (signature/พฤติกรรม/ค่าตัวเลข/ข้อความ) → run pass; ส่วน body ที่เป็นอัลกอริทึม (raycast ของ `ItemInteractor`, ลำดับ `ServerTick`, การหาแปลงใกล้สุดของ ring, layout ของ `PlayerHud`, wiring ของ builder) อธิบายเป็นข้อกำหนดชัดเจน ไม่เขียนโค้ด runtime ทั้งไฟล์; ข้าม commit ตามข้อจำกัด "ไม่มี git"
- **Type consistency:** `ItemRarity`/`ItemType`/`ItemEffectKind`/`ShopOfferKind`/`ItemActionResult`/`CarriedItem`/`ShopPrompt`/`ItemDefinition`/`ItemRules` (Task 1) ถูกใช้ชื่อ/ลายเซ็นเดียวกันใน Task 2–6; `ItemDatabase` (`All`, `Count`, `Find`, `FindByIndex`, `IndexOf`, `Reload`) ตรงกันระหว่าง Task 2, 3, 5, 6; `PlayerInventory` properties/methods (`ItemCount`, `SelectedIndex`, `GetItem`, `GetItemId`, `SelectedItem`, `HasItem`, `Weight`, `Capacity`, `BagLevel`, `Mana`, `MaxMana`, `Stamina`, `MaxStamina`, `ManaPotions`, `PassiveManaRegenBonus`, `CanSprint`, `CanJump`, `IsSprinting`, `BoundFarm`, `BoundEconomy`, `ConfigureServer`, `BindFarm`, `BindEconomy`, `ServerTick`, `ServerCycleSelection`, `ServerDropSelected`, `ServerUseSelected`, `ServerUseManaPotion`, `ServerBuy`, `ServerBuyWithSpecialMoney`, `ServerSetSprinting`, `ServerApplyJump`, `RequestCycleSelection`, `RequestDropSelected`, `RequestUseSelected`, `RequestUseManaPotion`, `RequestBuy`, `NotifySprinting`, `NotifyJump`) ตรงกันระหว่าง Task 3, 5, 6; `PlayerHud` (`Bind`, `Unbind`, `SetPrompt`, `BoundInventory`, `PromptText`, `IsPromptVisible`, `FormatMana/FormatStamina/FormatWeight/FormatHand/FormatPotions/FormatHint`, ชื่อ constant) ตรงกันระหว่าง Task 4, 5, 6; ชื่อ UI `PlayerCanvas/PlayerPanel/{ManaText,StaminaText,WeightText,HandText,PotionText,HintText}`, `PlayerCanvas/PlayerPromptPanel/PromptText` ตรงกันใน `PlayerHud`, `PlayerHudTests`, `ItemInteractorTests`, `ItemSceneTests`; `ItemShopView` (`OfferKind`, `ItemId`, `Configure`) ตรงกันระหว่าง Task 5, 6; `ItemAreaBuilder` ชื่อแท่น/ตำแหน่ง/offer ตรงกับ `ItemSceneTests` และคู่มือตรวจรับ; `ItemCatalogBuilder` (`Build`, ids, paths) ตรงกันระหว่าง Task 2 และ Task 6; field serialized `playerCamera`/`interactRange` ของ `ItemInteractor` ตรงกับ `NetworkPlayerPrefabBuilder`; field `offerKind`/`itemId` ตรงกับ `ItemAreaBuilder`/tests; หมายเลขพอร์ตเทสต์ไม่ชนกัน (47912–47916 เทียบกับของเดิม 47791–47906)
- **Review Focus:** ทั้ง 5 ข้อ (+ host restart/late join/Esc/ฉาก+เสียงเดิม) มีเทสต์อยู่ใน task ที่รับผิดชอบตามรายการด้านบนแล้ว (Task 1–6)
- **Proportion:** แผนยาวใกล้เคียง Plan 3/4 เพราะมีเทสต์โค้ดประกอบทุกไฟล์; runtime ใหม่ 8 ไฟล์ (`ItemTypes`, `ItemDefinition`, `ItemRules`, `ItemDatabase`, `PlayerInventory`, `ItemShopView`, `PlayerHud`, `ItemInteractor`), editor ใหม่ 2 ไฟล์ (`ItemCatalogBuilder`, `ItemAreaBuilder`), แก้ runtime เดิม 1 ไฟล์ (`FirstPersonController` เฉพาะ stamina gate), แก้ editor เดิม 2 ไฟล์ (`NetworkPlayerPrefabBuilder`, `CoopTestSceneBuilder` — เฉพาะแทรก block ไอเทม), **ไม่แตะ `Assets/Scripts/Audio/*`, `Assets/Editor/AudioNetPrefabBuilder.cs`, `Assets/Scripts/Farm/*`, `Assets/Scripts/Economy/*`, `Assets/Scripts/Network/*`, `Assets/Scripts/DayNight/*` เลย** และไม่แก้เทสต์เดิม/asmdef/Packages
- **ความเสี่ยงที่ผู้ตรวจควรรู้:** (1) การซิงก์ `NetworkVariable`/`NetworkList` ไป client จริง (กระเป๋า/ช่องมือ/มานา/Stamina/น้ำหนัก + HUD + prompt ร้าน) พิสูจน์ด้วยมือ 2 อินสแตนซ์ (Task 6 Step 6) — PlayMode test ในโปรเซสเดียวทดสอบฝั่ง host ได้เหมือนแนว Plan 1–4 (2) การเคลื่อนที่ยังเป็น owner-authority ตาม Plan 1: client ที่ดัดแปลงไม่รายงาน sprint/jump จะหลีกเลี่ยง drain ได้ในระดับ greybox (server ยังเป็นเจ้าของค่าจริง/ผลของไอเทม; ป้องกัน cheating จริงเป็นงาน Plan 10) (3) `PlayerInventory` อยู่บน NetworkObject ที่ owner เป็น client — เขียน `NetworkVariable` จาก server ได้ตามปกติของ NGO แต่ต้องไม่ตั้ง `NetworkVariableWritePermission.Owner` ที่ใดเลย (4) `ItemDatabase` ใช้ index เรียงตาม `Id` บนเน็ตเวิร์ก — server/client ต้องใช้ build เดียวกัน (asset ชุดเดียวกัน) และห้ามเปลี่ยนชุด asset กลางเกม; Plan 8 ที่เพิ่ม asset ใหม่ต้อง rebuild ทั้งสองฝั่ง (5) การ rebuild `NetworkPlayer.prefab` (Task 5) และ `Coop_Test` (Task 6) ต้องทำหลัง Task 2/5 และต้องคง block เสียงใน `CoopTestSceneBuilder.cs` — `AudioSceneTests` และ `ItemSceneTests.Scene_HasItemWiring_WithoutHost` ช่วยจับถ้าทำหลุด (6) `PlayerStaminaMovementTests` ใช้เวลาจริง/scaled time เล็กน้อยในการกดปุ่มและรอ frame — ใช้ `ServerTick` แบบ deterministic สำหรับตัวเลขหลักและใช้ range/threshold กับส่วนที่เวลาจริงมีผล; ถ้า timing หลุดบนเครื่องช้า ให้เพิ่ม timeout ของ `WaitUntil` เฉพาะจุดไม่เกิน 5 วิ (ไม่แก้ค่าที่ assert) (7) `PlayerHud` มุมซ้ายบนกว้าง 560px (HintText ยาวสุด ~70 ตัวอักษร fontSize 14) — บน 1080p ไม่ทับแผงขวาบน (DayNight/Farm/Economy) (8) ปุ่ม E ถูกฟังพร้อมกันโดย `FarmInteractor`, `EconomyInteractor`, `ItemInteractor` แต่ raycast คนละชนิด collider (FarmPlotView / EconomyStationView / ItemShopView) — ถ้ายืนบังหน้ากันจะไม่ขึ้น prompt (ยอมรับได้สำหรับ greybox)

