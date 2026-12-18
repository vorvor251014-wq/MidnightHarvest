# Economy & Tax (Midnight Harvest — Plan 4) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** เศรษฐกิจทีมแบบ server-authoritative — เงินปกติกองกลาง (ขายข้าวให้พ่อค้า/โรงสี, ซื้อเมล็ดที่ร้านเมล็ด, จ่ายภาษีที่กล่องเก็บภาษี), ภาษีทุก 3 วันยอดโตขึ้น (100 → 220 → 400 → 700 → 1200 → …), จ่ายไม่ครบเป็นหนี้ทบดอกเบี้ย 25% ทุกครั้งที่ถึงรอบ, หนี้เกินเพดาน/ค้างครบ N รอบ = โดนยึดนา เกมโอเวอร์ + host กด R เริ่มรอบใหม่, เงินพิเศษในดันเจี้ยน (กองกลางทีม คงอยู่ข้ามคืน ใช้ได้เฉพาะในดันเจี้ยน — wallet + API ต่อยอด Plan 6), HUD ขั้นต่ำ + interact ปุ่ม E แบบเดียวกับ `FarmInteractor`

**Architecture:** แยก "กติกาเศรษฐกิจ/ภาษี" เป็น C# ล้วน (`EconomyTypes` + `EconomyRules` แบบ static) ที่ทดสอบโดยไม่ต้องรันเน็ตเวิร์ก แล้วห่อด้วย `EconomyManager : NetworkBehaviour` ที่ server/host เป็นเจ้าของสถานะทั้งหมด (`NetworkVariable<int>` เงิน/หนี้/เงินพิเศษ/รอบภาษี/วันครบกำหนด + `NetworkVariable<bool>` จ่ายแล้ว/เกมโอเวอร์/ในดันเจี้ยน + `NetworkVariable<GameOverReason>`) — client ส่งได้แค่เจตนา `RequestInteract(EconomyStationKind)` ผ่าน `RequestInteractServerRpc` (RequireOwnership = false) และอ่านค่าอย่างเดียว `EconomyManager` ผูกกับ `FarmManager` (ใช้ `RiceStock`, `ServerTakeRice`, `ServerAddSeeds` ของ Plan 3) และ `DayNightCycle.PhaseChanged` (settle ภาษีเมื่อ `NewPhase == Day` และ `DayNumber > DueDay`) ส่วน `FarmManager` ถูกต่อยอดเล็กน้อย: เพิ่ม `NetworkVariable<bool> _seized` + `ServerSetSeized`/`ServerResetFarm` และปิด auto-supply บน prefab (`autoSupplySeeds/autoSupplyFertilizer = false`) ให้ซื้อเมล็ดด้วยเงินแทน ฝั่ง client ใช้ `EconomyInteractor` (บน prefab `NetworkPlayer` ทำงานเฉพาะเจ้าของ — raycast 4 ม. หา `EconomyStationView` กด E; และ host กด R เมื่อเกมโอเวอร์เพื่อ restart) + `EconomyHud` (เงิน/หนี้/ภาษีรอบถัดไป+วันกำหนด/เงินพิเศษ, prompt, แผงเกมโอเวอร์) ส่วนฉาก `Coop_Test` ประกอบด้วย `EconomyBootstrap` (บน `NetworkManager` เหมือน `FarmBootstrap`) + `EconomyAreaBuilder` (สถานี greybox 3 จุด: `SeedShop`, `RiceBuyer`, `TaxCollector`)

**Tech Stack:** Unity 6000.3.30f1, URP 17.3.0, C#, Netcode for GameObjects 2.14.0 (`com.unity.netcode.gameobjects`), Unity Transport 2.6.0, Unity Input System 1.20.1, uGUI (legacy `UnityEngine.UI`) 2.0.0, Unity Test Framework 1.6.0 (PlayMode tests) — **ไม่เพิ่ม package ใหม่**

**Spec:** `docs/superpowers/specs/2026-12-14-chromademo-design-v2.md` (GDD ฉบับล่าสุด — §4 ตาราง "ภาษี" [เก็บทุก 3 วัน ยอดโตขึ้น + จ่ายไม่ครบเป็นหนี้ทบดอกเบี้ย] และ "สิทธิ์ในทรัพย์สิน" [ฟาร์มเดียว เงินกองกลาง ภาษีเป้าร่วม], §5 ลูปกลางวัน/ที่บ้าน/ทุก 3 วัน, §5.1 ระบบเศรษฐกิจ [เงินปกติ, เงินพิเศษในดันเจี้ยน, ภาษี], §5.2 ไวป์/เริ่มใหม่, §5.8 ทำคล่าว ๆ ก่อน/แยกข้อมูลไว้ต่อยอด, §7 ตัวเลขที่ผู้ออกแบบตัดสินใจเอง) + "จุดต่อยอดกับ Plan 4" ใน `docs/superpowers/plans/2026-12-15-farming.md`

**ขอบเขตแผนนี้ (Plan 4 เท่านั้น):** เงินปกติกองกลาง (server-authoritative) + ขายข้าวเป็นเงิน (พ่อค้า/โรงสี greybox) + ร้านขายเมล็ด (ซื้อเมล็ดด้วยเงินผ่าน `FarmManager.ServerAddSeeds`) + ภาษีทุก 3 วันยอดเพิ่มตามรอบ (รู้ล่วงหน้าว่าครบกำหนดวันไหน/เท่าไร) + จ่ายภาษี/หนี้ที่กล่องเก็บภาษี + settle อัตโนมัติเมื่อถึงกำหนด (ขาด = หนี้ + ดอกเบี้ย 25% ทุกรอบ) + หนี้เกินเพดาน/ค้าง N รอบ = โดนยึดนา เกมโอเวอร์ + host restart รอบใหม่ + เงินพิเศษกองกลางทีม (คงอยู่ข้ามคืน, ใช้ได้เฉพาะในดันเจี้ยน, API + wallet) + HUD เศรษฐกิจขั้นต่ำ + FPS interact (E) + ปิด auto-supply ของ `FarmManager` + ต่อยอด `FarmManager.ServerTakeRice`/`ServerAddSeeds`/`RiceStock` + sync ผ่าน NGO
**ไม่อยู่ในแผนนี้:** ดันเจี้ยนจริง/ห้อง/บันได/NPC ลึกลับตัวจริง (Plan 6 — แผนนี้แค่ wallet + API), ไอเทม/มานา/น้ำหนัก/Stamina/กระเป๋า (Plan 5), มอน/ต่อสู้/ตาย-ชุบ/ไวป์ในดันเจี้ยน (Plan 7), คราฟต์/สกิล/ปุ๋ยจากมอน (Plan 8), เซฟ/โหลด (Plan 9), HUD/เมนูเต็มรูปแบบ/ปุ่มคลิก UI/โมเดล low-poly จริง/เสียง/เอฟเฟกต์ (Plan 10), ร้านขายของอื่น ๆ ในหมู่บ้าน, กระเป๋าเงินรายผู้เล่น

---

## Global Constraints

- Unity **6000.3.30f1** + URP **17.3.0** เท่านั้น ห้ามเปลี่ยนเป็น HDRP; เป้าหมาย PC Windows 64-bit
- **ห้ามเพิ่ม package** และห้ามแก้ `Packages/manifest.json`; ห้ามแก้ asmdef (`ChromaDemo.Runtime`, `ChromaDemo.PlayModeTests` มี `Unity.Netcode.Runtime`, `Unity.Networking.Transport`, `UnityEngine.UI`, `Unity.InputSystem`, `Unity.InputSystem.TestFramework` อยู่แล้ว)
- Co-op **1–4 ผู้เล่นต่อห้อง**, host = server + client, ต่อตรง IP:port พอร์ตดีฟอลต์ **7777**; ไม่มี dedicated server, ไม่มี Relay/Lobby
- **Server-authoritative (host-authoritative) เด็ดขาด:** สถานะเศรษฐกิจทั้งหมด (`_money`, `_debt`, `_specialMoney`, `_round`, `_dueDay`, `_roundPaid`, `_overdueRounds`, `_inDungeon`, `_gameOver`, `_gameOverReason`) เป็น `NetworkVariable` ที่ write permission = Server; client ส่งได้แค่ `RequestInteract(EconomyStationKind)` ผ่าน `RequestInteractServerRpc` (RequireOwnership = false) และอ่านค่าอย่างเดียว; `ServerRestartRun`/`ServerAdvanceDay`/`ServerSetInDungeon`/`ServerAddMoney`/`ServerSpendMoney`/`ServerAddSpecialMoney`/`ServerSpendSpecialMoney`/`ServerBuySeeds`/`ServerSellRice`/`ServerPayTax` เรียกได้เฉพาะบน server (ไม่ใช่ server → `EconomyActionResult.NotServer` / `false`) — ไม่มี ClientRpc ที่เปลี่ยนสถานะ และไม่มีคีย์ลัดฝั่ง client ให้เพิ่มเงิน/ข้ามวัน/รีสตาร์ต
- **ค่าตัวเลขเศรษฐกิจ/ภาษี (pin ตามแผนนี้ — อยู่ใน `EconomyRules` ที่เดียว):** รอบภาษีทุก **3 วัน** (`TaxPeriodDays = 3`, `InitialRound = 1`, `InitialStartDay = 1`, `InitialDueDay = 3` = วันสุดท้ายของหน้าต่างรอบแรก); ยอดภาษีต่อรอบ (1-based) = **100, 220, 400, 700** แล้วเพิ่มรอบละ **500** (รอบ 5 = 1200, รอบ 6 = 1700, รอบ 7 = 2200, …; รอบ ≤ 0 ถือเป็น 100) (`FirstTaxAmount = 100`, `TaxRound4Amount = 700`, `TaxGrowthAfterRound4 = 500`); ดอกเบี้ยหนี้ **+25% ต่อการ settle หนึ่งครั้ง** (`DebtInterestPercent = 25`) คิดแบบปัดขึ้นเป็นจำนวนเต็มบนหนี้รวมหลังบวกส่วนขาดของรอบนั้น (`ApplyInterest(d) = d <= 0 ? 0 : (d * 125 + 99) / 100`); เพดานหนี้ **1000** (`DebtCeiling = 1000`) — `DebtAfter > DebtCeiling` → เกมโอเวอร์ (`GameOverReason.DebtCeiling`); ค้างไม่จ่ายครบ **3 รอบ** (`MaxOverdueRounds = 3`) — `OverdueRounds >= MaxOverdueRounds` → เกมโอเวอร์ (`GameOverReason.OverdueRounds`) (เช็ค DebtCeiling ก่อน OverdueRounds); เงินเริ่มต้นทีม **40** (`StartingMoney = 40`); ราคาขายข้าว **10 ต่อข้าว 1** (`RiceSellPrice = 10`); เมล็ดUnitละ **5** ขายเป็นชุด **4 เมล็ด = 20** (`SeedUnitPrice = 5`, `SeedBundleSize = 4`, `SeedBundlePrice = 20` = 5 × 4); ระยะ interact **4 ม.** (`EconomyRules.InteractRange = FarmRules.InteractRange`); ปุ่ม interact **E** (`<Keyboard>/e`), ปุ่ม restart ของ host **R** (`<Keyboard>/r`)
- **วันกำหนดภาษี (DueDay) และการ settle:** `DueDay` = เลขวันสุดท้ายของหน้าต่างปัจจุบัน (เริ่ม Day 1 → `DueDay = 3`; รอบถัดไป +3 → 6, 9, …) — **settle เมื่อ `DayNightCycle` ยก `PhaseChanged` ที่ `NewPhase == DayNightPhase.Day` (NightToDay) และ `change.DayNumber > _dueDay`** (ข้ามวันได้หลายรอบ → `while` settle ทีละรอบจนพ้น); วันที่ `DayNumber == DueDay` ยังไม่ settle (ทีมยังมีเวลาจนจบวันนั้น) — การ `BindCycle`/`BindFarm` ครั้งแรกหรือ client join ช้า **ต้องไม่** settle/เปลี่ยนสถานะใด ๆ
- **กติกา settle หนึ่งรอบ (`EconomyRules.SettleRound`):** ถ้ารอบนั้นจ่ายครบแล้ว (`RoundPaid == true`) → `TaxDue = 0`; ไม่งั้น `TaxDue = TaxAmountForRound(round)`; `Paid = min(Money, TaxDue)`; `Shortfall = TaxDue - Paid`; `DebtBefore = Debt`; `RawDebt = DebtBefore + Shortfall`; `DebtAfter = ApplyInterest(RawDebt)`; `Interest = DebtAfter - RawDebt`; `RoundPaidAfter = (Shortfall == 0)`; `OverdueAfter = Overdue + (Shortfall > 0 ? 1 : 0)` — จากนั้น server หัก `Paid` ออกจากเงิน, เขียน `DebtAfter`/`OverdueAfter`, เริ่มรอบถัดไป (`Round + 1`, `DueDay + 3`, `RoundPaid = false`) และถ้า `DebtAfter > DebtCeiling` → เกมโอเวอร์ (`DebtCeiling`), ไม่งั้นถ้า `OverdueAfter >= MaxOverdueRounds` → เกมโอเวอร์ (`OverdueRounds`)
- **จ่ายภาษีเอง (ที่กล่องเก็บภาษี):** จ่ายแบบ all-or-nothing — หนี้สินรวม = `(RoundPaid ? 0 : CurrentTax) + Debt` (`TotalObligation`); ถ้า `Money >= หนี้สินรวม` และหนี้สินรวม > 0 → หักเงินทั้งหมดนั้น, `Debt = 0`, `RoundPaid = true` (`Ok`); ถ้าหนี้สินรวม = 0 → `NothingDue`; ถ้าเงินไม่พอ → `InsufficientFunds` (ไม่หักอะไร)
- **เกมโอเวอร์/โดนยึดนา:** เมื่อเกมโอเวอร์ server ตั้ง `_gameOver = true`, `_gameOverReason`, เรียก `FarmManager.ServerSetSeized(true)` (นา `IsFarmOpen == false`, ทุกคำสั่งนาได้ `FarmClosed`, `ServerStartNewDay` คืน 0 ไม่โต/ไม่เติม) และทุกคำสั่งเศรษฐกิจคืน `GameOver` — **host (server) เท่านั้น** กด **R** ขณะเกมโอเวอร์เพื่อเรียก `ServerRestartRun()`: รีเซ็ตเงิน = `startingMoney`, หนี้ = 0, เงินพิเศษ = 0, รอบ = 1, `RoundPaid = false`, `Overdue = 0`, `InDungeon = false`, `GameOver = false`, `DueDay = baseDay + 2` (โดย `baseDay` = `cycle.DayNumber` ถ้ามี cycle ที่ spawn อยู่ ไม่งั้น `InitialStartDay`) แล้วเรียก `FarmManager.ServerResetFarm()` (แปลงว่างทั้งหมด, สต็อกกลับค่าเริ่มต้นตาม auto-supply, `seized = false`) — `DayNightCycle` ไม่ถูกแตะ (วันยังเดินต่อ; วันครบกำหนดนับใหม่ 3 วันจากวันที่รีสตาร์ต)
- **เงินพิเศษ (ดันเจี้ยน):** กองกลางทีม (`_specialMoney`), **คงอยู่ข้ามคืน/ข้ามการ settle ภาษี**, คนละกระเป๋ากับเงินปกติ — `ServerAddSpecialMoney(amount)` เพิ่มได้เสมอ (ยกเว้นเกมโอเวอร์/ไม่ใช่ server/amount ≤ 0); `ServerSpendSpecialMoney(amount)` ต้องมี `InDungeon == true` (ไม่งั้น `NotInDungeon`) + เงินพอ (ไม่งั้น `InsufficientFunds`); Plan 6 เปิด/ปิดด้วย `ServerSetInDungeon(bool)`
- **ปิด auto-supply ของนา:** `FarmManagerPrefabBuilder` ตั้ง `autoSupplySeeds = false`, `autoSupplyFertilizer = false` — prefab `FarmManager` spawn มา `Seeds: 0 / Fertilizer: 0 / Rice: 0`; เมล็ดซื้อจากร้านเมล็ดด้วยเงินเริ่มต้น 40 (= 2 ชุด = 8 เมล็ด) — `FarmManager.ConfigureServer(..., true, true, ...)` ยังใช้เปิด supply ชั่วคราวได้เหมือนเดิม (เทสต์เดิมของ Plan 3 ใช้วิธีนี้)
- **ห้ามแตะไฟล์ของเพื่อนร่วมทีม (เสียง):** ห้ามแก้/ย้าย/ลบทุกไฟล์ใน `Assets/Scripts/Audio/` และ `Assets/Editor/AudioNetPrefabBuilder.cs`; `Assets/Editor/CoopTestSceneBuilder.cs` มี block เสียง (`AudioManager`, `AudioDirector`, `AudioBootstrap`, `AudioNetPrefabBuilder`) อยู่ก่อน `EditorSceneManager.MarkSceneDirty(scene);` — **ห้ามเขียนทับ/ลบ/สลับบรรทัดเสียง** แผนนี้เพิ่ม block เศรษฐกิจต่อท้าย block เสียงเท่านั้น; หลัง rebuild ฉาก `AudioSceneTests` ต้องผ่านเหมือนเดิม
- **ข้อจำกัดเครื่อง:** RAM 16GB — ก่อน rebuild prefab/ฉาก หรือรันเทสต์ ให้ตรวจก่อนว่า Unity Editor ว่าง (โหมด Play หยุดอยู่, ฉากไม่ dirty/บันทึกแล้ว) และห้ามเปิด Unity instance ซ้อนหรือรัน batchmode ขณะ Editor เปิดโปรเจกต์อยู่; ใช้ Test Runner ใน Editor (Window > General > Test Runner > แท็บ PlayMode > Run All) หรือ MCP `custom_unity` ถ้าเชื่อมต่อได้
- **เครื่องนี้ไม่มี git** — ข้ามขั้น "Commit" ในทุก task; ก่อนเริ่ม Task 1 ให้สำรอง `Assets/`, `Packages/`, `ProjectSettings/` ไปที่ `Backups/2026-12-15-pre-economy/` (root ของโปรเจกต์ นอก `Assets`; ถ้ามีอยู่แล้วให้ข้าม)
- Namespace: runtime = `ChromaDemo`, tests = `ChromaDemo.Tests`, editor builders = `ChromaDemo.EditorTools`; ไฟล์ runtime ใหม่อยู่ใน `Assets/Scripts/Economy/`, editor ใหม่/ที่แก้อยู่ใน `Assets/Editor/`
- **ไฟล์เดิมที่แก้ได้ (เฉพาะที่ระบุ):** runtime: `Assets/Scripts/Farm/FarmManager.cs`, `Assets/Scripts/Farm/FarmRules.cs`, `Assets/Scripts/Farm/FarmInteractor.cs` (เพิ่มบรรทัด seized เท่านั้น — ห้ามแก้ logic อื่น); editor: `Assets/Editor/FarmManagerPrefabBuilder.cs`, `Assets/Editor/NetworkPlayerPrefabBuilder.cs`, `Assets/Editor/CoopTestSceneBuilder.cs`; tests เดิม: `Assets/Tests/PlayMode/FarmHudTests.cs`, `FarmInteractorTests.cs`, `FarmManagerCycleTests.cs`, `FarmSceneTests.cs` (เฉพาะที่ระบุใน Task 2) — **ห้ามแก้ไฟล์ runtime อื่น** (`Assets/Scripts/Network/*`, `Assets/Scripts/DayNight/*`, `Assets/Scripts/Player/*`, `Assets/Scripts/Farm/FarmPlotView.cs`, `FarmBootstrap.cs`, `FarmHud.cs`, `FarmTypes.cs`) และ **ห้ามแก้ไฟล์เทสต์อื่นนอกเหนือจาก 4 ไฟล์ข้างต้น**; ฉาก `Coop_Test.unity` และ prefab ต่าง ๆ สร้างใหม่ผ่าน builder เท่านั้น (ห้ามแก้มือ)
- UI ใช้ legacy uGUI (`Text`) ฟอนต์ `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` ตัวหนังสือสีขาว; HUD ไม่มีปุ่ม/InputField จึงไม่ต้องสร้าง EventSystem เพิ่ม; ใช้ `Time.deltaTime` ตามสไตล์เดิม
- ทุกชื่อคลาส/เมธอด/ค่า/ชื่อ GameObject/ข้อความ ที่ระบุในแผนนี้ให้ใช้ตามแผนตรงตัว (tests ค้นหาด้วยชื่อ/ตรวจค่าตามนั้น)
- หลังจบแผนนี้คาดหวัง **passed ทั้งหมด 0 failed** — เทสต์เดิมทั้งหมดในโปรเจกต์ (รวมเทสต์ Audio ของเพื่อนร่วมทีม; ณ ตรวจรับ Plan 3 ผ่าน 121/121) + **49 test methods ใหม่** (ดูรายการในแต่ละ task); ตัวเลขรวมต้องไม่น้อยกว่าเดิม + 49

## Review Focus

