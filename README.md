# Midnight Harvest (ChromaDemo)

> เกมยิงมุมมองบุคคลที่หนึ่ง เล่นร่วมกัน 1–4 คน — **กลางวันทำนา กลางคืนล่าดันเจี้ยน สู้กับภาษีราชาทุก 3 วัน**
> An extraction-looter FPS co-op game for 1–4 players: farm by day, loot the dungeon by night, pay the king's tax every 3 days.

![HUD กลางวัน](docs/screenshots/Hud_Day.png)

## ดาวน์โหลด / Download

➡️ ดูที่หน้า **[Releases](../../releases)** — ดาวน์โหลด `MidnightHarvest_PC_Final_*.zip` (Windows 64-bit, ~45 MB) แตกไฟล์แล้วรัน `MidnightHarvest.exe` ได้ทันที (ไม่ต้องติดตั้ง Unity)

## เกมนี้คืออะไร

- **กลางวัน (3:30 นาทีจริง):** หว่านเมล็ด → รดน้ำ → ใส่ปุ๋ย → เก็บข้าว → ขายเป็นเงิน · ซื้อเมล็ด/ไอเทม · คราฟต์ที่โต๊ะ WORKBENCH · จ่ายภาษีกับทหารหน้าปราสาท
- **กลางคืน (ไม่จับเวลา):** เสียงระฆัง → ทุกคนเข้าดันเจี้ยน 5 ชั้น เก็บ relic (ขายเป็นเงินพิเศษ) / ชิ้นส่วนมอน / ต่อสู้มอน 4 ชนิด (มีบอส) · ขึ้น stairs กลับชั้น 1 แล้วกด E ที่ Exit เพื่อกลับบ้าน
- **แรงขับ:** ภาษีทุก 3 วัน (100 → 220 → 400 → 700 → +500/รอบ) จ่ายไม่ครบกลายเป็นหนี้ทบ 25% · หนี้เกิน 1000 หรือค้าง 3 รอบ = โดนยึดนา (เกมโอเวอร์)
- **ตายในดันเจี้ยน:** เป็นร่างให้เพื่อนช่วยชุบ · ทุกคนตายพร้อมกัน = ไวป์ล้างเซฟ

### ฟีเจอร์หลัก

| ระบบ | รายละเอียด |
|---|---|
| ฟาร์ม | นา 11 แปลง (184 ช่อง): **Field 0** ฟรี 24 ช่อง (4×6) + **Field 1–10** ล็อก แปลงละ 16 ช่อง (4×4) ซื้อปลดล็อกทีละแปลง (120 → 660) · เริ่มเกมได้เมล็ดข้าว 10 เมล็ด |
| เศรษฐกิจ/ภาษี | เงินกองกลางทีม เริ่ม 40 · ข้าว 10/ฟ่อน · เงินพิเศษในดันเจี้ยนใช้ซื้อของ/ยาในดัน |
| ไอเทม/มานา | Water Sprayer, Storm Staff, Mana Root Ring + Charm 3 ชนิด (Passive/Active) · Mana Potion · น้ำหนัก ↔ Stamina · กระเป๋าอัปเกรดได้ |
| ดันเจี้ยน/มอน | 5 ชั้น (1–4 สุ่มห้อง, 5 บอส+แท่นราชวงศ์) · มอน 4 ชนิด: Mana Slime, Storm Bird, Water Crab, Royal Warden · relic 30/50/80/120/180 |
| คราฟต์ | WORKBENCH 6 สูตร: Mana Tonic, Charm 3 ชนิด, Compost 2 ชนิด |
| โหมดเล่น | SOLO หรือ COOP 1–4 คน (host + IP:7777 — LAN / Radmin VPN / port-forward UDP 7777) |
| เซฟ/โหลด | autosave ตอนกลางวัน + checkpoint Day→Night · Continue / New Game จาก Lobby |
| ฉาก | ลานบ้านเปิดโล่ง: ฟาร์ม, โรงนา, ร้านค้า, ปราสาท+ทหารเก็บภาษี, หมู่บ้าน+ตลาดรับข้าว, ป่า/เนิน/ท้องฟ้า day-night, ทางเดินหินเชื่อม|

## ปุ่มควบคุม

| ปุ่ม | การทำงาน |
|---|---|
| `WASD` / `Shift` / `Space` | เดิน / วิ่ง / กระโดด |
| เมาส์ | มองรอบตัว |
| `E` | โต้ตอบ (ร้าน/พ่อค้า/ทหาร/ช่องนา/โต๊ะงาน/stairs/Exit/เก็บของ) |
| คลิกซ้าย | ตี หรือใช้ไอเทมที่เลือก |
| `1` / `2` | เลือกไอเทมมือซ้าย/ขวา |
| `Q` | วนไอเทม · `F` ใช้ไอเทม · `G` ดื่ม Mana Potion |
| `Tab` | เปิด/ปิด Inventory (คลิกเลือกช่อง, ลากออกนอกหน้าต่าง = ทิ้งของ) |
| `Esc` | ปิดหน้าต่าง / ปลดล็อกเมาส์ |
| ปุ่ม Settings บน HUD | ตั้งค่าเสียง (Master/Music/Ambience/SFX/UI, Game Sound toggle) |