1. **เทรด/จ่ายภาษีตอนเกมโอเวอร์หรือนาถูกยึด** — server ต้องปฏิเสธทุกคำสั่งเศรษฐกิจด้วย `GameOver` และทุกคำสั่งนาด้วย `FarmClosed` โดยไม่เปลี่ยนเงิน/สต็อก/แปลง; prompt ทั้ง `EconomyInteractor` และ `FarmInteractor` ต้องขึ้นข้อความ `"Farm seized - game over"` และกด E ไม่มีผล → `EconomyRulesTests.ResolvePrompt_TaxCollectorMessages_AndGameOver` (Task 1), `FarmSeizeTests.Host_Seized_RejectsFarmActions_AndSkipsNewDay`, `Host_LocalPlayerPrompt_ShowsSeizedMessage` (Task 2), `EconomyManagerTaxTests.Host_GameOver_OnDebtCeiling_SeizesFarmAndBlocksEconomy` (Task 3), `EconomyInteractorTests.GameOver_BlocksInteract_AndHostPressR_RestartsRun` (Task 5)
2. **เงิน/ข้าวต้องไม่รั่วหรือติดลบ (ซื้อเมล็ดตอนเงินไม่พอ / ขายข้าวตอนไม่มีข้าว / ขายซ้ำสองคน)** — เงินไม่พอต้องไม่ได้เมล็ดและไม่หักเงิน, ข้าว 0 ต้องได้ `NoRice` และเงินเท่าเดิม, ขายข้าวต้องหักสต็อกข้าวก่อน/พร้อมเพิ่มเงิน ไม่ให้ข้าวติดลบ, ไม่มี farm → `NoFarm` → `EconomyRulesTests.SellAndBuyChecks_RespectFundsAndGameOver` (Task 1), `EconomyManagerHostTests.Host_BuySeeds_DeductsMoney_AndAddsFarmSeeds`, `Host_SellRice_AddsMoney_AndTakesRice`, `Host_StationErrors_NoRice_NoFarm_AndInvalidStation`, `Host_AddSpendMoney_AndSpecialMoney_RespectRules` (Task 3)
3. **ขอบเขตวันครบกำหนดภาษี** — วันที่ `DayNumber == DueDay` ยังไม่ settle, settle เมื่อNightToDayเข้าสู่วันถัดไป (`DayNumber > DueDay`), ข้ามหลายวัน settle หลายรอบ, `BindCycle` ตอน join/ผูกครั้งแรกต้องไม่ settle อะไร และยอดภาษีต้องโตตามรอบ (100 → 220 → 400 → 700 → 1200) → `EconomyRulesTests.TaxAmountForRound_EscalatesEveryRound`, `SettleRound_FullPayment_ClearsRoundWithoutDebt` (Task 1), `EconomyManagerTaxTests.Host_LateBind_DoesNotSettle_AndDueDayStartsAtDay3`, `Host_NightToDay_BeforeDue_DoesNotSettle_AndDueDaySettlesNextDay`, `Host_FullPayment_SettlesRoundWithoutDebt_AndTaxEscalates` (Task 3), `EconomySceneTests.Host_InCoopScene_TaxSettlesOnDueDay_AndSpecialMoneySurvivesNight` (Task 6)
4. **หนี้/ดอกเบี้ย/เงื่อนไขแพ้ทั้งสองทาง + รีสตาร์ต** — ดอกเบี้ย 25% ปัดขึ้นคิดทุกรอบแม้จ่ายรอบนั้นครบ, ค้างนับเฉพาะรอบที่ขาด (`Shortfall > 0`), เกมโอเวอร์ทั้งกรณี `DebtCeiling` และ `OverdueRounds`, หลัง `ServerRestartRun` เงิน/หนี้/รอบ/วันครบกำหนด/นาถูกคืนสะอาดและรอบภาษีใหม่เริ่มนับ 3 วันจากวันที่รีสตาร์ต → `EconomyRulesTests.ApplyInterest_RoundsUpTwentyFivePercent`, `SettleRound_Shortfall_BecomesDebtWithInterest_AndOverdueCounts`, `SettleRound_DebtCompoundsEveryRound_EvenWhenRoundPaid`, `SettleRound_GameOver_OnDebtCeiling`, `SettleRound_GameOver_OnOverdueRounds` (Task 1), `EconomyManagerTaxTests.Host_Shortfall_CompoundsDebtEveryRound_AndManualPayClearsIt`, `Host_GameOver_OnDebtCeiling_SeizesFarmAndBlocksEconomy`, `Host_GameOver_OnOverdueRounds_ThenRestartRunResetsEverything` (Task 3), `EconomyHudTests.Hud_BoundToEconomy_ShowsAndUpdatesLines_Prompt_GameOver_AndHidesOnUnbind` (Task 4)
5. **เงินพิเศษแยกจากเงินปกติ คงอยู่ข้ามคืน และใช้ได้เฉพาะในดันเจี้ยน** — ข้ามคืน/settle ภาษีไม่แตะ `_specialMoney`, นอกดันเจี้ยน `ServerSpendSpecialMoney` ต้องได้ `NotInDungeon` และไม่หัก, เงินพิเศษไม่ถูกใช้จ่ายแทนเงินปกติ (และกลับกัน), รีสตาร์ตเกมโอเวอร์รีเซ็ตเงินพิเศษเป็น 0 → `EconomyManagerHostTests.Host_AddSpendMoney_AndSpecialMoney_RespectRules` (Task 3), `EconomyManagerTaxTests.Host_SpecialMoney_PersistsAcrossNights_AndWorksWithCycle`, `Host_GameOver_OnOverdueRounds_ThenRestartRunResetsEverything` (Task 3), `EconomySceneTests.Host_InCoopScene_TaxSettlesOnDueDay_AndSpecialMoneySurvivesNight` (Task 6)
- เพิ่มเติม: **host หยุดแล้วเริ่มใหม่ + late join + ฉากต้องไม่เสียของเดิม** — HUD เศรษฐกิจซ่อน, `EconomyManager` หายจากฉาก, host ใหม่เริ่ม `Money: 40 / Debt: 0 / Tax: 100 (due Day 3) / Special: 0`, นาเริ่ม `Seeds: 0 / Fertilizer: 0 / Rice: 0` → `EconomyHudTests` (Task 4), `EconomyManagerHostTests.Host_Shutdown_DespawnsEconomy` (Task 3), `EconomySceneTests.Host_InCoopScene_SpawnsEconomy_ShopFlowWithFarm_AndCleansUpOnLeave` (Task 6); late join + 2 อินสแตนซ์ตรวจมือ (Task 6 Step 6); block เสียงในฉากต้องยังอยู่ → `AudioSceneTests` (เดิม) + `EconomySceneTests.Scene_HasEconomyWiring_WithoutHost` (Task 6)

## จุดต่อยอดกับ Plan 5–10 (ออกแบบไว้ในแผนนี้แล้ว)

- **Plan 5 — ไอเทม/มานา/น้ำหนัก/Stamina/กระเป๋า:**
  - ซื้อไอเทม/ยา/ยามานาด้วยเงินปกติ: `EconomyManager.ServerSpendMoney(int amount)` (server-only; คืน `EconomyActionResult`) + `ServerAddMoney(int)`; ตรวจผลลัพธ์ก่อนมอบของเสมอ
  - กระเป๋าเงินรายผู้เล่นไม่ต้องแก้: เงินยังเป็นกองกลางของทีมเหมือนเดิม
- **Plan 6 — ดันเจี้ยน (NPC ลึกลับ/ทางออกชั้น 1):**
  - ขายของให้ NPC ลึกลับได้เงินพิเศษ: `EconomyManager.ServerAddSpecialMoney(int amount)`
  - NPC ขายของ/ยามานา/อัปเกรดถาวรในดันเจี้ยน: เรียก `ServerSetInDungeon(true)` ตอนเข้าดันเจี้ยน (คืน/DayToNight) แล้ว `ServerSpendSpecialMoney(int amount)`; ตอนกลับบ้าน/Day NightToDay เรียก `ServerSetInDungeon(false)` — เงินพิเศษคงอยู่ข้ามคืนอยู่แล้ว
  - สถานี/Interact ใหม่: เพิ่มค่าใน `EconomyStationKind` + case ใน `EconomyManager.ServerInteract` และ `EconomyRules.ResolvePrompt` (หรือสร้าง interactor ของ Plan 6 เรียก `ServerSpendSpecialMoney` ตรง ๆ)
  - จบวัน: Plan 6 เรียก `DayNightCycle.ServerEndNight()` ตามเดิม — `EconomyManager` ฟัง `PhaseChanged` เดิมและ settle ภาษีเองเมื่อถึงกำหนด
- **Plan 7 — มอน/ต่อสู้/ตาย-ชุบ/ไวป์:** ไวป์/เริ่มเกมใหม่ใช้ `EconomyManager.ServerRestartRun()` (รวมรีเซ็ตนา), event `GameOverStarted` ใช้เป็นจุดเล่นเสียง/แอนิเมชัน; เงื่อนไขตอนจบซ่อนเพิ่มเป็น `GameOverReason` ค่าใหม่ได้
- **Plan 8 — คราฟต์/สกิล:** คราฟต์/ซื้อยาใช้ `ServerSpendMoney`; ปุ๋ยยังใช้ `FarmManager.ServerAddFertilizer`; ร้านขายเมล็ดอาจขายbundles อื่นผ่าน `EconomyRules.SeedBundle*` ที่เดียว
- **Plan 9 — เซฟ/โหลด:** ฟิลด์ที่ต้องเซฟของเศรษฐกิจ = `Money`, `Debt`, `SpecialMoney`, `Round`, `DueDay`, `RoundPaid`, `OverdueRounds`, `InDungeon`, `IsGameOver`, `GameOverReason` (ทั้งหมดเป็น NetworkVariable บน `EconomyManager`) + แปลง/สต็อกของ `FarmManager` (`PlotCount`, `GetPlot(i)`, `SeedStock`, `FertilizerStock`, `RiceStock`, `IsSeized`)
- **Plan 10 — HUD เต็ม/ศิลป์/เสียง:** แทน prompt strings (`EconomyRules.ResolvePrompt`), บรรทัด HUD (`EconomyHud.FormatMoney/FormatDebt/FormatTax/FormatSpecial`), ข้อความเกมโอเวอร์ (`EconomyRules.GameOverMessage`), วัสดุ/ทรงสถานี (`EconomyAreaBuilder`) และ `EconomyStationView`; ค่าคงที่ทุกตัวอยู่ใน `EconomyRules` ที่เดียว; ต่อเสียงจาก event `TaxSettled`/`GameOverStarted`

## แผนถัดไป (Plan 5–10 — คนละเอกสาร จะเขียนตามหลัง Plan 4)

- Plan 5 — ไอเทม/มานา/น้ำหนัก/Stamina/กระเป๋า (ScriptableObject data, พาสซีฟ/แอ็กทีฟ)
- Plan 6 — ดันเจี้ยน (ห้อง modular ชั้น 1–4 สุ่ม, ชั้น 5 ทำมือ, ทางออก/NPC ลึกลับชั้น 1; เรียก `ServerEndNight()` เมื่อผู้เล่นออก/ตายครบทุกคน; ใช้ `ServerSetInDungeon`/`ServerAddSpecialMoney`/`ServerSpendSpecialMoney`)
- Plan 7 — มอน/ต่อสู้/ตาย-ร่าง-ชุบ/ไวป์/เงื่อนไขตอนจบ (ใช้ `ServerRestartRun`)
- Plan 8 — คราฟต์ที่โต๊ะทำงาน + สกิลไอเทมที่ใช้กับนา/ส่งผลถึงเพื่อน
- Plan 9 — เซฟ/โหลด (host เก็บเซฟ) + ความคืบหน้า/ตอนจบซ่อน
- Plan 10 — HUD/เมนูเต็มรูปแบบ/ขัดเกลาโมเดล low-poly/เสียง/เอฟเฟกต์/สมดุล

---

## File Structure (Plan 4)

**สร้างใหม่ — runtime (`Assets/Scripts/Economy/`)**
- `EconomyTypes.cs` — `enum EconomyStationKind { None, SeedShop, RiceBuyer, TaxCollector }`, `enum EconomyActionResult { Ok, NotServer, InvalidStation, InvalidAmount, InsufficientFunds, NoRice, NothingDue, GameOver, NotInDungeon, NoFarm }`, `enum GameOverReason { None, DebtCeiling, OverdueRounds }`, `readonly struct EconomyPrompt`, `readonly struct TaxSettlement`
- `EconomyRules.cs` — กติกาเศรษฐกิจ/ภาษีแบบ static ล้วน: ค่าตัวเลข/ข้อความ, `TaxAmountForRound`, `ApplyInterest`, `SellRiceProceeds`, `CheckSellRice`, `CheckBuySeeds`, `TotalObligation`, `CheckPayTax`, `SettleRound`, `ResolvePrompt`, `FormatMoneyLine/FormatDebtLine/FormatTaxLine/FormatSpecialLine`, `GameOverMessage`
- `EconomyManager.cs` — `NetworkBehaviour` server-authoritative: เงิน/หนี้/เงินพิเศษ/รอบ/วันครบกำหนด/จ่ายแล้ว/ค้าง/ในดันเจี้ยน/เกมโอเวอร์, `RequestInteract`/`RequestInteractServerRpc`, `ServerInteract`, `ServerBuySeeds`, `ServerSellRice`, `ServerPayTax`, `ServerAddMoney`, `ServerSpendMoney`, `ServerAddSpecialMoney`, `ServerSpendSpecialMoney`, `ServerSetInDungeon`, `ServerAdvanceDay`, `ServerRestartRun`, `ConfigureServer`, `BindFarm`, `BindCycle`, events `TaxSettled`/`GameOverStarted`, ผูก `DayNightCycle.PhaseChanged` (settle ภาษีเมื่อ NightToDay และเลย DueDay) + ต่อ `FarmManager` (`IsSeized`, `ServerSetSeized`, `ServerResetFarm`)
- `EconomyStationView.cs` — marker/presenter บน GameObject สถานี (`kind` + `Configure`), เป็น collider เป้า raycast ของ `EconomyInteractor`
- `EconomyHud.cs` — HUD ขั้นต่ำ uGUI: `EconomyPanel` (Money/Debt/Tax/Special, มุมขวาบนใต้ `FarmHud`) + `EconomyPromptPanel/PromptText` (ล่างกลางจอ เหนือ prompt ของ `FarmHud`, ซ่อนเมื่อข้อความว่าง) + `GameOverPanel/GameOverText` (กลางจอ), ซ่อนเมื่อยังไม่ผูก `EconomyManager`
- `EconomyInteractor.cs` — `NetworkBehaviour` บน prefab `NetworkPlayer` (ทำงานเฉพาะ `IsOwner`): raycast จากกล้องระยะ `InteractRange` หา `EconomyStationView`, กด **E** → `EconomyManager.RequestInteract(kind)`, ส่งข้อความ prompt ไป `EconomyHud`; กด **R** (เฉพาะ `IsServer && IsGameOver`) → `EconomyManager.ServerRestartRun()`
- `EconomyBootstrap.cs` — อยู่บน `NetworkManager` ในฉาก `Coop_Test`: spawn prefab `EconomyManager` ตอน `OnServerStarted`, หา `EconomyManager` ฝั่ง client, ผูก/ยกเลิกผูก `EconomyHud`

**สร้างใหม่ — editor (`Assets/Editor/`)**
- `EconomyManagerPrefabBuilder.cs` — สร้าง `Assets/Resources/Network/EconomyManager.prefab` (`NetworkObject` + `EconomyManager`, ค่า default `startingMoney = 40`, `debtCeiling = 1000`, `maxOverdueRounds = 3`)
- `EconomyAreaBuilder.cs` — สร้างวัสดุ `Assets/Materials/Economy/*.mat` (3 วัสดุ) + สถานีฉาก `Economy/Stations/Station_SeedShop|Station_RiceBuyer|Station_TaxCollector` (BoxCollider + `EconomyStationView` + ลูก `Body`) — เรียกจาก `CoopTestSceneBuilder`

**สร้างใหม่ — generated by builders**
- `Assets/Resources/Network/EconomyManager.prefab`
- `Assets/Materials/Economy/M_SeedStall.mat`, `M_RiceBuyer.mat`, `M_TaxCollector.mat`
- `Assets/Resources/Network/FarmManager.prefab` (สร้างใหม่ — auto-supply ปิด)
- `Assets/Resources/Network/NetworkPlayer.prefab` (สร้างใหม่ — ของเดิม + `EconomyInteractor`)
- `Assets/Scenes/Coop_Test.unity` (สร้างใหม่ — เพิ่ม `Economy`, `EconomyHud`, `EconomyBootstrap`, ลงทะเบียน prefab `EconomyManager`; **คง block เสียงเดิมทั้งหมด**)

**แก้ไข**
- `Assets/Scripts/Farm/FarmManager.cs` — เพิ่ม `NetworkVariable<bool> _seized`, `IsSeized`, `ServerSetSeized(bool)`, `ServerResetFarm()`; `IsFarmOpen` นับ seized เป็นปิด; `ServerStartNewDay` ไม่ทำอะไรเมื่อ seized; `OnNetworkSpawn` ตั้ง `_seized = false`
- `Assets/Scripts/Farm/FarmRules.cs` — เพิ่ม `public const string SeizedPromptText = "Farm seized - game over";`
- `Assets/Scripts/Farm/FarmInteractor.cs` — ใน `EvaluatePrompt` ถ้า `_farm.IsSeized` คืน prompt `new FarmPrompt(true, index, FarmAction.None, FarmActionResult.FarmClosed, FarmRules.SeizedPromptText)`
- `Assets/Editor/FarmManagerPrefabBuilder.cs` — `autoSupplySeeds = false`, `autoSupplyFertilizer = false`
- `Assets/Editor/NetworkPlayerPrefabBuilder.cs` — เพิ่ม `EconomyInteractor` บน root + ผูก `playerCamera` (ไม่แตะส่วนอื่น)
- `Assets/Editor/CoopTestSceneBuilder.cs` — เพิ่ม prefab economy/wiring ต่อท้าย block เสียง (ก่อน `MarkSceneDirty`) — ของเดิมทุกบรรทัดรวม block เสียงคงไว้
- `Assets/Tests/PlayMode/FarmHudTests.cs`, `FarmInteractorTests.cs`, `FarmManagerCycleTests.cs`, `FarmSceneTests.cs` — แก้เฉพาะจุดตาม Task 2 Step 4 (รองรับ auto-supply ที่ปิดบน prefab)

**Tests (`Assets/Tests/PlayMode/` — ไฟล์ใหม่ทั้งหมด)**
- Task 1: `EconomyRulesTests.cs` (15 methods)
- Task 2: `FarmSeizeTests.cs` (4 methods)
- Task 3: `EconomyManagerHostTests.cs` (9 methods), `EconomyManagerTaxTests.cs` (7 methods)
- Task 4: `EconomyHudTests.cs` (2 methods)
- Task 5: `EconomyInteractorTests.cs` (9 methods)
- Task 6: `EconomySceneTests.cs` (3 methods)

---

### Task 1: กติกาเศรษฐกิจ/ภาษี — `EconomyTypes` (ข้อมูล) + `EconomyRules` (กติกา/ข้อความ, C# ล้วน)

**Files:**
- Create: `Assets/Scripts/Economy/EconomyTypes.cs`, `Assets/Scripts/Economy/EconomyRules.cs`
- Test: `Assets/Tests/PlayMode/EconomyRulesTests.cs`

**Interfaces:**
- Consumes: `FarmRules.InteractRange` (Plan 3, มีอยู่แล้ว)
- Produces:
  - `ChromaDemo.EconomyStationKind : byte` — `None = 0`, `SeedShop = 1`, `RiceBuyer = 2`, `TaxCollector = 3`
  - `ChromaDemo.EconomyActionResult` — `Ok = 0`, `NotServer = 1`, `InvalidStation = 2`, `InvalidAmount = 3`, `InsufficientFunds = 4`, `NoRice = 5`, `NothingDue = 6`, `GameOver = 7`, `NotInDungeon = 8`, `NoFarm = 9`
  - `ChromaDemo.GameOverReason : byte` — `None = 0`, `DebtCeiling = 1`, `OverdueRounds = 2`
  - `ChromaDemo.EconomyPrompt` (`readonly struct`): `public static readonly EconomyPrompt None` (`hasTarget:false, station:None, status:Ok, text:""`) · `public readonly bool HasTarget; public readonly EconomyStationKind Station; public readonly EconomyActionResult Status; public readonly string Text;` · `public bool IsActionable => HasTarget && Status == EconomyActionResult.Ok;` · ctor `EconomyPrompt(bool hasTarget, EconomyStationKind station, EconomyActionResult status, string text)`
  - `ChromaDemo.TaxSettlement` (`readonly struct`): `public readonly int Round; public readonly int TaxDue; public readonly int Paid; public readonly int Shortfall; public readonly int Interest; public readonly int DebtBefore; public readonly int DebtAfter; public readonly bool RoundPaid; public readonly int OverdueRounds; public readonly bool GameOver; public readonly GameOverReason Reason;` · ctor ตามลำดับนี้
  - `ChromaDemo.EconomyRules` (`public static class`):
    - `public const int TaxPeriodDays = 3;` · `public const int InitialRound = 1;` · `public const int InitialStartDay = 1;` · `public const int InitialDueDay = InitialStartDay + TaxPeriodDays - 1;` (= 3) · `public const int FirstTaxAmount = 100;` · `public const int TaxRound4Amount = 700;` · `public const int TaxGrowthAfterRound4 = 500;` · `public const int DebtInterestPercent = 25;` · `public const int DebtCeiling = 1000;` · `public const int MaxOverdueRounds = 3;` · `public const int StartingMoney = 40;` · `public const int RiceSellPrice = 10;` · `public const int SeedUnitPrice = 5;` · `public const int SeedBundleSize = 4;` · `public const int SeedBundlePrice = 20;` · `public const float InteractRange = FarmRules.InteractRange;` · `public const string SeizedPromptText = "Farm seized - game over";`
    - `public static int TaxAmountForRound(int round)` — round ≤ 1 → 100; 2 → 220; 3 → 400; 4 → 700; round ≥ 5 → `700 + (round - 4) * 500` (1200, 1700, 2200, …)
    - `public static int ApplyInterest(int debt)` — `debt <= 0 ? 0 : (debt * (100 + DebtInterestPercent) + 99) / 100` (ปัดขึ้นเป็นจำนวนเต็ม; 100 → 125, 60 → 75, 345 → 432, 220 → 275, 1 → 2)
    - `public static int SellRiceProceeds(int rice)` — `rice <= 0 ? 0 : rice * RiceSellPrice`
    - `public static EconomyActionResult CheckSellRice(int riceStock, bool gameOver)` — gameOver → `GameOver`; `riceStock <= 0` → `NoRice`; ไม่งั้น `Ok`
    - `public static EconomyActionResult CheckBuySeeds(int money, bool gameOver)` — gameOver → `GameOver`; `money < SeedBundlePrice` → `InsufficientFunds`; ไม่งั้น `Ok`
    - `public static int TotalObligation(int roundTax, bool roundPaid, int debt)` — `(roundPaid ? 0 : Math.Max(0, roundTax)) + Math.Max(0, debt)`
    - `public static EconomyActionResult CheckPayTax(int money, int roundTax, bool roundPaid, int debt, bool gameOver)` — gameOver → `GameOver`; obligation = `TotalObligation(...)`; obligation ≤ 0 → `NothingDue`; `money < obligation` → `InsufficientFunds`; ไม่งั้น `Ok`
    - `public static TaxSettlement SettleRound(int round, bool roundPaid, int money, int debt, int overdueRounds, int debtCeiling = DebtCeiling, int maxOverdueRounds = MaxOverdueRounds)` — ตามกติกาใน Global Constraints: `taxDue = roundPaid ? 0 : TaxAmountForRound(round)`; `paid = Math.Min(Math.Max(0, money), taxDue)`; `shortfall = taxDue - paid`; `debtBefore = Math.Max(0, debt)`; `rawDebt = debtBefore + shortfall`; `debtAfter = ApplyInterest(rawDebt)`; `interest = debtAfter - rawDebt`; `fullyPaid = shortfall == 0`; `overdue = Math.Max(0, overdueRounds) + (fullyPaid ? 0 : 1)`; reason: `debtAfter > debtCeiling` → `DebtCeiling`, ไม่งั้น `overdue >= maxOverdueRounds` → `OverdueRounds`, ไม่งั้น `None`; คืน `TaxSettlement(round, taxDue, paid, shortfall, interest, debtBefore, debtAfter, fullyPaid, overdue, reason != None, reason)`
    - `public static EconomyPrompt ResolvePrompt(EconomyStationKind station, int money, int riceStock, int roundTax, bool roundPaid, int debt, bool gameOver)` — station ไม่ใช่ 3 สถานีที่รู้จัก → `EconomyPrompt.None`; `gameOver` → `EconomyPrompt(true, station, GameOver, SeizedPromptText)`; ไม่งั้น:
      - `SeedShop`: Ok → `"Seed stall: [E] Buy 4 seeds (20)"` (`SeedBundleSize`, `SeedBundlePrice`); เงินไม่พอ → status `InsufficientFunds`, `"Seed stall: Not enough money (need 20)"`
      - `RiceBuyer`: Ok → `"Rice buyer: [E] Sell {rice} rice (+{proceeds})"` (เช่น `"Rice buyer: [E] Sell 6 rice (+60)"`); ไม่มีข้าว → status `NoRice`, `"Rice buyer: No rice to sell"`
      - `TaxCollector`: obligation = `TotalObligation(roundTax, roundPaid, debt)`; `NothingDue` → `"Tax collector: Nothing due"`; `InsufficientFunds` → `"Tax collector: Not enough money (need {obligation})"`; Ok → `"Tax collector: [E] Pay {obligation}"`
      - ใช้ `string.Format(CultureInfo.InvariantCulture, ...)` ทุกข้อความที่มีตัวเลข
    - `public static string FormatMoneyLine(int money)` → `"Money: {0}"` · `public static string FormatDebtLine(int debt)` → `"Debt: {0}"` · `public static string FormatSpecialLine(int special)` → `"Special: {0}"` · `public static string FormatTaxLine(int roundTax, bool roundPaid, int dueDay)` → `roundPaid ? "Tax: Paid (due Day {dueDay})" : "Tax: {roundTax} (due Day {dueDay})"`
    - `public static string GameOverMessage(GameOverReason reason)` — `None` → `""`; `DebtCeiling` → `"GAME OVER - Farm seized (debt limit reached)\nHost press [R] to restart"`; `OverdueRounds` → `"GAME OVER - Farm seized (tax overdue)\nHost press [R] to restart"`; ค่าอื่น → `""`

- [ ] **Step 1: สำรองโฟลเดอร์ก่อนแก้ (ไม่มี git)**

คัดลอก `Assets/`, `Packages/`, `ProjectSettings/` ไปไว้ที่ `Backups/2026-12-15-pre-economy/` (root ของโปรเจกต์ นอก `Assets`) — ถ้ามีโฟลเดอร์นี้แล้วให้ข้าม

- [ ] **Step 2: เขียน failing test `Assets/Tests/PlayMode/EconomyRulesTests.cs`**

```csharp
using NUnit.Framework;

namespace ChromaDemo.Tests
{
    public class EconomyRulesTests
    {
        [Test]
        public void Defaults_MatchDesignNumbers()
        {
            Assert.AreEqual(3, EconomyRules.TaxPeriodDays);
            Assert.AreEqual(1, EconomyRules.InitialRound);
            Assert.AreEqual(1, EconomyRules.InitialStartDay);
            Assert.AreEqual(3, EconomyRules.InitialDueDay);
            Assert.AreEqual(100, EconomyRules.FirstTaxAmount);
            Assert.AreEqual(700, EconomyRules.TaxRound4Amount);
            Assert.AreEqual(500, EconomyRules.TaxGrowthAfterRound4);
            Assert.AreEqual(25, EconomyRules.DebtInterestPercent);
            Assert.AreEqual(1000, EconomyRules.DebtCeiling);
            Assert.AreEqual(3, EconomyRules.MaxOverdueRounds);
            Assert.AreEqual(40, EconomyRules.StartingMoney);
            Assert.AreEqual(10, EconomyRules.RiceSellPrice);
            Assert.AreEqual(5, EconomyRules.SeedUnitPrice);
            Assert.AreEqual(4, EconomyRules.SeedBundleSize);
            Assert.AreEqual(20, EconomyRules.SeedBundlePrice);
            Assert.AreEqual(EconomyRules.SeedUnitPrice * EconomyRules.SeedBundleSize, EconomyRules.SeedBundlePrice);
            Assert.AreEqual(FarmRules.InteractRange, EconomyRules.InteractRange, 0.0001f);
            Assert.AreEqual("Farm seized - game over", EconomyRules.SeizedPromptText);
        }

        [Test]
        public void TaxAmountForRound_EscalatesEveryRound()
        {
            Assert.AreEqual(100, EconomyRules.TaxAmountForRound(0));
            Assert.AreEqual(100, EconomyRules.TaxAmountForRound(1));
            Assert.AreEqual(220, EconomyRules.TaxAmountForRound(2));
            Assert.AreEqual(400, EconomyRules.TaxAmountForRound(3));
            Assert.AreEqual(700, EconomyRules.TaxAmountForRound(4));
            Assert.AreEqual(1200, EconomyRules.TaxAmountForRound(5));
            Assert.AreEqual(1700, EconomyRules.TaxAmountForRound(6));
            Assert.AreEqual(2200, EconomyRules.TaxAmountForRound(7));
        }

        [Test]
        public void ApplyInterest_RoundsUpTwentyFivePercent()
        {
            Assert.AreEqual(0, EconomyRules.ApplyInterest(0));
            Assert.AreEqual(0, EconomyRules.ApplyInterest(-5));
            Assert.AreEqual(125, EconomyRules.ApplyInterest(100));
            Assert.AreEqual(75, EconomyRules.ApplyInterest(60));
            Assert.AreEqual(2, EconomyRules.ApplyInterest(1));
            Assert.AreEqual(432, EconomyRules.ApplyInterest(345));
            Assert.AreEqual(275, EconomyRules.ApplyInterest(220));
            Assert.AreEqual(962, EconomyRules.ApplyInterest(769));
        }

        [Test]
        public void SellAndBuyChecks_RespectFundsAndGameOver()
        {
            Assert.AreEqual(EconomyActionResult.NoRice, EconomyRules.CheckSellRice(0, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckSellRice(1, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckSellRice(5, true));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, EconomyRules.CheckBuySeeds(19, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckBuySeeds(20, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckBuySeeds(100, true));
            Assert.AreEqual(0, EconomyRules.SellRiceProceeds(0));
            Assert.AreEqual(0, EconomyRules.SellRiceProceeds(-3));
            Assert.AreEqual(60, EconomyRules.SellRiceProceeds(6));
        }

        [Test]
        public void TotalObligation_And_CheckPayTax()
        {
            Assert.AreEqual(0, EconomyRules.TotalObligation(100, true, 0));
            Assert.AreEqual(100, EconomyRules.TotalObligation(100, false, 0));
            Assert.AreEqual(225, EconomyRules.TotalObligation(100, false, 125));
            Assert.AreEqual(125, EconomyRules.TotalObligation(100, true, 125));
            Assert.AreEqual(EconomyActionResult.NothingDue, EconomyRules.CheckPayTax(50, 100, true, 0, false));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, EconomyRules.CheckPayTax(224, 100, false, 125, false));
            Assert.AreEqual(EconomyActionResult.Ok, EconomyRules.CheckPayTax(225, 100, false, 125, false));
            Assert.AreEqual(EconomyActionResult.GameOver, EconomyRules.CheckPayTax(500, 100, false, 125, true));
        }

        [Test]
        public void SettleRound_FullPayment_ClearsRoundWithoutDebt()
        {
            TaxSettlement s = EconomyRules.SettleRound(1, false, 250, 0, 0);
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(100, s.TaxDue);
            Assert.AreEqual(100, s.Paid);
            Assert.AreEqual(0, s.Shortfall);
            Assert.AreEqual(0, s.Interest);
            Assert.AreEqual(0, s.DebtBefore);
            Assert.AreEqual(0, s.DebtAfter);
            Assert.IsTrue(s.RoundPaid);
            Assert.AreEqual(0, s.OverdueRounds);
            Assert.IsFalse(s.GameOver);
            Assert.AreEqual(GameOverReason.None, s.Reason);

            TaxSettlement prepaid = EconomyRules.SettleRound(2, true, 50, 0, 0);
            Assert.AreEqual(220, EconomyRules.TaxAmountForRound(2));
            Assert.AreEqual(0, prepaid.TaxDue);
            Assert.AreEqual(0, prepaid.Paid);
            Assert.AreEqual(0, prepaid.Shortfall);
            Assert.IsTrue(prepaid.RoundPaid);
            Assert.AreEqual(0, prepaid.OverdueRounds);
            Assert.IsFalse(prepaid.GameOver);
        }

        [Test]
        public void SettleRound_Shortfall_BecomesDebtWithInterest_AndOverdueCounts()
        {
            TaxSettlement s = EconomyRules.SettleRound(1, false, 40, 0, 0);
            Assert.AreEqual(100, s.TaxDue);
            Assert.AreEqual(40, s.Paid);
            Assert.AreEqual(60, s.Shortfall);
            Assert.AreEqual(0, s.DebtBefore);
            Assert.AreEqual(75, s.DebtAfter);
            Assert.AreEqual(15, s.Interest);
            Assert.IsFalse(s.RoundPaid);
            Assert.AreEqual(1, s.OverdueRounds);
            Assert.IsFalse(s.GameOver);
            Assert.AreEqual(GameOverReason.None, s.Reason);
        }

        [Test]
        public void SettleRound_DebtCompoundsEveryRound_EvenWhenRoundPaid()
        {
            TaxSettlement first = EconomyRules.SettleRound(1, false, 40, 0, 0);
            Assert.AreEqual(75, first.DebtAfter);

            TaxSettlement second = EconomyRules.SettleRound(2, false, 0, first.DebtAfter, first.OverdueRounds);
            Assert.AreEqual(220, second.TaxDue);
            Assert.AreEqual(0, second.Paid);
            Assert.AreEqual(220, second.Shortfall);
            Assert.AreEqual(75, second.DebtBefore);
            Assert.AreEqual(369, second.DebtAfter);
            Assert.AreEqual(74, second.Interest);
            Assert.AreEqual(2, second.OverdueRounds);
            Assert.IsFalse(second.GameOver);

            TaxSettlement paidRoundWithDebt = EconomyRules.SettleRound(2, true, 500, 125, 1);
            Assert.AreEqual(0, paidRoundWithDebt.TaxDue);
            Assert.AreEqual(0, paidRoundWithDebt.Shortfall);
            Assert.AreEqual(125, paidRoundWithDebt.DebtBefore);
            Assert.AreEqual(157, paidRoundWithDebt.DebtAfter);
            Assert.AreEqual(32, paidRoundWithDebt.Interest);
            Assert.IsTrue(paidRoundWithDebt.RoundPaid);
            Assert.AreEqual(1, paidRoundWithDebt.OverdueRounds, "A prepaid round does not add an overdue count.");
            Assert.IsFalse(paidRoundWithDebt.GameOver);
        }

        [Test]
        public void SettleRound_GameOver_OnDebtCeiling()
        {
            TaxSettlement r1 = EconomyRules.SettleRound(1, false, 0, 0, 0);
            Assert.AreEqual(125, r1.DebtAfter);
            Assert.AreEqual(1, r1.OverdueRounds);
            Assert.IsFalse(r1.GameOver);

            TaxSettlement r2 = EconomyRules.SettleRound(2, false, 0, r1.DebtAfter, r1.OverdueRounds);
            Assert.AreEqual(432, r2.DebtAfter);
            Assert.AreEqual(2, r2.OverdueRounds);
            Assert.IsFalse(r2.GameOver);

            TaxSettlement r3 = EconomyRules.SettleRound(3, false, 0, r2.DebtAfter, r2.OverdueRounds);
            Assert.AreEqual(400, r3.TaxDue);
            Assert.AreEqual(1040, r3.DebtAfter);
            Assert.AreEqual(3, r3.OverdueRounds);
            Assert.IsTrue(r3.GameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, r3.Reason, "Debt ceiling is checked before the overdue count.");
        }

        [Test]
        public void SettleRound_GameOver_OnOverdueRounds()
        {
            TaxSettlement r1 = EconomyRules.SettleRound(1, false, 40, 0, 0, 100000, 2);
            Assert.IsFalse(r1.GameOver);
            Assert.AreEqual(1, r1.OverdueRounds);

            TaxSettlement r2 = EconomyRules.SettleRound(2, false, 0, r1.DebtAfter, r1.OverdueRounds, 100000, 2);
            Assert.AreEqual(369, r2.DebtAfter);
            Assert.AreEqual(2, r2.OverdueRounds);
            Assert.IsTrue(r2.GameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, r2.Reason);

            TaxSettlement underCeilingDefaultOverdue = EconomyRules.SettleRound(3, false, 0, 369, 2);
            Assert.AreEqual(962, underCeilingDefaultOverdue.DebtAfter);
            Assert.IsTrue(underCeilingDefaultOverdue.GameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, underCeilingDefaultOverdue.Reason);
        }

        [Test]
        public void ResolvePrompt_SeedShopMessages()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 40, 0, 100, false, 0, false);
            Assert.IsTrue(ok.HasTarget);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(EconomyStationKind.SeedShop, ok.Station);
            Assert.AreEqual(EconomyActionResult.Ok, ok.Status);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", ok.Text);

            EconomyPrompt broke = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 19, 0, 100, false, 0, false);
            Assert.IsTrue(broke.HasTarget);
            Assert.IsFalse(broke.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, broke.Status);
            Assert.AreEqual("Seed stall: Not enough money (need 20)", broke.Text);
        }

        [Test]
        public void ResolvePrompt_RiceBuyerMessages()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 0, 6, 100, false, 0, false);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual(EconomyStationKind.RiceBuyer, ok.Station);
            Assert.AreEqual(EconomyActionResult.Ok, ok.Status);
            Assert.AreEqual("Rice buyer: [E] Sell 6 rice (+60)", ok.Text);

            EconomyPrompt empty = EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 100, 0, 100, false, 0, false);
            Assert.IsTrue(empty.HasTarget);
            Assert.IsFalse(empty.IsActionable);
            Assert.AreEqual(EconomyActionResult.NoRice, empty.Status);
            Assert.AreEqual("Rice buyer: No rice to sell", empty.Text);
        }

        [Test]
        public void ResolvePrompt_TaxCollectorMessages_AndGameOver()
        {
            EconomyPrompt ok = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 225, 0, 100, false, 125, false);
            Assert.IsTrue(ok.IsActionable);
            Assert.AreEqual("Tax collector: [E] Pay 225", ok.Text);

            EconomyPrompt paid = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 10, 0, 100, true, 0, false);
            Assert.IsTrue(paid.HasTarget);
            Assert.IsFalse(paid.IsActionable);
            Assert.AreEqual(EconomyActionResult.NothingDue, paid.Status);
            Assert.AreEqual("Tax collector: Nothing due", paid.Text);

            EconomyPrompt broke = EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 224, 0, 100, false, 125, false);
            Assert.IsFalse(broke.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, broke.Status);
            Assert.AreEqual("Tax collector: Not enough money (need 225)", broke.Text);

            EconomyPrompt over = EconomyRules.ResolvePrompt(EconomyStationKind.SeedShop, 500, 6, 100, false, 0, true);
            Assert.IsTrue(over.HasTarget);
            Assert.IsFalse(over.IsActionable);
            Assert.AreEqual(EconomyActionResult.GameOver, over.Status);
            Assert.AreEqual("Farm seized - game over", over.Text);
            Assert.AreEqual("Farm seized - game over", EconomyRules.ResolvePrompt(EconomyStationKind.RiceBuyer, 500, 6, 100, false, 0, true).Text);
            Assert.AreEqual("Farm seized - game over", EconomyRules.ResolvePrompt(EconomyStationKind.TaxCollector, 500, 6, 100, false, 0, true).Text);
        }

        [Test]
        public void FormatLines_AndGameOverMessages()
        {
            Assert.AreEqual("Money: 40", EconomyRules.FormatMoneyLine(40));
            Assert.AreEqual("Debt: 75", EconomyRules.FormatDebtLine(75));
            Assert.AreEqual("Special: 12", EconomyRules.FormatSpecialLine(12));
            Assert.AreEqual("Tax: 100 (due Day 3)", EconomyRules.FormatTaxLine(100, false, 3));
            Assert.AreEqual("Tax: Paid (due Day 3)", EconomyRules.FormatTaxLine(100, true, 3));
            Assert.AreEqual("", EconomyRules.GameOverMessage(GameOverReason.None));
            Assert.AreEqual("GAME OVER - Farm seized (debt limit reached)\nHost press [R] to restart", EconomyRules.GameOverMessage(GameOverReason.DebtCeiling));
            Assert.AreEqual("GAME OVER - Farm seized (tax overdue)\nHost press [R] to restart", EconomyRules.GameOverMessage(GameOverReason.OverdueRounds));
            Assert.AreEqual("", EconomyRules.GameOverMessage((GameOverReason)99));
        }

        [Test]
        public void PromptNone_AndUnknownStation_ReturnNone()
        {
            Assert.IsFalse(EconomyPrompt.None.HasTarget);
            Assert.IsFalse(EconomyPrompt.None.IsActionable);
            Assert.AreEqual(EconomyStationKind.None, EconomyPrompt.None.Station);
            Assert.AreEqual("", EconomyPrompt.None.Text);
            Assert.IsFalse(EconomyRules.ResolvePrompt(EconomyStationKind.None, 40, 4, 100, false, 0, false).HasTarget);
            Assert.IsFalse(EconomyRules.ResolvePrompt((EconomyStationKind)99, 40, 4, 100, false, 0, false).HasTarget);
        }
    }
}
```