## ภาพหน้าจอ

| | |
|---|---|
| ![ลานกลางบ้าน](docs/screenshots/Final_01_Yard_Day.png) ลานกลางบ้าน + ทางเดินไปปราสาท | ![Field 0](docs/screenshots/Farm_Field0_24.png) Field 0 ฟรี 24 ช่อง |
| ![Field 1 ล็อก](docs/screenshots/Farm_Field1_Locked.png) Field 1–10 ล็อก (ซื้อปลดล็อกทีละแปลง) | ![ทางเดินไปปราสาท](docs/screenshots/Walkway_ToCastle.png) ทางเดินหินไปปราสาท |
| ![Inventory](docs/screenshots/Inventory_WithItems.png) Inventory (Tab) | ![Settings](docs/screenshots/Settings_InGame.png) Settings ในเกม |
| ![มอน](docs/screenshots/Monsters_05_Lineup.png) มอน 4 ชนิด | ![หมู่บ้าน](docs/screenshots/Village_RiceMarket_Integrated.png) หมู่บ้าน + ตลาดรับซื้อข้าว |
| ![Night](docs/screenshots/Hud_Night.png) คืนในดันเจี้ยน | ![Gate Night](docs/screenshots/Final_04_Gate_Night.png) ประตูปราสาทตอนกลางคืน |

## เล่นหลายคน (COOP)

1. ทุกคนใช้ build เวอร์ชันเดียวกัน
2. host: หน้าแรก → **COOP** → ตั้ง Port `7777` → **Create Room**
3. คนอื่น: **COOP** → ช่อง Address ใส่ IP ของ host (LAN: 192.168.x.x · Radmin VPN/Tailscale/ZeroTier: IP ของ adapter นั้น เช่น `26.x.x.x`) → Port `7777` → **Join**
4. host กด **Start** ใน lobby (สูงสุด 4 คน)
5. ถ้า Join ไม่ติด: อนุญาต `MidnightHarvest.exe` ผ่าน Windows Firewall (Private/Public) หรือ forward UDP 7777

## สำหรับนักพัฒนา (Develop from source)

- **Unity 6000.3.30f1 + URP** (Windows 64-bit)
- เปิดโฟลเดอร์นี้ด้วย Unity Hub → เปิดฉาก `Assets/Scenes/Coop_Test.unity`
- Menus: `ChromaDemo/...` สำหรับ builder ต่าง ๆ (ฉาก/อาร์ต/ฟาร์ม/มอน/ดันเจี้ยน)
- PlayMode tests: `Assets/Tests/PlayMode` (628 tests)
- เอกสาร: [docs/](docs/) — `CREDITS.md`, `SceneEditingGuide.md`, `SoundDesignDoc.md`, `ChromaDemo-Game-Summary-2026-12-18.pdf` (สรุปเกมสั้น ๆ) และ `ChromaDemo-Game-Summary-2026-12-18.pptx` (สไลด์)

### ⚠️ Third-party assets (สำคัญ)

โปรเจกต์ใช้ **Environment Pack: Free Forest Sample (Supercyan)** จาก Unity Asset Store (ฟรี) สำหรับต้นไม้/หิน/เห็ด/ป้ายในโซนป่า
ตามเงื่อนไข Unity Asset Store EULA **ไฟล์ดิบของแพ็กไม่ได้ถูกอัปโหลดไว้ใน repo นี้** (`Assets/Supercyan Free Forest Sample/` ถูก ignore) — ถ้า clone โปรเจกต์ไปแล้วอยากให้ต้นไม้แสดงผล ให้ import แพ็กฟรีนี้จาก Asset Store เข้าโปรเจกต์ (ดูรายละเอียดใน [docs/CREDITS.md](docs/CREDITS.md))
build ที่ปล่อยในหน้า Releases เป็น build ของเกมตามเงื่อนไขของแพ็ก

### สิ่งที่ถูก ignore

`Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/`, `Backups/`, `Screenshots/`, `AudioPreview/`, `TestResults/`, `Assets/Supercyan Free Forest Sample/`

## License

โค้ดของโปรเจกต์นี้อยู่ภายใต้ **[MIT License](LICENSE)** — ใช้/แก้/ต่อยอดได้ (ดูเงื่อนไขในไฟล์)
ยกเว้น third-party assets (เช่น Supercyan Forest pack) ที่อยู่ภายใต้เงื่อนไขของเจ้าของเดิม

## Credits

- ดีไซน์/โปรแกรม/อาร์ต/เสียง: ทีมพัฒนา Midnight Harvest (Cindy · Dr.animal · lusiO · Belon musk) — ดู [docs/CREDITS.md](docs/CREDITS.md)
- Forest environment pack: Supercyan (Unity Asset Store)
- ฟอนต์/ไอคอน/UI/เสียงในเกม: สร้างแบบ procedural ภายในโปรเจกต์