- [ ] **Step 3: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'EconomyRules' / 'EconomyStationKind' / 'EconomyPrompt' / 'TaxSettlement' / 'EconomyActionResult' / 'GameOverReason' could not be found`

- [ ] **Step 4: เขียน `Assets/Scripts/Economy/EconomyTypes.cs` และ `Assets/Scripts/Economy/EconomyRules.cs`**

`EconomyTypes.cs` — `namespace ChromaDemo`, ประกาศ enum/struct ตาม Interfaces (`EconomyPrompt` และ `TaxSettlement` เป็น `readonly struct` พร้อม ctor สาธารณะ; ไม่ต้องใช้ `Unity.Netcode` — enum ทั้งสามเป็น unmanaged ใช้กับ `NetworkVariable<T>`/ServerRpc ได้เลย) — คอมเมนต์หัวไฟล์สั้น ๆ ตามสไตล์เดิม

`EconomyRules.cs` — `namespace ChromaDemo`, `using System;` + `using System.Globalization;`, `public static class EconomyRules` ทำตาม Interfaces ทุกตัว (ตารางภาษีต้นรอบเก็บเป็น `private static readonly int[] EarlyTaxes = { FirstTaxAmount, 220, 400, TaxRound4Amount };` — `TaxAmountForRound` ใช้ตารางนี้แล้วต่อด้วย `TaxRound4Amount + (round - EarlyTaxes.Length) * TaxGrowthAfterRound4`); คอมเมนต์ mark ว่าค่าตัวเลขทั้งหมดของเศรษฐกิจ/ภาษีอยู่ที่นี่ที่เดียว (Plan 10 ปรับสมดุลได้); `ResolvePrompt` ตรวจ station ที่รู้จักก่อนแล้วจึงเช็ค `gameOver` ตามลำดับใน Interfaces

- [ ] **Step 5: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `EconomyRulesTests` 15 methods + เทสต์เดิมทั้งหมด (0 failed)

---

### Task 2: ต่อยอด `FarmManager` (ยึดนา/รีเซ็ตนา) + ปิด auto-supply บน prefab + prompt seized ใน `FarmInteractor` + แก้เทสต์เดิมที่พึ่ง supply

**Files:**
- Modify: `Assets/Scripts/Farm/FarmManager.cs`, `Assets/Scripts/Farm/FarmRules.cs`, `Assets/Scripts/Farm/FarmInteractor.cs`
- Modify: `Assets/Editor/FarmManagerPrefabBuilder.cs`
- Generated by builder: `Assets/Resources/Network/FarmManager.prefab` (สร้างใหม่)
- Modify (เทสต์เดิม เฉพาะจุดที่ระบุใน Step 4): `Assets/Tests/PlayMode/FarmHudTests.cs`, `FarmInteractorTests.cs`, `FarmManagerCycleTests.cs`, `FarmSceneTests.cs`
- Test: `Assets/Tests/PlayMode/FarmSeizeTests.cs`

**Interfaces:**
- Consumes: `FarmManager` (Plan 3 — ของเดิมทั้งหมด), `FarmRules` (Plan 3), `FarmInteractor` (Plan 3), `FarmManagerPrefabBuilder` (Plan 3)
- Produces:
  - `ChromaDemo.FarmRules.SeizedPromptText` — `public const string SeizedPromptText = "Farm seized - game over";`
  - `ChromaDemo.FarmManager` (เพิ่ม/แก้):
    - `private readonly NetworkVariable<bool> _seized = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);`
    - `public bool IsSeized => _seized.Value;`
    - `public bool IsFarmOpen => !_seized.Value && (_cycle == null || !_cycle.IsSpawned || _cycle.CurrentPhase == DayNightPhase.Day);` (แทน property เดิม — เมื่อ seized ถือว่าปิด)
    - `public bool ServerSetSeized(bool seized)` — `if (!IsSpawned || !IsServer) return false; _seized.Value = seized; return true;`
    - `public bool ServerResetFarm()` — `if (!IsSpawned || !IsServer) return false;` วนทุกแปลง `i = 0 .. _plots.Count - 1`: ถ้า `_plots[i]` ไม่เท่ากับ `FarmPlotState.Empty` → `_plots[i] = FarmPlotState.Empty;` และยิง `PlotChanged?.Invoke(new FarmPlotChange(i, FarmAction.None, current, FarmPlotState.Empty, FarmPlotChange.EnvironmentActor));`; แล้วตั้ง `_seedStock.Value = autoSupplySeeds ? Mathf.Max(0, dailySeedSupply) : 0;` `_fertilizerStock.Value = autoSupplyFertilizer ? Mathf.Max(0, dailySupply) : 0;` `_riceStock.Value = 0;` `_seized.Value = false; return true;`
    - `ServerStartNewDay()`: เพิ่มบรรทัดแรกหลัง guard `if (!IsSpawned || !IsServer)` — `if (_seized.Value) return 0;` (ไม่โต/ไม่เติม)
    - `OnNetworkSpawn()` (ฝั่ง server): เพิ่ม `_seized.Value = false;` หลังตั้ง `_riceStock.Value = 0;`
  - `ChromaDemo.FarmInteractor.EvaluatePrompt()`: หลัง `int index = view.PlotIndex;` เปลี่ยนการคำนวณ prompt เป็น: ถ้า `_farm.IsSeized` → `new FarmPrompt(true, index, FarmAction.None, FarmActionResult.FarmClosed, FarmRules.SeizedPromptText)`; ไม่งั้นใช้ `FarmRules.ResolvePrompt(_farm.GetPlot(index), index, _farm.IsFarmOpen, _farm.SeedStock, _farm.FertilizerStock)` เหมือนเดิม (ไม่แตะส่วนอื่นของเมธอด)
  - `ChromaDemo.EditorTools.FarmManagerPrefabBuilder.Build()`: `autoSupplySeeds.boolValue = false; autoSupplyFertilizer.boolValue = false;` (field `dailySeedSupply`/`dailyFertilizerSupply` ยังตั้งค่าเดิม)
  - prefab `Assets/Resources/Network/FarmManager.prefab` — spawn แล้ว `SeedStock = 0`, `FertilizerStock = 0`, `RiceStock = 0`, `IsSeized = false`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/FarmSeizeTests.cs`**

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
    public class FarmSeizeTests
    {
        private const ushort TestPort = 47901;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _plotGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private FarmManager _farm;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _plotGo = new GameObject("TestPlot");
            _plotGo.transform.position = Vector3.zero;
            BoxCollider plotCollider = _plotGo.AddComponent<BoxCollider>();
            plotCollider.center = new Vector3(0f, 0.8f, 0f);
            plotCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            FarmPlotView plotView = _plotGo.AddComponent<FarmPlotView>();
            plotView.Configure(0, null, null, null, null, null, null, null, null);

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
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            NetworkPlayer player = null;
            FarmInteractor interactor = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((player == null || interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (player != null) interactor = player.GetComponent<FarmInteractor>();
                if (player == null || interactor == null) yield return null;
            }

            Assert.IsNotNull(player, "Host player was not spawned.");
            Assert.IsNotNull(interactor, "FarmInteractor missing on NetworkPlayer prefab.");
            Assert.IsTrue(interactor.IsOwner);
            yield return WaitUntil(() => interactor.CursorAllowsInteraction, 3f);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 3f), Quaternion.Euler(20f, 180f, 0f));
            Physics.SyncTransforms();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_plotGo != null) UnityEngine.Object.Destroy(_plotGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_PrefabSpawns_WithZeroFreeSupplies_AndNotSeized()
        {
            StartHost();
            yield return null;
            Assert.AreEqual(0, _farm.SeedStock, "Plan 4 removes the free daily seed supply from the prefab.");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
        }

        [UnityTest]
        public IEnumerator Host_Seized_RejectsFarmActions_AndSkipsNewDay()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(8));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(7, _farm.SeedStock);

            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.IsTrue(_farm.IsSeized);
            Assert.IsFalse(_farm.IsFarmOpen, "A seized farm counts as closed.");
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerApplyAction(0, FarmAction.Fertilize, actor));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(1));
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(1, actor));
            Assert.AreEqual(7, _farm.SeedStock);

            Assert.AreEqual(0, _farm.ServerStartNewDay(), "A seized farm never grows crops overnight.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Watered, false), _farm.GetPlot(0));

            Assert.IsTrue(_farm.ServerSetSeized(false));
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(1, _farm.ServerStartNewDay(), "Releasing the seize lets normal overnight growth resume.");
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), _farm.GetPlot(0));
        }

        [UnityTest]
        public IEnumerator Host_ResetFarm_RestoresCleanState()
        {
            StartHost();
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(8));
            Assert.IsTrue(_farm.ServerAddFertilizer(2));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // fertilize
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest
            Assert.AreEqual(6, _farm.RiceStock);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // plot 1: sow
            Assert.AreEqual(6, _farm.SeedStock);
            Assert.IsTrue(_farm.ServerSetSeized(true));

            var changes = new List<FarmPlotChange>();
            _farm.PlotChanged += changes.Add;

            Assert.IsTrue(_farm.ServerResetFarm());
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(0, _farm.SeedStock, "No auto-supply: reset restores 0 seeds.");
            Assert.AreEqual(0, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);
            for (int i = 0; i < _farm.PlotCount; i++)
            {
                Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(i), "Plot " + i + " must be empty after reset.");
            }

            Assert.AreEqual(1, changes.Count, "Only the sown plot changed during reset.");
            Assert.AreEqual(1, changes[0].PlotIndex);
            Assert.AreEqual(FarmAction.None, changes[0].Action);
            Assert.AreEqual(FarmPlotChange.EnvironmentActor, changes[0].ActorClientId);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), changes[0].Previous);
            Assert.AreEqual(FarmPlotState.Empty, changes[0].Current);

            Assert.IsTrue(_farm.ServerResetFarm(), "Reset is idempotent.");
            Assert.AreEqual(1, changes.Count, "A second reset fires no further change events.");
        }

        [UnityTest]
        public IEnumerator Host_LocalPlayerPrompt_ShowsSeizedMessage()
        {
            StartHost();
            yield return null;
            NetworkPlayer player = null;
            FarmInteractor interactor = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((player == null || interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (player != null) interactor = player.GetComponent<FarmInteractor>();
                if (player == null || interactor == null) yield return null;
            }
            Assert.IsNotNull(player, "Host player was not spawned.");
            Assert.IsNotNull(interactor);
            yield return WaitUntil(() => interactor.CursorAllowsInteraction, 3f);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 3f), Quaternion.Euler(20f, 180f, 0f));
            Physics.SyncTransforms();
            yield return null;

            FarmPrompt prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            Assert.AreEqual("Plot 1: [E] Sow seed", prompt.Text);

            Assert.IsTrue(_farm.ServerSetSeized(true));
            prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(FarmActionResult.FarmClosed, prompt.Status);
            Assert.AreEqual(FarmRules.SeizedPromptText, prompt.Text);
            Assert.AreEqual("Farm seized - game over", prompt.Text);
            Assert.IsFalse(interactor.TryInteract());
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));

            Assert.IsTrue(_farm.ServerSetSeized(false));
            prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Plot 1: [E] Sow seed", prompt.Text);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `'FarmManager' does not contain a definition for 'IsSeized' / 'ServerSetSeized' / 'ServerResetFarm'` และ `'FarmRules' does not contain a definition for 'SeizedPromptText'`

- [ ] **Step 3: แก้โค้ดตาม Interfaces**

1. `Assets/Scripts/Farm/FarmRules.cs` — เพิ่ม `public const string SeizedPromptText = "Farm seized - game over";` (ในคลาส `FarmRules` ใกล้ `ClosedPromptText`)
2. `Assets/Scripts/Farm/FarmManager.cs` — ทำตาม Interfaces ทุกข้อ (เพิ่ม field `_seized`, property `IsSeized`, เปลี่ยน `IsFarmOpen`, เพิ่ม `ServerSetSeized`/`ServerResetFarm`, guard ใน `ServerStartNewDay`, ตั้ง `_seized.Value = false;` ใน `OnNetworkSpawn` ฝั่ง server หลัง `_riceStock.Value = 0;`) — คอมเมนต์หัวคลาสอัปเดตสั้น ๆ ว่า Plan 4 เพิ่ม seized/reset
3. `Assets/Scripts/Farm/FarmInteractor.cs` — ใน `EvaluatePrompt()` หลัง `int index = view.PlotIndex;` แทนบล็อกเรียก `FarmRules.ResolvePrompt` เดิมด้วย:
```csharp
prompt = _farm.IsSeized
    ? new FarmPrompt(true, index, FarmAction.None, FarmActionResult.FarmClosed, FarmRules.SeizedPromptText)
    : FarmRules.ResolvePrompt(_farm.GetPlot(index), index, _farm.IsFarmOpen, _farm.SeedStock, _farm.FertilizerStock);
```
ห้ามแก้ส่วนอื่นของไฟล์
4. `Assets/Editor/FarmManagerPrefabBuilder.cs` — เปลี่ยนเฉพาะสองบรรทัด `autoSupplySeeds`/`autoSupplyFertilizer` เป็น `boolValue = false` (Plan 4 ปิด supply ชั่วคราว)

- [ ] **Step 4: แก้เทสต์เดิม 4 ไฟล์ให้รองรับ prefab ที่ปิด auto-supply (เฉพาะจุดด้านล่าง ห้ามแก้ assertion อื่น)**

1. `Assets/Tests/PlayMode/FarmHudTests.cs` — ใน `StartFarm()` หลัง `_farm = _farmGo.GetComponent<FarmManager>();` และก่อน `_farmGo.GetComponent<NetworkObject>().Spawn(true);` แทรกบรรทัดเดียว:
```csharp
_farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
```
2. `Assets/Tests/PlayMode/FarmInteractorTests.cs` — ใน `StartHost(bool withCycle = false)` หลัง `_farm = _farmGo.GetComponent<FarmManager>();` และก่อน `_farmGo.GetComponent<NetworkObject>().Spawn(true);` แทรกบรรทัดเดียวกัน:
```csharp
_farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
```
3. `Assets/Tests/PlayMode/FarmManagerCycleTests.cs` — ใน `SpawnFarm()` หลัง `_farm = _farmGo.GetComponent<FarmManager>();` และก่อน `_farmGo.GetComponent<NetworkObject>().Spawn(true);` แทรกบรรทัดเดียวกัน:
```csharp
_farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
```
4. `Assets/Tests/PlayMode/FarmSceneTests.cs` — แก้ 3 เมธอด (ฉาก `Coop_Test` ใช้ prefab จริงซึ่งตอนนี้ไม่มี supply ฟรี):
   - ใน `Host_InCoopScene_LocalPlayerInsideOwnCapsule_StillGetsPromptAndInteracts`: หลังบรรทัด `FarmManager farm = fb.ActiveFarm;` แทรก `farm.ServerAddSeeds(8);`
   - ใน `Host_InCoopScene_SpawnsFarm_BindsViewsAndHud_AndCleansUpOnLeave`: เปลี่ยนบล็อก
```csharp
            Assert.AreEqual(8, farm.SeedStock);
            Assert.AreEqual(2, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);
```
     เป็น
```csharp
            Assert.AreEqual(0, farm.SeedStock, "Plan 4: the farm prefab no longer grants free seeds.");
            Assert.AreEqual(0, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);
```
     และเปลี่ยนบล็อก
```csharp
            Assert.AreEqual("Seeds: 8", seedsText.text);
            Assert.AreEqual("Fertilizer: 2", fertilizerText.text);
            Assert.AreEqual("Rice: 0", riceText.text);
```
     เป็น
```csharp
            Assert.AreEqual("Seeds: 0", seedsText.text);
            Assert.AreEqual("Fertilizer: 0", fertilizerText.text);
            Assert.AreEqual("Rice: 0", riceText.text);
            farm.ServerAddSeeds(8);
            farm.ServerAddFertilizer(2);
            yield return null;
            Assert.AreEqual("Seeds: 8", seedsText.text);
            Assert.AreEqual("Fertilizer: 2", fertilizerText.text);
```
   - ใน `Host_InCoopScene_NightClosesFarm_AndNightToDayGrowsWateredPlots`: หลัง `yield return null;` ที่ตามหลัง `yield return WaitUntil(() => farm.BoundCycle == cycle, 3f);` แทรก `farm.ServerAddSeeds(8);` และเปลี่ยนบรรทัดท้ายสองบรรทัด (ก่อน `yield return StopHost`) เป็น
```csharp
            Assert.AreEqual("Seeds: 6", GameObject.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>().text, "NightToDay no longer tops up free seeds.");
            Assert.AreEqual("Fertilizer: 0", GameObject.Find("FarmCanvas/FarmStockPanel/FertilizerText").GetComponent<Text>().text);
```

- [ ] **Step 5: รัน builder ( rebuild `FarmManager.prefab`)**

ตรวจก่อนว่า Unity Editor ว่าง (หยุด Play แล้ว, ฉากไม่ dirty) → เมนู **ChromaDemo > Farm > Rebuild FarmManager Prefab**
Expected: Console แสดง `[FarmManagerPrefabBuilder] Built Assets/Resources/Network/FarmManager.prefab` ไม่มี error; เปิด prefab เห็น `FarmManager` มี `autoSupplySeeds = false`, `autoSupplyFertilizer = false`, `PrefabIdHash` ไม่เป็น 0

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `FarmSeizeTests` 4 methods + `EconomyRulesTests` 15 methods + เทสต์เดิมทุกไฟล์ (รวม `FarmHudTests`, `FarmInteractorTests`, `FarmManagerCycleTests`, `FarmManagerHostTests`, `FarmSceneTests`, `DayNight*`, `Audio*`) — 0 failed

---

### Task 3: `EconomyManager` (NetworkBehaviour, server-authoritative + ผูก Farm/DayNight) + prefab + builder

**Files:**
- Create: `Assets/Scripts/Economy/EconomyManager.cs`
- Create: `Assets/Editor/EconomyManagerPrefabBuilder.cs`
- Generated by builder: `Assets/Resources/Network/EconomyManager.prefab`
- Test: `Assets/Tests/PlayMode/EconomyManagerHostTests.cs`, `Assets/Tests/PlayMode/EconomyManagerTaxTests.cs`

**Interfaces:**
- Consumes: `EconomyTypes`/`EconomyRules` (Task 1), `FarmManager` (`IsSpawned`, `NetworkManager`, `RiceStock`, `ServerTakeRice`, `ServerAddSeeds`, `IsSeized`, `ServerSetSeized`, `ServerResetFarm`, `ConfigureServer` — Task 2/Plan 3), `DayNightCycle` (`IsSpawned`, `NetworkManager`, `DayNumber`, `CurrentPhase`, `PhaseChanged`, `DayNightChange`, `DayNightPhase` — Plan 2), `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash` (Plan 1)
- Produces:
  - `ChromaDemo.EconomyManager : Unity.Netcode.NetworkBehaviour` (`[RequireComponent(typeof(NetworkObject))]`):
    - Serialized fields (ชื่อตรงสำหรับ `SerializedObject`): `[SerializeField] private int startingMoney = EconomyRules.StartingMoney;` · `[SerializeField] private int debtCeiling = EconomyRules.DebtCeiling;` · `[SerializeField] private int maxOverdueRounds = EconomyRules.MaxOverdueRounds;`
    - NetworkVariables (ทั้งหมด `NetworkVariableReadPermission.Everyone`, `NetworkVariableWritePermission.Server`): `NetworkVariable<int> _money` (0), `_debt` (0), `_specialMoney` (0), `_round` (1), `_dueDay` (`EconomyRules.InitialDueDay`), `_overdueRounds` (0); `NetworkVariable<bool> _roundPaid` (false), `_inDungeon` (false), `_gameOver` (false); `NetworkVariable<GameOverReason> _gameOverReason` (`GameOverReason.None`)
    - Properties: `Money`, `Debt`, `SpecialMoney`, `Round`, `DueDay`, `RoundPaid`, `OverdueRounds`, `InDungeon`, `IsGameOver`, `GameOverReason`, `CurrentTax` (`EconomyRules.TaxAmountForRound(_round.Value)`), `RiceStock` (`_farm != null && _farm.IsSpawned ? _farm.RiceStock : 0`), `BoundFarm` (`_farm`), `BoundCycle` (`_cycle`), `DebtCeiling` (`debtCeiling`), `MaxOverdueRounds` (`maxOverdueRounds`)
    - Events: `public event Action<TaxSettlement> TaxSettled;` · `public event Action<GameOverReason> GameOverStarted;`
    - `public void ConfigureServer(int newStartingMoney, int newDebtCeiling, int newMaxOverdueRounds)` — `startingMoney = Mathf.Max(0, newStartingMoney); debtCeiling = Mathf.Max(1, newDebtCeiling); maxOverdueRounds = Mathf.Max(1, newMaxOverdueRounds);`
    - `OnNetworkSpawn()` (server เท่านั้น): `_money.Value = Mathf.Max(0, startingMoney); _debt.Value = 0; _specialMoney.Value = 0; _round.Value = EconomyRules.InitialRound; _dueDay.Value = EconomyRules.InitialDueDay; _roundPaid.Value = false; _overdueRounds.Value = 0; _inDungeon.Value = false; _gameOver.Value = false; _gameOverReason.Value = GameOverReason.None;`
    - `OnNetworkDespawn()`: `BindCycle(null); _farm = null;`
    - `Update()`: ถ้า `!IsSpawned` return; ถ้า `_farm == null || !_farm.IsSpawned || _farm.NetworkManager != NetworkManager` → หา spawned farm (วน `FindObjectsByType<FarmManager>(FindObjectsSortMode.None)` เลือก `IsSpawned && NetworkManager == NetworkManager`) แล้ว `BindFarm(found)` ถ้าเปลี่ยน; ถ้า `_cycle == null || !_cycle.IsSpawned || _cycle.NetworkManager != NetworkManager` → หา spawned cycle แบบเดียวกับ `FarmManager.FindSpawnedCycle` แล้ว `BindCycle(found)` ถ้าเปลี่ยน
    - `public void BindFarm(FarmManager farm)` — ถ้า `_farm == farm` return; `_farm = farm;` (ถ้า `IsServer && _gameOver.Value && _farm != null` → `_farm.ServerSetSeized(true)`)
    - `public void BindCycle(DayNightCycle cycle)` — ถ้า `_cycle == cycle` return; ถ้ามี `_cycle` เดิม → `-= HandleCyclePhaseChanged`; `_cycle = cycle;` ถ้า `_cycle != null && IsServer` → `+= HandleCyclePhaseChanged` (เหมือน `FarmManager.BindCycle`; **ไม่** settle/แก้ค่าใด ๆ ตอน bind)
    - `HandleCyclePhaseChanged(DayNightChange change)` — `if (!IsServer) return; if (change.NewPhase != DayNightPhase.Day) return; ServerAdvanceDay(change.DayNumber);`
    - `public void RequestInteract(EconomyStationKind station)` — ถ้า `!IsSpawned` return; เรียก `RequestInteractServerRpc(station)`
    - `[ServerRpc(RequireOwnership = false)] private void RequestInteractServerRpc(EconomyStationKind station, ServerRpcParams rpcParams = default)` → `ServerInteract(station, rpcParams.Receive.SenderClientId);`
    - `public EconomyActionResult ServerInteract(EconomyStationKind station, ulong clientId)` — `!IsSpawned || !IsServer` → `NotServer`; `SeedShop` → `ServerBuySeeds()`; `RiceBuyer` → `ServerSellRice()`; `TaxCollector` → `ServerPayTax()`; อื่น ๆ → `InvalidStation`
    - `public EconomyActionResult ServerBuySeeds()` — `!IsSpawned || !IsServer` → `NotServer`; `EconomyRules.CheckBuySeeds(_money.Value, _gameOver.Value)` ไม่ใช่ `Ok` → คืนค่านั้น; `FarmManager farm = EnsureFarm()` null → `NoFarm`; `farm.ServerAddSeeds(EconomyRules.SeedBundleSize)` false → `NoFarm`; `_money.Value -= EconomyRules.SeedBundlePrice; return Ok;`
    - `public EconomyActionResult ServerSellRice()` — `!IsSpawned || !IsServer` → `NotServer`; `farm = EnsureFarm()` null → `NoFarm`; `EconomyRules.CheckSellRice(farm.RiceStock, _gameOver.Value)` ไม่ใช่ `Ok` → คืนค่านั้น; `int stock = farm.RiceStock; if (!farm.ServerTakeRice(stock)) return NoRice; _money.Value += EconomyRules.SellRiceProceeds(stock); return Ok;`
    - `public EconomyActionResult ServerPayTax()` — `!IsSpawned || !IsServer` → `NotServer`; `EconomyRules.CheckPayTax(_money.Value, CurrentTax, _roundPaid.Value, _debt.Value, _gameOver.Value)` ไม่ใช่ `Ok` → คืนค่านั้น; `int obligation = EconomyRules.TotalObligation(CurrentTax, _roundPaid.Value, _debt.Value); _money.Value -= obligation; _debt.Value = 0; _roundPaid.Value = true; return Ok;`
    - `public EconomyActionResult ServerAddMoney(int amount)` — `!IsSpawned || !IsServer` → `NotServer`; `amount <= 0` → `InvalidAmount`; `_gameOver.Value` → `GameOver`; `_money.Value += amount; return Ok;`
    - `public EconomyActionResult ServerSpendMoney(int amount)` — เหมือนข้างบน + `_money.Value < amount` → `InsufficientFunds`; `_money.Value -= amount; return Ok;`
    - `public EconomyActionResult ServerAddSpecialMoney(int amount)` — `NotServer`/`InvalidAmount`/`GameOver` ตามลำดับ; `_specialMoney.Value += amount; return Ok;`
    - `public EconomyActionResult ServerSpendSpecialMoney(int amount)` — `NotServer`/`InvalidAmount`/`GameOver`; `!_inDungeon.Value` → `NotInDungeon`; `_specialMoney.Value < amount` → `InsufficientFunds`; `_specialMoney.Value -= amount; return Ok;`
    - `public bool ServerSetInDungeon(bool inDungeon)` — `!IsSpawned || !IsServer` → `false`; `_inDungeon.Value = inDungeon; return true;`
    - `public int ServerAdvanceDay(int dayNumber)` — `!IsSpawned || !IsServer` → 0; `_gameOver.Value` → 0; `int settled = 0; while (dayNumber > _dueDay.Value) { ... }`: `int round = _round.Value; TaxSettlement s = EconomyRules.SettleRound(round, _roundPaid.Value, _money.Value, _debt.Value, _overdueRounds.Value, debtCeiling, maxOverdueRounds); _money.Value = Mathf.Max(0, _money.Value - s.Paid); _debt.Value = s.DebtAfter; _overdueRounds.Value = s.OverdueRounds; _round.Value = round + 1; _dueDay.Value += EconomyRules.TaxPeriodDays; _roundPaid.Value = false; settled++; TaxSettled?.Invoke(s); if (s.GameOver) { SetGameOver(s.Reason); break; }` — คืน `settled`
    - `private void SetGameOver(GameOverReason reason)` — `_gameOver.Value = true; _gameOverReason.Value = reason; FarmManager farm = EnsureFarm(); if (farm != null) farm.ServerSetSeized(true); GameOverStarted?.Invoke(reason);`
    - `public bool ServerRestartRun()` — `!IsSpawned || !IsServer` → `false`; `int baseDay = _cycle != null && _cycle.IsSpawned ? _cycle.DayNumber : EconomyRules.InitialStartDay;` `_money.Value = Mathf.Max(0, startingMoney); _debt.Value = 0; _specialMoney.Value = 0; _round.Value = EconomyRules.InitialRound; _dueDay.Value = baseDay + EconomyRules.TaxPeriodDays - 1; _roundPaid.Value = false; _overdueRounds.Value = 0; _inDungeon.Value = false; _gameOverReason.Value = GameOverReason.None; _gameOver.Value = false;` `FarmManager farm = EnsureFarm(); if (farm != null) farm.ServerResetFarm(); return true;`
    - `private FarmManager EnsureFarm()` — ถ้า `_farm == null || !_farm.IsSpawned || _farm.NetworkManager != NetworkManager` → หา spawned farm (เหมือนใน `Update`) แล้ว `BindFarm(found)`; คืน `_farm`
  - Editor: `ChromaDemo.EditorTools.EconomyManagerPrefabBuilder` (`public static class`): `public const string PrefabPath = "Assets/Resources/Network/EconomyManager.prefab";` · `[MenuItem("ChromaDemo/Economy/Rebuild EconomyManager Prefab")] public static void RebuildFromMenu()` → `Build()` · `public static GameObject Build()` — สร้าง root `"EconomyManager"` + `NetworkObject` + `EconomyManager`; `SerializedObject` ตั้ง `startingMoney = EconomyRules.StartingMoney`, `debtCeiling = EconomyRules.DebtCeiling`, `maxOverdueRounds = EconomyRules.MaxOverdueRounds`; `PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)`; `Object.DestroyImmediate(root)`; `AssetDatabase.SaveAssets(); AssetDatabase.Refresh();`; `NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);`; `Debug.Log("[EconomyManagerPrefabBuilder] Built " + PrefabPath);`; คืน `AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)` (โครงเดียวกับ `FarmManagerPrefabBuilder`)
  - prefab `Assets/Resources/Network/EconomyManager.prefab` — `NetworkObject` + `EconomyManager`, `PrefabIdHash != 0`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/EconomyManagerHostTests.cs`**

```csharp
using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class EconomyManagerHostTests
    {
        private const ushort TestPort = 47902;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            bool spawnFarm = true,
            int startingMoney = EconomyRules.StartingMoney,
            int debtCeiling = EconomyRules.DebtCeiling,
            int maxOverdueRounds = EconomyRules.MaxOverdueRounds)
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
            _economy.ConfigureServer(startingMoney, debtCeiling, maxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
            yield return null;
        }

        [Test]
        public void Prefab_HasNetworkObjectAndEconomyManager_AndUnspawnedRejectsCalls()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(prefab, "Missing Resources/Network/EconomyManager.prefab");
            NetworkObject networkObject = prefab.GetComponent<NetworkObject>();
            Assert.IsNotNull(networkObject);
            Assert.AreNotEqual(0u, networkObject.PrefabIdHash, "NetworkObject prefab hash must be non-zero.");
            EconomyManager economy = prefab.GetComponent<EconomyManager>();
            Assert.IsNotNull(economy);
            Assert.AreEqual(0, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.IsFalse(economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, economy.GameOverReason);
            Assert.IsNull(economy.BoundFarm);
            Assert.IsNull(economy.BoundCycle);
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerBuySeeds());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSellRice());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerAddMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSpendMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerAddSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerInteract(EconomyStationKind.SeedShop, 0));
            Assert.IsFalse(economy.ServerSetInDungeon(true));
            Assert.IsFalse(economy.ServerRestartRun());
            Assert.AreEqual(0, economy.ServerAdvanceDay(99));
        }

        [UnityTest]
        public IEnumerator Host_Spawn_InitializesMoneyAndTaxSchedule()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(0, _economy.RiceStock);
            Assert.AreEqual(1000, _economy.DebtCeiling);
            Assert.AreEqual(3, _economy.MaxOverdueRounds);
        }

        [UnityTest]
        public IEnumerator Host_BuySeeds_DeductsMoney_AndAddsFarmSeeds()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(8, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(12, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(16, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerBuySeeds());
            Assert.AreEqual(0, _economy.Money, "A failed purchase must not change money.");
            Assert.AreEqual(16, _farm.SeedStock, "A failed purchase must not add seeds.");
        }

        [UnityTest]
        public IEnumerator Host_SellRice_AddsMoney_AndTakesRice()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(EconomyActionResult.NoRice, _economy.ServerSellRice());

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> 4 rice
            Assert.AreEqual(4, _farm.RiceStock);
            Assert.AreEqual(4, _economy.RiceStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSellRice());
            Assert.AreEqual(0, _farm.RiceStock, "Selling takes the rice out of the team stock.");
            Assert.AreEqual(EconomyRules.StartingMoney + 40, _economy.Money);
            Assert.AreEqual(EconomyActionResult.NoRice, _economy.ServerSellRice());
            Assert.AreEqual(EconomyRules.StartingMoney + 40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_StationErrors_NoRice_NoFarm_AndInvalidStation()
        {
            StartHost(spawnFarm: false);
            yield return null;
            Assert.AreEqual(EconomyActionResult.NoFarm, _economy.ServerBuySeeds());
            Assert.AreEqual(40, _economy.Money, "No farm means no purchase.");
            Assert.AreEqual(EconomyActionResult.NoFarm, _economy.ServerSellRice());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InvalidStation, _economy.ServerInteract(EconomyStationKind.None, _manager.LocalClientId));
            Assert.AreEqual(EconomyActionResult.InvalidStation, _economy.ServerInteract((EconomyStationKind)99, _manager.LocalClientId));
        }

        [UnityTest]
        public IEnumerator Host_PayTax_PaysRoundAndDebt_OrNothingDue_OrInsufficient()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(40, _economy.Money);
            Assert.IsFalse(_economy.RoundPaid);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(300));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(240, _economy.Money);
            Assert.IsTrue(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(EconomyActionResult.NothingDue, _economy.ServerPayTax());
            Assert.AreEqual(240, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(240));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(4), "Round 1 was prepaid and settles cleanly.");
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);
            Assert.IsFalse(_economy.RoundPaid);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7), "Round 2 misses with no money: 220 + 25% = 275 debt.");
            Assert.AreEqual(275, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(500));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.ServerAdvanceDay(9), "Day 9 is still inside the window.");
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(175));
            Assert.AreEqual(675, _economy.Money);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsTrue(_economy.RoundPaid);
        }

        [UnityTest]
        public IEnumerator Host_RequestInteract_RpcPath_DispatchesByStation()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            _economy.RequestInteract(EconomyStationKind.SeedShop);
            yield return WaitUntil(() => _economy.Money == 20 && _farm.SeedStock == 12, 2f);

            _economy.RequestInteract(EconomyStationKind.None);
            _economy.RequestInteract(EconomyStationKind.TaxCollector); // 20 < 100 -> rejected
            yield return null;
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(12, _farm.SeedStock);
            Assert.IsFalse(_economy.RoundPaid);
        }

        [UnityTest]
        public IEnumerator Host_AddSpendMoney_AndSpecialMoney_RespectRules()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddMoney(0));
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddMoney(-5));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerSpendMoney(101));
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerSpendMoney(0));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(30));
            Assert.AreEqual(70, _economy.Money);

            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddSpecialMoney(0));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            Assert.AreEqual(50, _economy.SpecialMoney);
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(50, _economy.SpecialMoney, "Special money cannot be spent outside the dungeon.");
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.IsTrue(_economy.InDungeon);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerSpendSpecialMoney(51));
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerSpendSpecialMoney(-1));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendSpecialMoney(20));
            Assert.AreEqual(30, _economy.SpecialMoney);
            Assert.IsTrue(_economy.ServerSetInDungeon(false));
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(30, _economy.SpecialMoney);
            Assert.AreEqual(70, _economy.Money, "Special money never touches normal money.");
        }

        [UnityTest]
        public IEnumerator Host_Shutdown_DespawnsEconomy()
        {
            StartHost();
            yield return null;
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            _manager.Shutdown();
            yield return WaitUntil(() => !_manager.IsListening);
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>(), "Stopping the host must remove the economy object.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
        }
    }
}
```

- [ ] **Step 2: เขียน failing tests `Assets/Tests/PlayMode/EconomyManagerTaxTests.cs`**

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
    public class EconomyManagerTaxTests
    {
        private const ushort TestPort = 47903;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _cycleGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private DayNightCycle _cycle;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            int startingMoney = EconomyRules.StartingMoney,
            int debtCeiling = EconomyRules.DebtCeiling,
            int maxOverdueRounds = EconomyRules.MaxOverdueRounds)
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

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, debtCeiling, maxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator SpawnCycle()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            _manager.AddNetworkPrefab(prefab);
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            yield return null;
        }

        private IEnumerator PassNight()
        {
            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_LateBind_DoesNotSettle_AndDueDayStartsAtDay3()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.IsNull(_economy.BoundCycle);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);

            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle, 3f);
            yield return null;
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round, "Binding to the cycle must not settle a tax round.");
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.RoundPaid);

            _economy.BindCycle(_cycle); // idempotent
            _economy.BindFarm(_farm);
            yield return null;
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_NightToDay_BeforeDue_DoesNotSettle_AndDueDaySettlesNextDay()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            yield return PassNight();
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);

            yield return PassNight();
            Assert.AreEqual(3, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round, "Day 3 is still inside the tax window.");
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsFalse(_economy.RoundPaid);

            yield return PassNight();
            Assert.AreEqual(4, _cycle.DayNumber);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Money, "The 40 money on hand is collected toward the 100 tax.");
            Assert.AreEqual(75, _economy.Debt, "Shortfall 60 with 25% interest becomes 75 debt.");
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_FullPayment_SettlesRoundWithoutDebt_AndTaxEscalates()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            var settlements = new List<TaxSettlement>();
            _economy.TaxSettled += settlements.Add;

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
            yield return PassNight(); // Day 2
            yield return PassNight(); // Day 3
            yield return PassNight(); // Day 4 -> settle round 1
            Assert.AreEqual(1, settlements.Count);
            Assert.AreEqual(1, settlements[0].Round);
            Assert.AreEqual(100, settlements[0].TaxDue);
            Assert.AreEqual(100, settlements[0].Paid);
            Assert.AreEqual(0, settlements[0].Shortfall);
            Assert.AreEqual(0, settlements[0].DebtAfter);
            Assert.IsTrue(settlements[0].RoundPaid);
            Assert.IsFalse(settlements[0].GameOver);
            Assert.AreEqual(140, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7), "Round 2 settles at 220.");
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);
            Assert.AreEqual(2, settlements.Count);
            Assert.AreEqual(220, settlements[1].TaxDue);
            Assert.AreEqual(220, settlements[1].Paid);
            Assert.AreEqual(0, settlements[1].Shortfall);
            Assert.AreEqual(0, settlements[1].DebtAfter);
            Assert.IsFalse(settlements[1].GameOver);
        }

        [UnityTest]
        public IEnumerator Host_Shortfall_CompoundsDebtEveryRound_AndManualPayClearsIt()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(369, _economy.Debt, "295 debt * 1.25 = 368.75, rounded up to 369.");
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(400));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(369));
            Assert.AreEqual(769, _economy.Money, "Obligation = 400 remaining tax + 369 debt.");
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsTrue(_economy.RoundPaid);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(10), "A prepaid round settles without interest or new overdue.");
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds, "Overdue count stays at 2 after a prepaid round.");
            Assert.AreEqual(4, _economy.Round);
            Assert.AreEqual(12, _economy.DueDay);
            Assert.AreEqual(700, _economy.CurrentTax);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_GameOver_OnDebtCeiling_SeizesFarmAndBlocksEconomy()
        {
            StartHost(startingMoney: 0);
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            var reasons = new List<GameOverReason>();
            _economy.GameOverStarted += reasons.Add;

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(125, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(432, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.AreEqual(1040, _economy.Debt);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, _economy.GameOverReason);
            Assert.AreEqual(1, reasons.Count);
            Assert.AreEqual(GameOverReason.DebtCeiling, reasons[0]);

            Assert.IsTrue(_farm.IsSeized, "Game over seizes the farm.");
            Assert.IsFalse(_farm.IsFarmOpen);
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(0, _manager.LocalClientId));
            Assert.AreEqual(0, _farm.ServerStartNewDay());

            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerBuySeeds());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSellRice());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerAddMoney(100));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSpendMoney(1));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerAddSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSpendSpecialMoney(1));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerInteract(EconomyStationKind.SeedShop, 0));
            Assert.AreEqual(0, _economy.ServerAdvanceDay(13), "Game over freezes tax rounds.");
            Assert.IsTrue(_economy.ServerSetInDungeon(true), "Dungeon flag remains a server-controlled toggle.");
        }

        [UnityTest]
        public IEnumerator Host_GameOver_OnOverdueRounds_ThenRestartRunResetsEverything()
        {
            StartHost(debtCeiling: 100000, maxOverdueRounds: 2);
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(369, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            Assert.IsTrue(_farm.IsSeized);

            Assert.IsTrue(_economy.ServerRestartRun());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay, "Without a cycle the new run starts from Day 1 + 2.");
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));
            Assert.AreEqual(8, _farm.SeedStock, "Farm reset restores its configured supply.");
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4), "The new run settles round 1 again.");
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_SpecialMoney_PersistsAcrossNights_AndWorksWithCycle()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(25));
            yield return PassNight();
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(25, _economy.SpecialMoney, "Special money persists across nights.");
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(15, _economy.SpecialMoney);
            Assert.IsTrue(_economy.ServerSetInDungeon(false));

            yield return PassNight();
            Assert.AreEqual(3, _cycle.DayNumber);
            Assert.AreEqual(15, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money, "Special money never becomes normal money.");

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(15, _economy.SpecialMoney, "Tax settlement never touches special money.");
            Assert.AreEqual(75, _economy.Debt);
        }
    }
}
```

- [ ] **Step 3: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'EconomyManager' could not be found`

- [ ] **Step 4: เขียน `Assets/Scripts/Economy/EconomyManager.cs` และ `Assets/Editor/EconomyManagerPrefabBuilder.cs`**

ทำตาม Interfaces ทุกข้อ (โครง `OnNetworkSpawn`/`Update`/`BindCycle`/`FindSpawnedCycle` ลอกจาก `FarmManager` เพื่อความสม่ำเสมอ; `EnsureFarm` ใช้วิธีค้นหาแบบเดียวกับ `FarmInteractor.FindSpawnedFarm` โดยเทียบ `candidate.IsSpawned && candidate.NetworkManager == NetworkManager`) — คอมเมนต์หัวคลาสสั้น ๆ: server-authoritative economy/tax, client ส่ง intent ผ่าน `RequestInteractServerRpc`, settle ภาษีตอน NightToDay เลย DueDay, special money สำหรับ Plan 6

- [ ] **Step 5: รัน builder (สร้าง `EconomyManager.prefab`)**

ตรวจก่อนว่า Unity Editor ว่าง → เมนู **ChromaDemo > Economy > Rebuild EconomyManager Prefab**
Expected: Console แสดง `[EconomyManagerPrefabBuilder] Built Assets/Resources/Network/EconomyManager.prefab` ไม่มี error; เปิด prefab เห็น `NetworkObject` + `EconomyManager` (`startingMoney = 40`, `debtCeiling = 1000`, `maxOverdueRounds = 3`), `PrefabIdHash != 0`

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `EconomyManagerHostTests` 9 methods + `EconomyManagerTaxTests` 7 methods + `EconomyRulesTests` 15 + `FarmSeizeTests` 4 + เทสต์เดิมทั้งหมด — 0 failed

---

### Task 4: `EconomyHud` — HUD เศรษฐกิจขั้นต่ำ (เงิน/หนี้/ภาษี/เงินพิเศษ + prompt + แผงเกมโอเวอร์)

**Files:**
- Create: `Assets/Scripts/Economy/EconomyHud.cs`
- Test: `Assets/Tests/PlayMode/EconomyHudTests.cs`

**Interfaces:**
- Consumes: `EconomyManager` (Task 3: `Bind`, `Unbind`, `IsSpawned`, `Money`, `Debt`, `SpecialMoney`, `CurrentTax`, `RoundPaid`, `DueDay`, `IsGameOver`, `GameOverReason`), `EconomyRules` (Task 1: format strings)
- Produces:
  - `ChromaDemo.EconomyHud : MonoBehaviour`:
    - ชื่อคงที่: `public const string CanvasName = "EconomyCanvas";` · `PanelName = "EconomyPanel";` · `MoneyTextName = "MoneyText";` · `DebtTextName = "DebtText";` · `TaxTextName = "TaxText";` · `SpecialTextName = "SpecialText";` · `PromptPanelName = "EconomyPromptPanel";` · `PromptTextName = "PromptText";` · `GameOverPanelName = "GameOverPanel";` · `GameOverTextName = "GameOverText";`
    - `public EconomyManager BoundEconomy { get; }` · `public string PromptText { get; }` (= ข้อความใน `_promptText` หรือ `""`) · `public bool IsPromptVisible { get; }` (= `_promptPanel.activeSelf`) · `public string GameOverText { get; }` · `public bool IsGameOverVisible { get; }` (= `_gameOverPanel.activeSelf`)
    - `public static string FormatMoney(int money)` → `EconomyRules.FormatMoneyLine(money)` · `FormatDebt(int debt)` → `EconomyRules.FormatDebtLine(debt)` · `FormatTax(int roundTax, bool roundPaid, int dueDay)` → `EconomyRules.FormatTaxLine(roundTax, roundPaid, dueDay)` · `FormatSpecial(int special)` → `EconomyRules.FormatSpecialLine(special)`
    - `public void Bind(EconomyManager economy)` — `_economy = economy;` ถ้า null → `Unbind()`; ไม่งั้น `SetVisible(true); Refresh();`
    - `public void Unbind()` — `_economy = null; SetPrompt(string.Empty); SetGameOverPanel(false); SetVisible(false);`
    - `public void SetPrompt(string text)` — `_promptText.text = text ?? string.Empty;` แล้ว `if (_promptPanel != null) _promptPanel.SetActive(!string.IsNullOrEmpty(_promptText.text));`
    - `Awake()`: `BuildUi(); SetPrompt(string.Empty); SetGameOverPanel(false); SetVisible(false);` · `OnDestroy()`: `Unbind();` · `Update()`: ถ้า `_economy == null` return; ถ้า `!_economy.IsSpawned` → `Unbind(); return;` ไม่งั้น `Refresh();`
    - `Refresh()`: (guard `_economy == null || _moneyText == null` return) `_moneyText.text = FormatMoney(_economy.Money); _debtText.text = FormatDebt(_economy.Debt); _taxText.text = FormatTax(_economy.CurrentTax, _economy.RoundPaid, _economy.DueDay); _specialText.text = FormatSpecial(_economy.SpecialMoney);` แล้วถ้า `_economy.IsGameOver` → `_gameOverText.text = EconomyRules.GameOverMessage(_economy.GameOverReason); SetGameOverPanel(true);` ไม่งั้น `_gameOverText.text = string.Empty; SetGameOverPanel(false);`
    - `private void SetGameOverPanel(bool visible)` — ถ้า `_gameOverPanel != null && _gameOverPanel.activeSelf != visible` → `_gameOverPanel.SetActive(visible)` (ไม่ลบข้อความถ้า visible false? ให้ `Refresh` เป็นคนล้างข้อความ — แต่ `Unbind` ต้องล้าง: ใน `Unbind` เรียก `if (_gameOverText != null) _gameOverText.text = string.Empty;` ก่อน `SetGameOverPanel(false)`)
    - layout: canvas `EconomyCanvas` (ScreenSpaceOverlay + CanvasScaler + GraphicRaycaster, child ของ `EconomyHud`) → `EconomyPanel` มุมขวาบน (`SetTopRight(rect, 16f, 220f, 220f, 124f)` — อยู่ใต้ `FarmHud` ที่ใช้ y=112 h=100; Image สี `(0f, 0f, 0f, 0.55f)`) มี `MoneyText` (top-left 12, 8, 196, 24), `DebtText` (12, 36, 196, 24), `TaxText` (12, 64, 196, 24), `SpecialText` (12, 92, 196, 24) font 16 Normal MiddleLeft, ข้อความเริ่ม `""` → `EconomyPromptPanel` ล่างกลางจอ (`SetBottomCenter(rect, 100f, 560f, 44f)` — เหนือ prompt ของ `FarmHud` ที่ y=48; Image `(0,0,0,0.55)`) มีลูก `PromptText` stretch เต็ม (offsetMin `(8, 4)`, offsetMax `(-8, -4)`), font 20 Normal `MiddleCenter` → `GameOverPanel` กลางจอ (`anchorMin = anchorMax = pivot = (0.5f, 0.5f)`, `anchoredPosition = Vector2.zero`, `sizeDelta = (760f, 150f)`; Image สี `(0.35f, 0.03f, 0.03f, 0.8f)`) มีลูก `GameOverText` stretch เต็ม (offsetMin `(12, 8)`, offsetMax `(-12, -8)`), font 24 Bold `MiddleCenter`; พาเนล `EconomyPromptPanel` กับ `GameOverPanel` เริ่ม `SetActive(false)` (Canvas เริ่ม disabled)
    - helper `CreateText` เหมือน `FarmHud` (`LegacyRuntime.ttf`, `color = Color.white`, `raycastTarget = false`, `horizontalOverflow/verticalOverflow = Overflow`); helper `SetTopRight`, `SetTopLeft`, `SetBottomCenter` เหมือน `FarmHud`

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/EconomyHudTests.cs`**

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
    public class EconomyHudTests
    {
        private const ushort TestPort = 47904;
        private GameObject _hudGo;
        private EconomyHud _hud;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;

        private void StartEconomy()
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
            Assert.IsTrue(_manager.StartHost());

            _farmGo = Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(EconomyRules.StartingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_farmGo != null) Object.Destroy(_farmGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_hudGo != null) Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("EconomyHud");
            _hud = _hudGo.AddComponent<EconomyHud>();
            yield return null;

            Assert.AreEqual("Money: 40", EconomyHud.FormatMoney(40));
            Assert.AreEqual("Debt: 75", EconomyHud.FormatDebt(75));
            Assert.AreEqual("Tax: 100 (due Day 3)", EconomyHud.FormatTax(100, false, 3));
            Assert.AreEqual("Tax: Paid (due Day 3)", EconomyHud.FormatTax(100, true, 3));
            Assert.AreEqual("Special: 5", EconomyHud.FormatSpecial(5));

            Transform canvasTransform = _hudGo.transform.Find("EconomyCanvas");
            Assert.IsNotNull(canvasTransform, "EconomyCanvas must be a child of EconomyHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Economy HUD must be hidden until bound to an active economy.");

            const string panel = "EconomyCanvas/EconomyPanel/";
            Assert.IsNotNull(GameObject.Find(panel + "MoneyText").GetComponent<Text>());
            Assert.IsNotNull(GameObject.Find(panel + "DebtText").GetComponent<Text>());
            Assert.IsNotNull(GameObject.Find(panel + "TaxText").GetComponent<Text>());
            Assert.IsNotNull(GameObject.Find(panel + "SpecialText").GetComponent<Text>());
            GameObject promptPanel = GameObject.Find("EconomyCanvas/EconomyPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(GameObject.Find("EconomyCanvas/EconomyPromptPanel/PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.activeSelf, "Prompt panel starts hidden.");
            GameObject gameOverPanel = GameObject.Find("EconomyCanvas/GameOverPanel");
            Assert.IsNotNull(gameOverPanel);
            Assert.IsNotNull(GameObject.Find("EconomyCanvas/GameOverPanel/GameOverText").GetComponent<Text>());
            Assert.IsFalse(gameOverPanel.activeSelf, "Game over panel starts hidden.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.AreEqual("", _hud.GameOverText);
            Assert.IsFalse(_hud.IsPromptVisible);
            Assert.IsFalse(_hud.IsGameOverVisible);
            Assert.IsNull(_hud.BoundEconomy);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToEconomy_ShowsAndUpdatesLines_Prompt_GameOver_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("EconomyHud");
            _hud = _hudGo.AddComponent<EconomyHud>();
            StartEconomy();
            yield return null;
            yield return null;

            _hud.Bind(_economy);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Text moneyText = GameObject.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = GameObject.Find("EconomyCanvas/EconomyPanel/DebtText").GetComponent<Text>();
            Text taxText = GameObject.Find("EconomyCanvas/EconomyPanel/TaxText").GetComponent<Text>();
            Text specialText = GameObject.Find("EconomyCanvas/EconomyPanel/SpecialText").GetComponent<Text>();
            Text promptText = GameObject.Find("EconomyCanvas/EconomyPromptPanel/PromptText").GetComponent<Text>();
            Text gameOverText = GameObject.Find("EconomyCanvas/GameOverPanel/GameOverText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_economy, _hud.BoundEconomy);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);
            Assert.AreEqual("Special: 0", specialText.text);

            _hud.SetPrompt("Rice buyer: [E] Sell 4 rice (+40)");
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", promptText.text);
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", _hud.PromptText);
            Assert.IsTrue(_hud.IsPromptVisible);
            _hud.SetPrompt(null);
            Assert.AreEqual("", promptText.text);
            Assert.IsFalse(_hud.IsPromptVisible);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            yield return null;
            Assert.AreEqual("Money: 0", moneyText.text);
            Assert.AreEqual("Debt: 75", debtText.text);
            Assert.AreEqual("Tax: 220 (due Day 6)", taxText.text);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            yield return null;
            Assert.AreEqual("Debt: 962", debtText.text);
            Assert.IsTrue(_hud.IsGameOverVisible);
            Assert.AreEqual(EconomyRules.GameOverMessage(GameOverReason.OverdueRounds), gameOverText.text);
            Assert.IsTrue(_hud.GameOverText.Contains("GAME OVER - Farm seized (tax overdue)"));
            Assert.IsTrue(_hud.GameOverText.Contains("Host press [R] to restart"));

            Assert.IsTrue(_economy.ServerRestartRun());
            yield return null;
            Assert.IsFalse(_hud.IsGameOverVisible);
            Assert.AreEqual("", gameOverText.text);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);

            _hud.SetPrompt("Seed stall: [E] Buy 4 seeds (20)");
            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled, "HUD must hide after unbind.");
            Assert.IsNull(_hud.BoundEconomy);
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'EconomyHud' could not be found`

- [ ] **Step 3: เขียน `Assets/Scripts/Economy/EconomyHud.cs`**

สร้าง UI ใน `Awake()` ทำตาม Interfaces/ชื่อ/ตำแหน่ง/พฤติกรรมทุกข้อ (โครงเดียวกับ `FarmHud` — `using UnityEngine; using UnityEngine.UI;`) — จำไว้ว่า `EconomyPromptPanel` และ `GameOverPanel` ต้องถูก `SetActive(false)` ใน `BuildUi()`/`Awake()` และ `SetPrompt("")` ต้องซ่อน prompt panel

- [ ] **Step 4: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `EconomyHudTests` 2 methods + ทุกเทสต์ก่อนหน้า — 0 failed

---

### Task 5: `EconomyInteractor` (FPS look-at + ปุ่ม E/R) + `EconomyStationView` + ต่อเข้า prefab `NetworkPlayer`

**Files:**
- Create: `Assets/Scripts/Economy/EconomyStationView.cs`, `Assets/Scripts/Economy/EconomyInteractor.cs`
- Modify: `Assets/Editor/NetworkPlayerPrefabBuilder.cs` (เพิ่ม `EconomyInteractor` บน prefab root + ผูก `playerCamera` — ไม่แตะส่วนอื่น)
- Generated by builder: `Assets/Resources/Network/NetworkPlayer.prefab` (สร้างใหม่)
- Test: `Assets/Tests/PlayMode/EconomyInteractorTests.cs`

**Interfaces:**
- Consumes: `EconomyRules`, `EconomyPrompt`, `EconomyStationKind`, `EconomyActionResult` (Task 1), `EconomyManager` (Task 3: `RequestInteract`, `IsSpawned`, `IsServer`, `IsOwner`, `NetworkManager`, `Money`, `RiceStock`, `CurrentTax`, `RoundPaid`, `Debt`, `IsGameOver`, `IsGameOver`-related, `ServerRestartRun`), `EconomyHud` (Task 4: `SetPrompt`), `FarmManager`/`FarmInteractor`/`FirstPersonController` (Plan 1/3 — ห้ามแก้)
- Produces:
  - `ChromaDemo.EconomyStationView : MonoBehaviour`:
    - `[SerializeField] private EconomyStationKind kind = EconomyStationKind.None;`
    - `public EconomyStationKind Kind => kind;` · `public void Configure(EconomyStationKind stationKind) { kind = stationKind; }`
  - `ChromaDemo.EconomyInteractor : Unity.Netcode.NetworkBehaviour` (`[RequireComponent(typeof(NetworkPlayer))]`):
    - `public const float DefaultInteractRange = EconomyRules.InteractRange;`
    - `[SerializeField] private Camera playerCamera;` · `[SerializeField] private float interactRange = DefaultInteractRange;`
    - `public float InteractRange { get; set; }` (setter clamp `Mathf.Max(0.1f, value)`)
    - `public EconomyManager BoundEconomy => _economy;` · `public EconomyPrompt CurrentPrompt { get; private set; } = EconomyPrompt.None;` · `public bool CursorAllowsInteraction => _fpc == null || _fpc.IsCursorLocked;`
    - `Awake()`: `_fpc = GetComponent<FirstPersonController>(); if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true); _interactAction = new InputAction("EconomyInteract", InputActionType.Button, "<Keyboard>/e"); _restartAction = new InputAction("EconomyRestart", InputActionType.Button, "<Keyboard>/r");`
    - `OnEnable()`: ถ้า `IsSpawned && IsOwner` → `EnableActions();`
    - `OnNetworkSpawn()`: `enabled = IsOwner; if (IsOwner) EnableActions();` (remote copy ถูกปิด component ทั้งหมด)
    - `OnDisable()`: `DisableActions(); CurrentPrompt = EconomyPrompt.None; PushPrompt();`
    - `OnDestroy()`: `DisableActions();` dispose `_interactAction` และ `_restartAction` (set null) แล้ว `base.OnDestroy();`
    - `public void Bind(EconomyManager economy)` — `_economy = economy;` · `public void Unbind()` — `_economy = null; CurrentPrompt = EconomyPrompt.None; PushPrompt();`
    - `public EconomyPrompt EvaluatePrompt()` — raycast + resolve ณ ตอนนั้น เก็บลง `CurrentPrompt` คืนค่า (ไม่แตะ HUD/ไม่เช็ค cursor):
      - ถ้า `_economy == null || !_economy.IsSpawned || playerCamera == null || !playerCamera.gameObject.activeInHierarchy` → `EconomyPrompt.None`
      - ไม่งั้น `Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);` รวบทุก hit ด้วย `Physics.RaycastNonAlloc(ray, _hitBuffer, InteractRange, ~0, QueryTriggerInteraction.Ignore)` (`HitBufferSize = 16`, buffer เป็น field เดียวกับ pattern ของ `FarmInteractor`), ข้าม collider ที่เป็นของตัวเอง (`IsOwnCollider` — `candidate.transform == transform || candidate.transform.IsChildOf(transform)`), เลือก collider ที่ใกล้สุด; ถ้าไม่มี → None; `EconomyStationView view = nearest.GetComponentInParent<EconomyStationView>();` ถ้า `view == null || view.Kind == EconomyStationKind.None` → None; ไม่งั้น `prompt = EconomyRules.ResolvePrompt(view.Kind, _economy.Money, _economy.RiceStock, _economy.CurrentTax, _economy.RoundPaid, _economy.Debt, _economy.IsGameOver);`
    - `public bool TryInteract()` — `EconomyPrompt prompt = EvaluatePrompt(); if (!prompt.IsActionable || _economy == null) return false; _economy.RequestInteract(prompt.Station); return true;`
    - `public EconomyPrompt RefreshPrompt()` — ถ้า `!IsSpawned || !IsOwner` → `EconomyPrompt.None`; ถ้า `_economy == null || !_economy.IsSpawned` → `_economy = FindSpawnedEconomy();`; ถ้า `_hud == null` → `_hud = FindFirstObjectByType<EconomyHud>();`; `EconomyPrompt prompt = EvaluatePrompt(); PushPrompt(); return prompt;`
    - `Update()`: ถ้า `!IsSpawned || !IsOwner` return; ถ้า `!_actionsEnabled` → `EnableActions();`; ถ้า `_hud == null` → `_hud = FindFirstObjectByType<EconomyHud>();`; **restart (ก่อนเช็ค cursor):** ถ้า `IsServer && _economy != null && _economy.IsSpawned && _economy.IsGameOver && _restartAction != null && _restartAction.WasPressedThisFrame()` → `_economy.ServerRestartRun();`; ถ้า `!CursorAllowsInteraction` → `CurrentPrompt = EconomyPrompt.None; PushPrompt(); return;`; `EconomyPrompt prompt = RefreshPrompt();` ถ้า `prompt.IsActionable && _interactAction != null && _interactAction.WasPressedThisFrame() && _economy != null` → `_economy.RequestInteract(prompt.Station);`
    - `private void PushPrompt()` — `if (_hud != null) _hud.SetPrompt(CurrentPrompt.Text ?? string.Empty);`
    - `EnableActions()`/`DisableActions()` — guard `_actionsEnabled` + null actions; enable/disable ทั้ง `_interactAction` และ `_restartAction`
    - `private EconomyManager FindSpawnedEconomy()` — วน `FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)` คืนตัวแรกที่ `candidate.IsSpawned && candidate.NetworkManager == NetworkManager`; ไม่เจอคืน null
  - prefab `Assets/Resources/Network/NetworkPlayer.prefab` — เพิ่ม component `EconomyInteractor` บน root (ของเดิมทุกอย่างเหมือนเดิม รวม `FarmInteractor`) โดย `playerCamera` ชี้ไปที่ `Camera` ของ `Main Camera`
  - Editor: `NetworkPlayerPrefabBuilder.Build()` — เพิ่มหลังบล็อก `FarmInteractor` (`interactorSo.ApplyModifiedPropertiesWithoutUndo();`) และก่อน `camGo.SetActive(false);`:
```csharp
EconomyInteractor economyInteractor = root.AddComponent<EconomyInteractor>();
var economyInteractorSo = new SerializedObject(economyInteractor);
economyInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
economyInteractorSo.ApplyModifiedPropertiesWithoutUndo();
```

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/EconomyInteractorTests.cs`**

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
    public class EconomyInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47905;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private GameObject _obstacleGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private EconomyInteractor _interactor;
        private EconomyStationView _station;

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

        private void StartHost(int startingMoney = EconomyRules.StartingMoney)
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

            _stationGo = new GameObject("TestStation");
            _stationGo.transform.position = Vector3.zero;
            BoxCollider stationCollider = _stationGo.AddComponent<BoxCollider>();
            stationCollider.center = new Vector3(0f, 0.8f, 0f);
            stationCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            _station = _stationGo.AddComponent<EconomyStationView>();
            _station.Configure(EconomyStationKind.SeedShop);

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
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null) _interactor = _player.GetComponent<EconomyInteractor>();
                if (_player == null || _interactor == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "EconomyInteractor missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction, 3f);
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_obstacleGo != null) UnityEngine.Object.Destroy(_obstacleGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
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
            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(8, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Interact_SeedShop_BuysSeeds_ThroughCameraRaycast()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f); // look down at the station
            yield return null;

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "Camera raycast must hit the station collider.");
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);
            Assert.AreEqual(EconomyActionResult.Ok, prompt.Status);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(12, _farm.SeedStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(16, _farm.SeedStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, prompt.Status);
            Assert.AreEqual("Seed stall: Not enough money (need 20)", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(16, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator PressE_LookingAtSeedShop_BuysSeedsThroughInput()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.Station == EconomyStationKind.SeedShop, 3f);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _economy.Money == 20 && _farm.SeedStock == 12, 3f);
            Release(_keyboard.eKey);
            yield return null;
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(12, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Interact_RiceBuyer_SellsAllRice()
        {
            StartHost();
            yield return WaitForPlayer();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> 4 rice
            Assert.AreEqual(4, _farm.RiceStock);

            _station.Configure(EconomyStationKind.RiceBuyer);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(EconomyStationKind.RiceBuyer, prompt.Station);
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.AreEqual(80, _economy.Money);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.NoRice, prompt.Status);
            Assert.AreEqual("Rice buyer: No rice to sell", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator Interact_TaxCollector_PaysTax()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(EconomyStationKind.TaxCollector);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(EconomyStationKind.TaxCollector, prompt.Station);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, prompt.Status);
            Assert.AreEqual("Tax collector: Not enough money (need 100)", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Tax collector: [E] Pay 100", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);
            Assert.IsTrue(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Debt);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.NothingDue, prompt.Status);
            Assert.AreEqual("Tax collector: Nothing due", prompt.Text);
        }

        [UnityTest]
        public IEnumerator Interact_OutOfRange_ReturnsNone_AndRangeClamps()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 9f), 180f, 5f);
            yield return null;
            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "The station is ~9 m away, beyond the default 4 m range.");
            Assert.IsFalse(_interactor.TryInteract());

            _interactor.InteractRange = 11f;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);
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

            Camera cam = _player.GetComponentInChildren<Camera>(true);
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            Assert.IsTrue(Physics.Raycast(ray, out RaycastHit selfHit, 4f, ~0, QueryTriggerInteraction.Ignore));
            Assert.AreSame(_player.GetComponent<CharacterController>(), selfHit.collider, "Precondition: camera starts inside the local player's own capsule.");

            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget, "The local player's own CharacterController must never block the economy raycast.");
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);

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
        public IEnumerator RefreshPrompt_WritesPromptToHud_AndClearsWhenLookingAway()
        {
            var hudGo = new GameObject("EconomyHud");
            EconomyHud hud = hudGo.AddComponent<EconomyHud>();
            StartHost();
            yield return WaitForPlayer();
            hud.Bind(_economy);
            yield return null;

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", hud.PromptText);
            Assert.IsTrue(hud.IsPromptVisible);

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", hud.PromptText);
            Assert.IsFalse(hud.IsPromptVisible);
            UnityEngine.Object.Destroy(hudGo);
        }

        [UnityTest]
        public IEnumerator GameOver_BlocksInteract_AndHostPressR_RestartsRun()
        {
            StartHost(startingMoney: 0);
            yield return WaitForPlayer();
            _station.Configure(EconomyStationKind.SeedShop);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, _economy.GameOverReason);
            Assert.IsTrue(_farm.IsSeized);

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.GameOver, prompt.Status);
            Assert.AreEqual("Farm seized - game over", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);

            Press(_keyboard.eKey);
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsTrue(_economy.IsGameOver, "E must not do anything while the farm is seized.");

            Press(_keyboard.rKey);
            yield return WaitUntil(() => !_economy.IsGameOver, 3f);
            Release(_keyboard.rKey);
            yield return null;
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);

            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", prompt.Text);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'EconomyInteractor' / 'EconomyStationView' could not be found` (และ prefab ยังไม่มี component)

- [ ] **Step 3: เขียน `Assets/Scripts/Economy/EconomyStationView.cs` และ `Assets/Scripts/Economy/EconomyInteractor.cs`**

ทำตาม Interfaces/พฤติกรรมทุกข้อ (โครง `EconomyInteractor` ลอกจาก `FarmInteractor` — `using System;` ไม่จำเป็น, `using Unity.Netcode; using UnityEngine; using UnityEngine.InputSystem;`; raycast ต้องใช้ `RaycastNonAlloc` + ข้าม `IsOwnCollider` แบบเดียวกับ `FarmInteractor.EvaluatePrompt` เพราะกล้องผู้เล่นเริ่มอยู่ภายใน `CharacterController` ของตัวเอง) — คอมเมนต์หัวคลาสสั้น ๆ: owner-only, raycast จากกล้องในระยะ `InteractRange`, ส่งเจตนาผ่าน `EconomyManager.RequestInteract`, host กด R เพื่อ restart เมื่อเกมโอเวอร์

- [ ] **Step 4: แก้ `Assets/Editor/NetworkPlayerPrefabBuilder.cs`**

ใน `Build()` หลังบล็อก `FarmInteractor` (`interactorSo.ApplyModifiedPropertiesWithoutUndo();`) และก่อน `camGo.SetActive(false);` เพิ่ม:
```csharp
EconomyInteractor economyInteractor = root.AddComponent<EconomyInteractor>();
var economyInteractorSo = new SerializedObject(economyInteractor);
economyInteractorSo.FindProperty("playerCamera").objectReferenceValue = camGo.GetComponent<Camera>();
economyInteractorSo.ApplyModifiedPropertiesWithoutUndo();
```
เท่านั้น — ห้ามแก้บรรทัดอื่นในไฟล์นี้

- [ ] **Step 5: รัน builder (rebuild `NetworkPlayer.prefab`)**

ตรวจก่อนว่า Unity Editor ว่าง → เมนู **ChromaDemo > Network > Rebuild Network Player Prefab**
Expected: Console แสดง `[NetworkPlayerPrefabBuilder] Built Assets/Resources/Network/NetworkPlayer.prefab` ไม่มี error; เปิด prefab เห็น `FarmInteractor` + `EconomyInteractor` บน root, `playerCamera` ของทั้งคู่ชี้ `Main Camera`, `PrefabIdHash` ไม่เป็น 0

- [ ] **Step 6: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: PASS — `EconomyInteractorTests` 9 methods + ทุกเทสต์ก่อนหน้า (รวม `FarmInteractorTests`, `FarmSceneTests`, `NetworkPlayerTests`, `CoopHostPlayModeTests`, `Audio*`) — 0 failed

---

### Task 6: ต่อเข้าฉาก `Coop_Test` (สถานีเศรษฐกิจ + bootstrap + HUD) + ตรวจรับ 2 อินสแตนซ์

**Files:**
- Create: `Assets/Scripts/Economy/EconomyBootstrap.cs`
- Create: `Assets/Editor/EconomyAreaBuilder.cs`
- Modify: `Assets/Editor/CoopTestSceneBuilder.cs` (**เพิ่ม block เศรษฐกิจต่อท้าย block เสียงเท่านั้น — ห้ามแตะ/ลบ/สลับบรรทัดเสียงเดิม**)
- Generated by builders: `Assets/Materials/Economy/M_SeedStall.mat`, `M_RiceBuyer.mat`, `M_TaxCollector.mat`, `Assets/Scenes/Coop_Test.unity` (สร้างใหม่)
- Test: `Assets/Tests/PlayMode/EconomySceneTests.cs`

**Interfaces:**
- Consumes: `EconomyManager` (Task 3), `EconomyStationView` (Task 5: `Kind`, `Configure`), `EconomyHud` (Task 4), `EconomyInteractor` (Task 5), `EconomyManagerPrefabBuilder.PrefabPath`, `EconomyRules`, `FarmManager`/`FarmBootstrap`/`FarmHud`, `DayNightBootstrap`/`DayNightCycle`, `NetworkSession`, `CoopTestSceneBuilder`, `GameObject "AudioManager"`/`AudioBootstrap` (ของเพื่อนร่วมทีม — ห้ามแก้ แค่คงไว้)
- Produces:
  - `ChromaDemo.EconomyBootstrap : MonoBehaviour` (`[RequireComponent(typeof(NetworkManager))]`) — โครงเดียวกับ `FarmBootstrap`:
    - `[SerializeField] private NetworkManager networkManager;` · `[SerializeField] private GameObject economyPrefab;` · `[SerializeField] private EconomyHud hud;` (ชื่อ field ตรงสำหรับ `SerializedObject`: `networkManager`, `economyPrefab`, `hud`)
    - `public EconomyManager ActiveEconomy => _activeEconomy;` · `public EconomyHud Hud => hud;`
    - `public void Configure(GameObject prefab, EconomyHud hudTarget)` — ตั้ง `economyPrefab` + `hud`
    - `Awake()`: ensure `networkManager = GetComponent<NetworkManager>()` ถ้า null · `OnEnable()`: ensure networkManager; `networkManager.OnServerStarted += HandleServerStarted;` · `OnDisable()`: `-= HandleServerStarted; Unbind();`
    - `HandleServerStarted()` → `SpawnEconomy()`
    - `public EconomyManager SpawnEconomy()` — ถ้า `_activeEconomy != null` คืนตัวเดิม; ถ้า `economyPrefab == null || networkManager == null` คืน null; `NetworkObject prefabNetworkObject = economyPrefab.GetComponent<NetworkObject>()` null → null; spawn ผ่าน `networkManager.SpawnManager.InstantiateAndSpawn(prefabNetworkObject, ownerClientId: NetworkManager.ServerClientId, destroyWithScene: true)`; null → null; `spawned.name = "EconomyManager";` `EconomyManager economy = spawned.GetComponent<EconomyManager>()`; null → null; `SetActiveEconomy(economy); return economy;`
    - `Update()`: ถ้า `_activeEconomy != null && _activeEconomy.IsSpawned && _activeEconomy.NetworkManager == networkManager` return; หา `EconomyManager found` ใน `FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)` ที่ `candidate.IsSpawned && candidate.NetworkManager == networkManager`; ถ้าเจอ → `SetActiveEconomy(found); return;`; ถ้าไม่เจอและ `_bound` → `Unbind();`
    - `SetActiveEconomy(EconomyManager economy)`: `_activeEconomy = economy; _bound = true; if (hud != null) hud.Bind(economy);`
    - `Unbind()`: `_activeEconomy = null; if (!_bound) return; _bound = false; if (hud != null) hud.Unbind();`
  - Editor: `ChromaDemo.EditorTools.EconomyAreaBuilder` (`public static class`):
    - `public const string MaterialsDir = "Assets/Materials/Economy";` · `EconomyRootName = "Economy";` · `StationsParentName = "Stations";` · `StationWidth = 1.2f;` · `StationHeight = 1.4f;` · `StationDepth = 0.8f;`
    - `public static readonly EconomyStationKind[] StationOrder = { EconomyStationKind.SeedShop, EconomyStationKind.RiceBuyer, EconomyStationKind.TaxCollector };`
    - `public static Vector3 StationPosition(EconomyStationKind kind)` — `SeedShop` → `(-6.8f, 0f, -8.9f)`; `RiceBuyer` → `(-4.4f, 0f, -8.9f)`; `TaxCollector` → `(-2.0f, 0f, -8.9f)`; อื่น ๆ → `Vector3.zero` (เรียงชิดผนังใต้ x = -6.8/-4.4/-2.0 ก่อนถึงมุมแปลงนาที่ x = 1.4 — ไม่ทับจุดเกิด `PlayerSlots` slot 2 `(0, 0.05, -8.2)`, ไม่ทับลัง `Crate_SW_Tall`/`Crate_SW_Small` ที่ z ≈ -5.6/-4.4 หรือแปลงนา)
    - `public static EconomyStationView[] BuildStations()` — `Directory.CreateDirectory(MaterialsDir); AssetDatabase.Refresh();` สร้าง/อัปเดตวัสดุ 3 ตัว (URP/Lit fallback Standard; `_BaseColor`, `_Smoothness = 0.05f`, `_Metallic = 0f`, `EditorUtility.SetDirty`) → สร้าง `Economy` root + ลูก `Stations` → วน `StationOrder` สร้าง `Station_<kind>` (เช่น `Station_SeedShop`) ที่ `StationPosition(kind)`: `BoxCollider` center `(0, StationHeight * 0.5f, 0)` size `(StationWidth, StationHeight, StationDepth)`; ลูก `Body` primitive cube `localPosition (0, StationHeight * 0.5f, 0)`, `localScale (StationWidth, StationHeight, StationDepth)`, `DestroyImmediate(GetComponent<Collider>())`, `sharedMaterial` = วัสดุของสถานีนั้น; `EconomyStationView view = stationGo.AddComponent<EconomyStationView>(); view.Configure(kind);` (หรือตั้งผ่าน `SerializedObject` field `kind` — ต้องได้ค่าเดียวกัน) เก็บลง array คืนตามลำดับ `StationOrder`
    - วัสดุ `Assets/Materials/Economy/` (URP/Lit, create-or-update): `M_SeedStall.mat` `(0.30f, 0.62f, 0.35f)` · `M_RiceBuyer.mat` `(0.85f, 0.68f, 0.18f)` · `M_TaxCollector.mat` `(0.70f, 0.22f, 0.18f)`
  - ฉาก `Assets/Scenes/Coop_Test.unity` (สร้างใหม่):
    - GameObject root เพิ่ม: `Economy` (ลูก `Stations/Station_SeedShop`, `Station_RiceBuyer`, `Station_TaxCollector` — แต่ละตัวมี `BoxCollider` + `EconomyStationView` + ลูก `Body`), `EconomyHud` (`EconomyHud`)
    - บน GameObject `NetworkManager`: เพิ่ม `EconomyBootstrap` ผูก `networkManager` → NetworkManager, `economyPrefab` → prefab EconomyManager, `hud` → EconomyHud
    - `NetworkManager` ลงทะเบียน prefab เพิ่ม `EconomyManager.prefab` (`AddNetworkPrefab`)
    - ของเดิมทั้งหมด (Environment, Lighting, ConnectionMenu, DayNight*, Farm area/plots/bootstrap, **AudioManager/AudioDirector/AudioBootstrap + AudioNet prefab**, PlayerPrefab, ConnectionApproval, Build Settings `Coop_Test` index 0 + `Phase1_Test`) คงเดิมทุกบรรทัด

- [ ] **Step 1: เขียน failing tests `Assets/Tests/PlayMode/EconomySceneTests.cs`**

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
    public class EconomySceneTests
    {
        private const ushort TestPort = 47906;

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

        private static IEnumerator AdvanceNight(DayNightCycle cycle)
        {
            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(cycle.ServerEndNight());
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
        }

        [UnityTest]
        public IEnumerator Scene_HasEconomyWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            EconomyHud hud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            EconomyBootstrap bootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            Assert.IsNotNull(hud, "EconomyHud missing from Coop_Test.");
            Assert.IsNotNull(bootstrap, "EconomyBootstrap missing from Coop_Test.");
            Assert.IsNotNull(farmBootstrap, "FarmBootstrap must still be present in Coop_Test.");
            NetworkManager nm = bootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm, "EconomyBootstrap must sit on the NetworkManager object.");
            Assert.AreSame(nm, farmBootstrap.GetComponent<NetworkManager>());
            Assert.AreSame(hud, bootstrap.Hud);

            string[] names = { "SeedShop", "RiceBuyer", "TaxCollector" };
            EconomyStationKind[] kinds = { EconomyStationKind.SeedShop, EconomyStationKind.RiceBuyer, EconomyStationKind.TaxCollector };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject stationGo = GameObject.Find("Economy/Stations/Station_" + names[i]);
                Assert.IsNotNull(stationGo, "Missing Economy/Stations/Station_" + names[i]);
                EconomyStationView view = stationGo.GetComponent<EconomyStationView>();
                Assert.IsNotNull(view, "Station_" + names[i] + " needs EconomyStationView for raycast interaction.");
                Assert.AreEqual(kinds[i], view.Kind);
                Assert.IsNotNull(stationGo.GetComponent<BoxCollider>(), "Each station needs a BoxCollider for the FPS raycast.");
            }

            Canvas canvas = hud.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "Economy HUD must stay hidden before a host starts.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>(), "EconomyManager must only exist after hosting starts.");

            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<EconomyInteractor>(), "NetworkPlayer prefab must carry EconomyInteractor.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<FarmInteractor>(), "NetworkPlayer prefab must keep FarmInteractor.");
            bool economyPrefabRegistered = false;
            bool farmPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<EconomyManager>() != null) economyPrefabRegistered = true;
                if (entry.Prefab != null && entry.Prefab.GetComponent<FarmManager>() != null) farmPrefabRegistered = true;
            }

            Assert.IsTrue(economyPrefabRegistered, "EconomyManager prefab must be registered on NetworkManager.");
            Assert.IsTrue(farmPrefabRegistered, "FarmManager prefab must stay registered on NetworkManager.");

            // Teammate audio wiring (block in CoopTestSceneBuilder) must survive the scene rebuild.
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsEconomy_ShopFlowWithFarm_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            FarmHud farmHud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            EconomyHud economyHud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            DayNightBootstrap dayBootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            Assert.IsNotNull(farmHud);
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(economyHud);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(dayBootstrap);
            NetworkManager nm = economyBootstrap.GetComponent<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned, 5f);
            FarmManager farm = farmBootstrap.ActiveFarm;
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            yield return WaitUntil(() => economy.BoundFarm == farm && economy.BoundCycle == cycle, 3f);
            yield return null;

            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(100, economy.CurrentTax);
            Assert.AreEqual(3, economy.DueDay);
            Assert.AreEqual(0, farm.SeedStock, "The scene farm starts without free seeds.");
            Assert.AreEqual(0, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);

            Canvas canvas = economyHud.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Text moneyText = GameObject.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = GameObject.Find("EconomyCanvas/EconomyPanel/DebtText").GetComponent<Text>();
            Text taxText = GameObject.Find("EconomyCanvas/EconomyPanel/TaxText").GetComponent<Text>();
            Text specialText = GameObject.Find("EconomyCanvas/EconomyPanel/SpecialText").GetComponent<Text>();
            Text seedsText = GameObject.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>();
            Text riceText = GameObject.Find("FarmCanvas/FarmStockPanel/RiceText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);
            Assert.AreEqual("Special: 0", specialText.text);
            Assert.AreEqual("Seeds: 0", seedsText.text);
            Assert.AreEqual("Rice: 0", riceText.text);

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds());
            yield return null;
            Assert.AreEqual(20, economy.Money);
            Assert.AreEqual(4, farm.SeedStock);
            Assert.AreEqual("Money: 20", moneyText.text);
            Assert.AreEqual("Seeds: 4", seedsText.text);

            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            yield return AdvanceNight(cycle); // Day 2 -> plot 0 ripens
            Assert.AreEqual(2, cycle.DayNumber);
            Assert.AreEqual(3, farm.SeedStock, "No free seed top-up at the start of the new day.");
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // harvest -> 4 rice
            yield return null;
            Assert.AreEqual(4, farm.RiceStock);
            Assert.AreEqual("Rice: 4", riceText.text);

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerSellRice());
            yield return null;
            Assert.AreEqual(0, farm.RiceStock);
            Assert.AreEqual(60, economy.Money);
            Assert.AreEqual("Money: 60", moneyText.text);
            Assert.AreEqual("Rice: 0", riceText.text);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "Economy HUD must hide after the host leaves.");
            Assert.IsNull(economyBootstrap.ActiveEconomy);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
            Assert.IsFalse(farmHud.transform.Find("FarmCanvas").GetComponent<Canvas>().enabled);
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_TaxSettlesOnDueDay_AndSpecialMoneySurvivesNight()
        {
            yield return LoadCoopScene();
            EconomyHud economyHud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            DayNightBootstrap dayBootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            Assert.IsNotNull(economyHud);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(dayBootstrap);
            NetworkManager nm = economyBootstrap.GetComponent<NetworkManager>();
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned, 5f);
            FarmManager farm = farmBootstrap.ActiveFarm;
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            yield return WaitUntil(() => economy.BoundFarm == farm && economy.BoundCycle == cycle, 3f);
            yield return null;

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddMoney(60));
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddSpecialMoney(30));
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(30, economy.SpecialMoney);

            yield return AdvanceNight(cycle); // Day 2
            Assert.AreEqual(2, cycle.DayNumber);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(0, economy.Debt);

            yield return AdvanceNight(cycle); // Day 3
            Assert.AreEqual(3, cycle.DayNumber);
            Assert.AreEqual(1, economy.Round, "Day 3 is the due day itself: the tax settles only after it ends.");
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(0, economy.Debt);

            yield return AdvanceNight(cycle); // Day 4 -> settle round 1
            Assert.AreEqual(4, cycle.DayNumber);
            Assert.AreEqual(2, economy.Round);
            Assert.AreEqual(220, economy.CurrentTax);
            Assert.AreEqual(6, economy.DueDay);
            Assert.IsFalse(economy.RoundPaid);
            Assert.AreEqual(0, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.OverdueRounds);
            Assert.IsFalse(economy.IsGameOver);
            Assert.AreEqual(30, economy.SpecialMoney, "Special money survives the night and the tax settlement.");

            Text moneyText = GameObject.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = GameObject.Find("EconomyCanvas/EconomyPanel/DebtText").GetComponent<Text>();
            Text taxText = GameObject.Find("EconomyCanvas/EconomyPanel/TaxText").GetComponent<Text>();
            Text specialText = GameObject.Find("EconomyCanvas/EconomyPanel/SpecialText").GetComponent<Text>();
            Assert.AreEqual("Money: 0", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 220 (due Day 6)", taxText.text);
            Assert.AreEqual("Special: 30", specialText.text);

            yield return StopHost(session, nm);
        }
    }
}
```

- [ ] **Step 2: รัน tests เพื่อยืนยันว่า fail**

Run: Test Runner > PlayMode > Run All
Expected: compile error — `The type or namespace name 'EconomyBootstrap' could not be found`

- [ ] **Step 3: เขียน `EconomyBootstrap.cs`, `EconomyAreaBuilder.cs` และแก้ `CoopTestSceneBuilder.cs`**

- `EconomyBootstrap.cs` — ตาม Interfaces (โครงเดียวกับ `FarmBootstrap` เปลี่ยนเป็น `EconomyManager` + ผูก `hud` ตัวเดียว)
- `EconomyAreaBuilder.cs` (`namespace ChromaDemo.EditorTools`, `using System.IO; using UnityEditor; using UnityEngine;`) — ตาม Interfaces; ใช้ helper `CreateOrUpdateMaterial` และ `CreateChildCube` แบบเดียวกับ `FarmAreaBuilder` (destroy collider ของลูก, `sharedMaterial`)
- `CoopTestSceneBuilder.cs` — **ก่อนแก้ให้เปิดไฟล์อ่านยืนยันว่า block เสียง (`AudioManager`/`AudioDirector`/`AudioBootstrap`) ยังอยู่เหมือนเดิม; ห้ามลบ/แก้/ย้ายบรรทัดใด ๆ ที่มีอยู่ — ทำเฉพาะแทรก 3 จุดด้านล่าง:**
  1. หลังบล็อกโหลด `farmPrefab` (บรรทัด `}` ปิด `if (farmPrefab == null)`) แทรก:
```csharp
            GameObject economyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EconomyManagerPrefabBuilder.PrefabPath);
            if (economyPrefab == null)
            {
                economyPrefab = EconomyManagerPrefabBuilder.Build();
            }
```
  2. หลังบรรทัด `networkManager.AddNetworkPrefab(farmPrefab);` แทรก:
```csharp
            networkManager.AddNetworkPrefab(economyPrefab);
```
  3. หลัง `audioBootstrapSo.ApplyModifiedPropertiesWithoutUndo();` (บรรทัดสุดท้ายของ block เสียง) และก่อน `EditorSceneManager.MarkSceneDirty(scene);` แทรก:
```csharp
            EconomyAreaBuilder.BuildStations();
            var economyHudGo = new GameObject("EconomyHud");
            EconomyHud economyHud = economyHudGo.AddComponent<EconomyHud>();
            EconomyBootstrap economyBootstrap = networkManagerGo.AddComponent<EconomyBootstrap>();
            var economyBootstrapSo = new SerializedObject(economyBootstrap);
            economyBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            economyBootstrapSo.FindProperty("economyPrefab").objectReferenceValue = economyPrefab;
            economyBootstrapSo.FindProperty("hud").objectReferenceValue = economyHud;
            economyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();
```
  ห้ามแก้บรรทัดอื่น (โดยเฉพาะ `audioManagerGo`/`audioDirectorGo`/`audioBootstrap`/`audioNetPrefab` ทั้งหมด, คำสั่งบันทึกฉาก/`RegisterSceneInBuildSettings()`/log เดิม)

- [ ] **Step 4: รัน builder (rebuild ฉาก `Coop_Test`)**

ตรวจก่อนว่า Unity Editor ว่าง (หยุด Play แล้ว, ฉากไม่ dirty) → เมนู **ChromaDemo > Coop > Rebuild Coop_Test Scene**
Expected: Console แสดง `[CoopTestSceneBuilder] Built Assets/Scenes/Coop_Test.unity` ไม่มี error; เปิดฉาก `Coop_Test` เห็นใน Hierarchy: `Environment`, `Lighting`, `Farm` (ลูก `Plots/Plot_0..Plot_7`), `Economy` (ลูก `Stations/Station_SeedShop`, `Station_RiceBuyer`, `Station_TaxCollector`), `FarmHud`, `EconomyHud`, `NetworkManager` (มี `DayNightBootstrap` + `FarmBootstrap` + `EconomyBootstrap` + `AudioBootstrap` และ `NetworkConfig.Prefabs` มี `FarmManager` + `EconomyManager` + `AudioNet`), `ConnectionMenu`, `DayNightHud`, `DayNightBell`, `DayNightAtmosphere`, `AudioManager`, `AudioDirector`; ไม่มี `FarmManager`/`EconomyManager` ในฉาก (จะเกิดตอนกด Host); ไฟล์วัสดุ `Assets/Materials/Economy/*.mat` 3 ไฟล์ถูกสร้าง

- [ ] **Step 5: รัน tests เพื่อยืนยันว่าผ่าน**

Run: Test Runner > PlayMode > Run All
Expected: **passed ทั้งหมด 0 failed** — `EconomySceneTests` 3 methods + ทุกเทสต์ของ Task 1–5 (49 test methods ใหม่) + เทสต์เดิมทั้งหมดของ Plan 1/2/3 และ Audio ทั้งหมด (โดยเฉพาะ `FarmSceneTests`, `DayNightSceneTests`, `CoopSceneTests`, `CoopHostPlayModeTests`, `NetworkPlayerTests`, `AudioSceneTests`, `AudioNetTests` ต้องผ่านเหมือนเดิม)

- [ ] **Step 6: ตรวจรับด้วยมือ — 2 อินสแตนซ์ (host Editor + client Windows build)**

1. ตรวจว่า Unity Editor ว่าง → build Windows ใหม่: **File > Build Profiles > Windows > Build** ไปที่ `Builds/Windows/MidnightHarvest.exe` (`Coop_Test` เป็นฉาก index 0 — ต้อง rebuild เพราะ prefab/ฉาก/สคริปต์เปลี่ยน)
2. เปิดฉาก `Coop_Test` ใน Editor กด **Play** → คลิก **Host** (พอร์ต 7777) → HUD มุมขวาบน: ใต้กล่อง Day/Phase คือ `Seeds: 0` / `Fertilizer: 0` / `Rice: 0` และใต้ลงมาคือ `Money: 40` / `Debt: 0` / `Tax: 100 (due Day 3)` / `Special: 0` → เดินไปมุมใต้-ตะวันตกของห้อง (ผนังใต้ทางซ้ายของแปลงนา) เห็นสถานี 3 กล่องเรียงกัน: เขียว (`SeedShop`), ทอง (`RiceBuyer`), แดง (`TaxCollector`)
3. มองที่กล่องเขียว → ด้านล่างกลางจอขึ้น `Seed stall: [E] Buy 4 seeds (20)` → กด **E** → `Money: 20`, `Seeds: 4`; กด **E** อีกครั้ง → `Money: 0`, `Seeds: 8`; มองอีกครั้ง → `Seed stall: Not enough money (need 20)` กด E ไม่มีผล
4. หว่าน+รดน้ำแปลง 1 (กด E 2 ครั้ง), รอจบกลางวัน (3:30) เข้า `NIGHT` → ที่ host คลิกขวาที่ `DayNightCycle` → **DEV: End Night (placeholder - Plan 6 replaces)** → `Day 2`: ต้นสุก → เก็บ (E) → `Rice: 4` → มองกล่องทอง → `Rice buyer: [E] Sell 4 rice (+40)` → กด **E** → `Rice: 0`, `Money: 40`
5. มองกล่องแดง → `Tax collector: Not enough money (need 100)` → เก็บข้าวขายเพิ่มหรือรอจบวันที่ 3: เดินหน้าจน `Day 4` (ผ่าน DEV: End Night 3 ครั้ง) → ภาษีรอบ 1 ถูกหักอัตโนมัติ: ถ้ามีเงิน 100 → `Money: 0`, `Debt: 0`, `Tax: 220 (due Day 6)`; ถ้าเงินไม่ครบ → `Debt: 75` (ขาด 60 + ดอก 25%) และ `Tax: 220 (due Day 6)` — ทั้งสองหน้าต่างเห็นค่าตรงกัน
6. ปล่อยค้างจนถึงวันกำหนดหลายรอบเพื่อดูเกมโอเวอร์: `Day 7` → หนี้ 369, `Day 10` → หนี้ 962 เกิน 3 รอบ (`Tax overdue`) → จอขึ้นแผงแดง `GAME OVER - Farm seized (tax overdue)` + `Host press [R] to restart` ทั้งสองหน้าต่าง; มองแปลงนา → `Farm seized - game over` กด E ไม่มีผล; ที่ host กด **R** → หนี้/รอบรีเซ็ตเป็น `Money: 40` / `Debt: 0` / `Tax: 100 (due Day <วันที่รีสตาร์ต + 2>)` (วันครบกำหนดนับใหม่ 3 วันจากวันที่รีสตาร์ต), แปลงนาว่าง, `Seeds: 0` และเล่นต่อได้ — client เห็นรีเซ็ตตาม
7. เปิด `MidnightHarvest.exe` → Address `127.0.0.1` พอร์ต `7777` → **Join** → ทั้งสองหน้าต่างเห็น HUD เศรษฐกิจ/สต็อกตรงกัน; host ซื้อเมล็ด → client เห็น `Money: 20`, `Seeds: 4`; client เดินไปมองกล่องทอง/แดงแล้วกด E → host เห็นเงิน/หนี้เปลี่ยนตาม; ตรวจว่าฝั่ง client ไม่มี prompt ซ้อนจากตัวละครของ host
8. ทดสอบ Esc: กด **Esc** ปลดล็อกเมาส์ → prompt เศรษฐกิจ/นา/สถานีหายไป, กด E ไม่มีผล; คลิกซ้ายล็อกเมาส์กลับ → prompt กลับมา
9. late-join: ให้ host อยู่ `NIGHT` หรือ Day 4 ที่มีหนี้/ภาษีรอบ 2 แล้วค่อยให้ client join → client ต้องเห็น `Money`/`Debt`/`Tax`/`Special` และสต็อกนา/แปลงตรงกับ host ทันที โดยไม่มีการ settle/รีเซ็ตซ้ำ
10. ตรวจว่าเสียงยังทำงานเหมือนเดิม (ไม่มี error ใน Console เกี่ยวกับ AudioManager/AudioBootstrap/AudioNet; `AudioSceneTests` ผ่าน)
11. กด **Esc** แล้วคลิก **Leave** ที่ host → `EconomyCanvas` และ `FarmCanvas` หายไปทั้งสองฝั่ง, ไม่มี `EconomyManager`/`FarmManager` ค้าง, ไม่มี error ใน Console; คลิก **Host** ใหม่ → เริ่ม `Money: 40`, `Debt: 0`, `Tax: 100 (due Day 3)`, `Special: 0`, `Seeds: 0` สะอาด

- [ ] **Step 7: ตรวจว่า Phase1 เดิมไม่เสีย**

Run: เปิดฉาก `Phase1_Test` กด Play 1 ครั้ง (หรือดูผลเทสต์เดิมใน Step 5)
Expected: ตัวละคร FPS เดิมเดิน/วิ่ง/กระโดด/มองได้เหมือนเดิม ไม่มี EconomyHud/EconomyManager/EconomyInteractor โผล่ในฉาก

- [ ] **Step 8: บันทึกผลลงในรายงาน (ไม่ต้อง commit — ไม่มี git)**

รายงาน: จำนวน test ที่ผ่าน/ล้มเหลว (คาด 0 failed, เทสต์เดิมทั้งหมด + 49 methods ใหม่), ผลตรวจ 2 อินสแตนซ์ (รวม late-join, Esc, เกมโอเวอร์+R, เสียง), ไฟล์ที่สร้าง/แก้ และบั๊กที่เจอ/แก้ (ถ้ามี)

---

## Self-Review (ตรวจก่อนส่ง)

- **Spec coverage:** GDD §5.1 "เงินปกติ: ได้จากการขายข้าว ... ใช้ซื้อเมล็ดพันธุ์ ... จ่ายภาษี (กองกลางทีม)" → `EconomyManager.ServerSellRice`/`ServerBuySeeds`/`ServerPayTax` + สถานี `RiceBuyer`/`SeedShop`/`TaxCollector` (Task 1, 3, 5, 6) + ปิด auto-supply (Task 2); §5.1 "เงินพิเศษ (ในดันเจี้ยน): กองกลางทีม, คงอยู่ข้ามคืน, ใช้ได้เฉพาะในดันเจี้ยน" → `_specialMoney`, `ServerAddSpecialMoney`, `ServerSpendSpecialMoney`, `ServerSetInDungeon`, `InDungeon` (Task 1, 3) + เทสต์ข้ามคืน/กติกา (Task 3, 6); §5.1 "ภาษี ทุก 3 วัน ยอด 100 → 220 → 400 → 700 → ... จ่ายไม่ครบเป็นหนี้ ทบดอกเบี้ย +25% หนี้เกินเพดาน/ค้าง N รอบ = เสียที่นา = จบเกม" → `EconomyRules.TaxAmountForRound`/`SettleRound`/`ApplyInterest`, `EconomyManager.ServerAdvanceDay`/`ServerPayTax`, `ServerSetSeized`, `ServerRestartRun` (Task 1, 2, 3); §5 "ทุก 3 วัน: ถึงกำหนดภาษี" + §5.2 วัน/คืน → ใช้ `DayNightCycle.PhaseChanged`/`DayNumber` เดิม (Task 3, 6); §4 "ฟาร์มเดียว เงินกองกลาง ภาษีเป้าร่วม" → เงิน/หนี้/ภาษีเป็น NetworkVariable เดียวบน `EconomyManager` ไม่มี wallet รายคน; §5.8 ทำคล่าว ๆ (primitive + วัสดุสีทึบ, ค่าแยกที่ `EconomyRules`) + §7 ตัวเลขที่ผู้ออกแบบเลือก → pin ใน `EconomyRules`/Global Constraints; "จุดต่อยอดกับ Plan 4" ของ Plan 3 (`RiceStock`, `ServerTakeRice`, `ServerAddSeeds`, ปิด `autoSupplySeeds/autoSupplyFertilizer`, `Harvested` event คงไว้) → Task 2 + `ServerSellRice`/`ServerBuySeeds` (Task 3); GDD §6 ของเดิม (FPS, Phase1_Test, เทสต์เดิม) → Task 2 Step 4/6, Task 6 Step 5/7
- **Step scan:** ทุก task มี failing tests (โค้ดเต็ม) → run fail → implement (signature/พฤติกรรม/ค่าตัวเลข/ข้อความ) → run pass; ส่วน body ที่เป็นอัลกอริทึม (layout ของ `EconomyHud`, raycast ของ `EconomyInteractor`, wiring ของ builder, `ServerAdvanceDay` loop) อธิบายเป็นข้อกำหนดชัดเจน ไม่เขียนโค้ด runtime ทั้งไฟล์; ข้าม commit ตามข้อจำกัด "ไม่มี git"; หมายเหตุให้ลบบรรทัด assertion เปล่าใน `EconomyManagerTaxTests` มีระบุใน Task 3 Step 4
- **Type consistency:** `EconomyStationKind`/`EconomyActionResult`/`GameOverReason`/`EconomyPrompt`/`TaxSettlement`/`EconomyRules` (Task 1) ถูกใช้ชื่อ/ลายเซ็นเดียวกันใน Task 2–6; `EconomyManager` properties/methods (`Money`, `Debt`, `SpecialMoney`, `Round`, `DueDay`, `RoundPaid`, `OverdueRounds`, `InDungeon`, `IsGameOver`, `GameOverReason`, `CurrentTax`, `RiceStock`, `BoundFarm`, `BoundCycle`, `DebtCeiling`, `MaxOverdueRounds`, `ConfigureServer`, `BindFarm`, `BindCycle`, `RequestInteract`, `ServerInteract`, `ServerBuySeeds`, `ServerSellRice`, `ServerPayTax`, `ServerAddMoney`, `ServerSpendMoney`, `ServerAddSpecialMoney`, `ServerSpendSpecialMoney`, `ServerSetInDungeon`, `ServerAdvanceDay`, `ServerRestartRun`, `TaxSettled`, `GameOverStarted`) ตรงกันระหว่าง Task 3, 4, 5, 6; `FarmManager` additions (`IsSeized`, `ServerSetSeized`, `ServerResetFarm`) ตรงกันระหว่าง Task 2 และ Task 3; `FarmRules.SeizedPromptText` ตรงกันระหว่าง Task 1/2; `EconomyStationView` (`Kind`, `Configure`) ตรงกันระหว่าง Task 5 และ Task 6; `EconomyHud` (`Bind`, `Unbind`, `SetPrompt`, `PromptText`, `IsPromptVisible`, `GameOverText`, `IsGameOverVisible`, `BoundEconomy`, `FormatMoney/FormatDebt/FormatTax/FormatSpecial`, ชื่อ constant) ตรงกันระหว่าง Task 4, 5, 6; ชื่อ UI `EconomyCanvas/EconomyPanel/{MoneyText,DebtText,TaxText,SpecialText}`, `EconomyCanvas/EconomyPromptPanel/PromptText`, `EconomyCanvas/GameOverPanel/GameOverText` ตรงกันใน `EconomyHud`, `EconomyHudTests`, `EconomyInteractorTests`, `EconomySceneTests`; `EconomyBootstrap` (`ActiveEconomy`, `Hud`, `Configure`, `SpawnEconomy`) ตรงกันระหว่าง Task 6 runtime/test/builder; field serialized `startingMoney/debtCeiling/maxOverdueRounds` ตรงกันระหว่าง `EconomyManager` และ `EconomyManagerPrefabBuilder`; field `networkManager/economyPrefab/hud` ตรงกันระหว่าง `EconomyBootstrap` และ `CoopTestSceneBuilder`; `PrefabPath = "Assets/Resources/Network/EconomyManager.prefab"` ตรงกับ `Resources.Load("Network/EconomyManager")`; `EconomyStationView.kind` ตรงกับ builder/tests; หมายเลขพอร์ตเทสต์ไม่ชนกัน (47901, 47902, 47903, 47904, 47905, 47906)
- **Review Focus:** ทั้ง 5 ข้อ (+ host restart/late join/ฉาก+เสียงเดิม) มีเทสต์อยู่ใน task ที่รับผิดชอบตามรายการด้านบนแล้ว (Task 1–6)
- **Proportion:** แผนยาวใกล้เคียง Plan 3 เพราะมีเทสต์โค้ดประกอบทุกไฟล์; runtime ใหม่ 7 ไฟล์ (`EconomyTypes`, `EconomyRules`, `EconomyManager`, `EconomyStationView`, `EconomyHud`, `EconomyInteractor`, `EconomyBootstrap`), editor ใหม่ 2 ไฟล์ (`EconomyManagerPrefabBuilder`, `EconomyAreaBuilder`), แก้ editor เดิม 3 ไฟล์ (`FarmManagerPrefabBuilder`, `NetworkPlayerPrefabBuilder`, `CoopTestSceneBuilder` — เฉพาะแทรก/เปลี่ยนค่าตามแผน), แก้ runtime เดิม 3 ไฟล์ในโฟลเดอร์ Farm (`FarmManager`, `FarmRules`, `FarmInteractor` เฉพาะ seized), แก้เทสต์เดิม 4 ไฟล์เฉพาะจุด, **ไม่แตะ `Assets/Scripts/Audio/*` และ `Assets/Editor/AudioNetPrefabBuilder.cs` เลย**
- **ความเสี่ยงที่ผู้ตรวจควรรู้:** (1) การซิงก์ NetworkVariable ไป client จริง (เงิน/หนี้/ภาษี/เกมโอเวอร์/HUD/station interact) พิสูจน์ด้วยมือ 2 อินสแตนซ์ (Task 6 Step 6) — PlayMode test ในโปรเซสเดียวทดสอบฝั่ง host ได้เหมือนแนว Plan 1/2/3 (2) การ rebuild `NetworkPlayer.prefab` (Task 5) และ `Coop_Test` (Task 6) ต้องทำหลัง Task 2 และต้องคง block เสียงใน `CoopTestSceneBuilder.cs` — `AudioSceneTests` และ `EconomySceneTests.Scene_HasEconomyWiring_WithoutHost` ช่วยจับถ้าทำหลุด (3) `FarmSceneTests`/`FarmHudTests`/`FarmInteractorTests`/`FarmManagerCycleTests` ถูกแก้เฉพาะจุดเพื่อรองรับ auto-supply ที่ปิด — `FarmManagerHostTests` ไม่ต้องแก้เพราะเรียก `ConfigureServer(..., true, true)` อยู่แล้ว (4) `EconomyInteractor` และ `FarmInteractor` ต่างฟังปุ่ม E พร้อมกันแต่ raycast คนละชนิด collider (แปลงนา vs สถานี) — ถ้าเพื่อนร่วมทีมยืนบังหน้ากล่อง/แปลงจะไม่ขึ้น prompt (ยอมรับได้สำหรับ greybox) (5) `EconomyRules.SettleRound` ใช้เลขจำนวนเต็มล้วนและปัดขึ้น `(debt * 125 + 99) / 100` — ตัวเลขในเทสต์ผูกกับสูตรนี้ (6) `DayNightCycle` ไม่ถูกแก้หรือรีเซ็ตตอน restart — วันยังเดินต่อและวันครบกำหนดภาษีรอบใหม่นับ 3 วันจากวันที่รีสตาร์ต (7) `EconomyManager` ต้อง spawn หลัง/พร้อม `FarmManager` และ `DayNightCycle` — ใช้ pattern หาเองใน `Update` + `EnsureFarm` แบบเดียวกับ Plan 3 จึงไม่ขึ้นกับลำดับ spawn
