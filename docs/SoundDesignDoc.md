# Midnight Harvest (ChromaDemo) — Sound Design Document

| | |
|---|---|
| เวอร์ชัน | 0.1 (ร่างเพื่อตรวจ) |
| วันที่ | 2026-12-15 |
| ผู้ร่าง | lusiO (บทบาท sound) |
| สถานะ | รอตรวจจากเจ้าของเกม / หัวหน้าทีม — ยังไม่ผูกกับโค้ดใด ๆ |
| ขอบเขต | ออกแบบเสียงทั้งเกม + สถาปัตยกรรมระบบเสียงใน Unity + ลำดับลงมือแบบเป็นเฟส (Phase A/B/C) |
| อ้างอิง | `docs/superpowers/specs/2026-12-14-chromademo-design-v2.md` (GDD), แผน 1–3 (`docs/superpowers/plans/`) |

---

## 1. บทสรุปผู้บริหาร

เกม **Midnight Harvest** มีสองอารมณ์ที่ตัดกันชัด: **กลางวันทำนาอบอุ่นน่ารัก** และ **กลางคืนลงดันเจี้ยนมืด ตลกปนขนลุก** ภายใต้แรงกดดันเรื่องภาษีทุก 3 วัน เสียงจึงต้องทำงาน 3 อย่างพร้อมกัน:

1. **บอกเวลาและจังหวะ** — ระฆังเลิกนา / กระดิ่งเช้า / เสียงเตือนภาษี (ต่อยอดจาก `BellTone.cs` ที่มีอยู่)
2. **ป้อนผลป้อนกลับ (feedback) ให้ทุกการกระทำ** — หว่าน รดน้ำ ใส่ปุ๋ย เก็บเกี่ยว เดิน วิ่ง กระโดด เก็บไอเทม ต่อสู้
3. **สร้างบรรยากาศสองโลก** — ambience กลางวัน/กลางคืน/ดันเจี้ยน ที่เปลี่ยนตาม `DayNightCycle.PhaseChanged`

ข้อจำกัดจริงตอนนี้: โปรเจกต์ยัง **ไม่มีไฟล์เสียงภายนอกเลย** (0 ไฟล์) ไม่มี AudioMixer และเพิ่ม package ใหม่ไม่ได้ เอกสารนี้จึงยึดแนวทาง **procedural-first**: ทุกเสียง P0 (และเกือบทั้งหมดของ P1) สังเคราะห์จากโค้ดด้วย `AudioClip.Create` แบบเดียวกับ `BellTone.cs` ทำให้ส่งมอบได้ทันทีโดยไม่ต้องรอไฟล์เสียง และออกแบบให้ **สลับเป็นไฟล์เสียงจริงทีหลังได้โดยไม่แก้โค้ดที่เรียกใช้** (ผ่าน `SfxId` + catalog)

---

## 2. โทนเสียงและเอกลักษณ์เสียง

### 2.1 โทนต่อช่วงเวลา

| ช่วง | อารมณ์หลัก | วัสดุเสียง | ตัวอย่าง |
|---|---|---|---|
| **กลางวัน (ฟาร์ม/บ้าน)** | อบอุ่น สดใส น่ารัก แบบเกมฟาร์ม | ไม้ ใบไม้ น้ำ เครื่องดนตรี acoustic เบา ๆ (kalimba, ukulele, ขลุ่ยไม้) | ลมพัดข้าว นกร้อง น้ำไหล เสียงมือหว่านเมล็ด เสียงตุ้บเบา ๆ ตอนเก็บเกี่ยว |
| **กลางคืน (ดันเจี้ยน)** | มืด ตึงเครียด แต่มีมุกตลกปนสยองแบบ REPO | drone ต่ำ + เสียงสะท้อนไกล, accent เพี้ยน ๆ ตลก (music box ผิดคีย์, เสียงสควีก, kazoo sting) | เสียงพื้นดันเจี้ยนครางเบา ๆ หยดน้ำ เสียงฝีเท้าบนหิน มอนส่งเสียง "วุ้ย" ตลกตอนโจมตี |
| **ช่วงบีบภาษี** | กดดัน กำลังจะหมดเวลา | เสียงระฆังหนัก ๆ จังหวะเคาะเตือน, ดนตรี underscore ตึง ๆ | ระฆังเตือนต้นวันก่อนครบกำหนด, เสียง tick นับถอยหลังช่วง 10 วิท้ายวัน |

### 2.2 เสาหลักเอกลักษณ์เสียง (Sound Pillars)

1. **"ระฆังคู่ G4 → C5" คือ audio logo ของเกม**
   - ระฆังเลิกนา = **392 Hz (G4)** ยาว 2.0 วิ (`BellTone.NightBellFrequency`)
   - กระดิ่งเช้า = **523.25 Hz (C5)** ยาว 1.2 วิ (`BellTone.DawnChimeFrequency`)
   - ทั้งสองเสียงห่างกันเป็น **perfect fourth** — ใช้ motif นี้ซ้ำในเสียงระฆังเตือนภาษี, UI แจ้งเตือน, ตอนจบซ่อน เพื่อให้ผู้เล่นจำได้ว่า "นี่คือเสียงของ Midnight Harvest"
2. **กลางวันฟังดู "เล่นสด/ธรรมชาติ" — กลางคืนฟังดู "สังเคราะห์/ผิดธรรมชาติเล็กน้อย"**
   - กลางวัน: transient นุ่ม, noise กรองต่ำ, pitch variation กว้าง (±6–10%) ให้ไม่ซ้ำ
   - กลางคืน: partial แบบ inharmonic, detune, echo/reverb ยาว, pitch แคบแต่มี wobble
3. **ตลกกับขนลุกต้องได้ยินพร้อมกัน** — เสียงอันตราย (heartbeat, drone) เป็นชั้นพื้นหลัง ส่วนเสียงตลก (squeak, boing, kazoo) เป็น transient สั้น ๆ ที่ดังชัดกว่า ไม่ผสมจนกลืนกัน

### 2.3 หลักการออกแบบ

- **Clarity over realism** — greybox ใช้ primitive ผู้เล่นแยกเสียงแต่ละการกระทำได้จากเสียงอย่างเดียว
- **สั้น กระชับ ไม่ล้าสมัย** — SFX ประกอบ actions ยาว 0.1–0.8 วิ; loop ไม่มีคลื่นไตเติ้ลที่ทำให้เวียนหัว (ใช้ noise/LFO ช้า)
- **ทุกเสียงต้องมีที่มา** — เกิดจากเหตุการณ์จริงในเกม ไม่มีเสียงสุ่มไร้เหตุผล
- **ผู้เล่นต้องปิด/ลดได้** — แยก bus เป็น Master / Music / Ambience / SFX / UI และบันทึกค่าไว้ (Phase B)
- **ห้ามเสียงทำให้เกมหน่วง** — generate clip ตอนโหลด/ครั้งแรกแล้ว cache, pool `AudioSource`, จำกัดจำนวนเสียงพร้อมกัน

### 2.4 ข้อจำกัดทางเทคนิคที่ต้องเคารพ

| ข้อจำกัด | ผลต่อการออกแบบเสียง |
|---|---|
| Unity 6000.3.30f1 + URP, **ห้ามเพิ่ม package / แก้ `Packages/manifest.json`** | ใช้ `UnityEngine.AudioModule` (มีในตัว) เท่านั้น; ไม่ใช้ FMOD/Wwise/Addressables |
| ยังไม่มีไฟล์เสียงในโปรเจกต์ | Phase A/B สังเคราะห์ด้วย `AudioClip.Create` + `SetData` (แพตเทิร์นเดียวกับ `BellTone.cs`: 44100 Hz, mono) |
| greybox / เป้า 1080p ~60 FPS บน RTX 3050 Laptop | หลีกเลี่ยง DSP ต่อเฟรมหนัก ๆ; สังเคราะห์เป็น array ล่วงหน้าแล้ว cache |
| co-op 3–4 คนผ่าน NGO host-authoritative | เสียงเป็น **presentation ฝั่ง client เท่านั้น** — server ไม่เล่นเสียง, client ทุกคนได้ยินเหตุการณ์เดียวกันจาก state ที่ replicate |
| เครื่องของผู้เล่นอื่น (remote player) ปิด Camera/AudioListener ไว้ (แผน 1) | มี AudioListener ที่ 활성แค่ตัวเดียว (กล้อง local player) — 2D sound เล่นจาก `AudioManager` ได้เลย, 3D sound ต้องส่งตำแหน่ง world |
| late joiner ต้องไม่ได้ยินระฆัง/เสียงเปลี่ยนเฟสย้อนหลัง | กฎเดียวกับ `DayNightBell`: **adopt snapshot แรกแล้วเงียบ** ทุก binder ต้องทำแบบนี้ |
| `BellTone.cs` / `DayNightBell.cs` มีเทสต์อยู่แล้ว (`BellToneTests`, `DayNightBellTests`) | **ห้ามแก้ค่าคงที่/พฤติกรรมเดิมของสองไฟล์นี้**; ของใหม่ใช้คลาส/ไฟล์แยก แล้วค่อยสลับผ่าน catalog |

---

## 3. มาตรฐานเสียง (Technical Audio Spec)

| หัวข้อ | ข้อกำหนด |
|---|---|
| รูปแบบ procedural | 44100 Hz, mono, float PCM (`AudioClip.Create(name, samples, 1, 44100, false)` + `SetData`) |
| ความยาวคลิป | one-shot 0.05–2.5 วิ; loop 6–24 วิ (มี fade in/out ในตัว 20–50 ms กัน click) |
| ระดับความดัง (peak) | clip normalize peak ≈ 0.7–0.9 แล้วคุมด้วย `SfxDef.VolumeDb`; เป้าหมาย mix: SFX one-shot −12…−6 dBFS, UI −18…−12 dBFS, Ambience −28…−22 dBFS RMS, Music −22…−18 dBFS RMS |
| Variation | ทุก SFX ที่เล่นซ้ำบ่อยมี 3–4 variant (seed ต่างกัน) + `pitchJitter` ±5–10% + `volumeJitter` ±1.5–2 dB |
| Randomness | ใช้ seeded RNG (`System.Random`) ต่อ (SfxId, seed) → deterministic, เทสต์ซ้ำได้ |
| Concurrency | pool 2D 16 ช่อง + 3D 16 ช่อง; ต่อ SfxId มี `maxConcurrent` (เช่น 3) + `cooldownSeconds` (เช่น 0.04 วิ) กันเสียงซ้อนถล่ม (เช่น สกิลพายุเก็บ 8 แปลงพร้อมกัน → stagger delay 0–120 ms ด้วย `PlayScheduled`) |
| Spatial | 2D (`spatialBlend = 0`) สำหรับเสียงของผู้เล่นตัวเอง/UI/ambience/ระฆัง; 3D (`spatialBlend = 1`, `rolloffMode = Logarithmic`, `minDistance` 1.5–2 m, `maxDistance` 15–25 m) สำหรับเสียงโลก/มอน/เพื่อนร่วมทีม |
| Priority / voice limit | ถ้าช่องเต็ม ให้ตัดเสียงที่เบาที่สุด/เก่าที่สุด; เสียง P0 (ระฆัง, ภาษี) สงวนช่อง 2D ไว้ |
| AudioListener | มีตัวเดียวจากกล้อง local player (ตามแผน 1) — ห้ามเพิ่ม AudioListener ใน prefab/ฉาก |

---

## 4. แคตตาล็อกเสียง (Sound Catalog)

### สัญลักษณ์

- **ลำดับความสำคัญ:** `P0` = ต้องมีใน vertical slice รอบแรก (Phase A) · `P1` = ต้องมีก่อนแผนที่เกี่ยวข้องส่งมอบ (Phase B) · `P2` = ขัดเกลา/เพิ่มคุณค่า (Phase C)
- **วิธีทำ:** `Proc` = สังเคราะห์จากโค้ด 100% · `Hybrid` = procedural ก่อน สลับเป็นไฟล์จริงภายหลัง · `Asset` = ต้องใช้ไฟล์เสียงจริง/ดนตรี (ไม่อยู่ใน Phase A–B)
- **Hook** = จุดที่เรียกเล่นเสียง (ดูข้อ 5.3–5.5 เรื่องเครือข่าย)

### A. Ambience (เสียงบรรยากาศ — 2D loop, crossfade ตามเฟส)

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `AMB_Day_Bed` | ลมพัดเบา + นกเป็นครั้งคราว (ฟาร์ม) | P0 | Proc | 2 ชั้น: (1) pink noise → lowpass ~700 Hz + LFO 0.07–0.15 Hz ±3 dB, loop 20 วิ (2) chirp สุ่มทุก 2–6 วิ: sine sweep 2.4→3.8 kHz, 60–120 ms, 2–4 พยางค์; fade-in 2 วิ, fade-out 1.5 วิ | `AudioDirector` ขณะ `Phase == Day` |
| `AMB_Night_Bed` | จิ้งหรีด/กบไกล ๆ + ลมคืน | P0 | Proc | pulse train ~4.2 kHz, AM 22–28 Hz เป็นช่วง 0.4–0.8 วิ สุ่มทุก 1.5–4 วิ + low wind 90–140 Hz; loop 16 วิ | `AudioDirector` ขณะ `Phase == Night` (นอกดันเจี้ยน) |
| `AMB_Day_Water` | น้ำไหล/ลำคลอง (จุดน้ำ) | P1 | Proc | filtered noise 400–2500 Hz + bubble sine 600–1100 Hz/40 ms สุ่ม 4–10 ครั้ง/วิ; loop 6 วิ | วาง `WorldLoopSource` ที่จุดน้ำ (3D, maxDistance 12 m) |
| `AMB_Dungeon_Bed` | drone ดันเจี้ยน + หยดน้ำ + ไม้ครางไกล | P1 | Proc | sine/saw 55–65 Hz detuned ±0.5 Hz beating + lowpass noise 120–300 Hz + drip sine 900–1300 Hz decay 0.15 วิ สุ่ม 1/3–7 วิ + creak นาน ๆ; loop 24 วิ | `AudioDirector` เมื่ออยู่ในโซนดันเจี้ยน (Plan 6) |
| `AMB_Dungeon_Deep` | ชั้นลึก 3–5 เพิ่มชั้น sub/drone หนัก | P2 | Hybrid | sub 35–45 Hz LFO 0.25 Hz, เพิ่มตาม floor index (0→1) | Plan 6 depth layer |
| `MUS_Day_Loop` | ดนตรีกลางวัน (ukulele/kalimba/ขลุ่ยเบา ๆ) | P2 | Asset | 90–110 BPM, loop 60–90 วิ, duck ลง −4 dB ตอนมี SFX สำคัญ | Phase C |
| `MUS_Night_Loop` | ดนตรีคืน/ดันเจี้ยน (drone + music box เพี้ยน + percussion เบา) | P2 | Asset | 70–90 BPM, แบ่ง 2 layer (explore / tension) | Phase C |
| `MUS_Menu_Loop` | ดนตรีเมนูเชื่อมต่อ | P2 | Asset | loop เบา ๆ ผสม motif ระฆัง G4→C5 | Phase C |

### B. ระฆัง / สัญญาณเวลา

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `BELL_NightCurfew` | ระฆังเลิกนา (Day→Night) | P0 | Proc (มีแล้ว) | ของเดิม: 392 Hz G4, 2.0 วิ (`BellTone.CreateNightBell`). v2 (Phase A เสริม ไม่แก้ของเดิม): เพิ่ม partial inharmonic 2.76×/5.4× + ตี 2 ครั้งห่าง 0.45 วิ, decay exp(−3t) | `DayNightCycle.PhaseChanged` (NewPhase = Night) ผ่าน `DayNightBell` เดิม — **ไม่เล่นตอน bind/late join** |
| `BELL_DawnChime` | กระดิ่งเช้า (Night→Day) | P0 | Proc (มีแล้ว) | ของเดิม: 523.25 Hz C5, 1.2 วิ (`BellTone.CreateDawnChime`). v2: motif สองโน้ต G4 (392 Hz, 0.25 วิ) → C5 (523.25 Hz, 0.9 วิ) ห่าง 0.18 วิ | `PhaseChanged` (NewPhase = Day) ผ่าน `DayNightBell` เดิม |
| `TIME_Warning_60s` | เตือนเหลือ 60 วิในวัน | P1 | Proc | chime เดี่ยว 880 Hz, 0.35 วิ (bell + woodblock blend), −14 dB, เล่นครั้งเดียวต่อวัน | `DayNightCycle.PhaseRemainingSeconds` ข้าม 60 |
| `TIME_Warning_30s` | เตือนเหลือ 30 วิ | P1 | Proc | 880 Hz 2 ครั้งห่าง 0.22 วิ + fifth 1320 Hz เบา ๆ, −12 dB | `PhaseRemainingSeconds` ข้าม 30 |
| `TIME_Countdown_Tick` | tick นับถอยหลัง 10 วิสุดท้าย | P1 | Proc | woodblock 900 Hz 30 ms ทุก 1 วิ, −18 dB (ตั้งปิดได้) | `PhaseRemainingSeconds` ≤ 10 (จำนวนเต็ม) |
| `TIME_DayToNight_Swell` | whoosh เปลี่ยนวัน→คืน | P1 | Proc | noise lowpass sweep 200→3000→400 Hz 1.2 วิ + sub drop 80→45 Hz | `PhaseChanged` DayToNight (เล่นคู่ `DayNightAtmosphere`) |
| `TIME_NewDay_Sting` | ประกาศวันใหม่ | P1 | Proc | arpeggio 3 โน้ต C5-E5-G5 (523/659/784 Hz) 0.6 วิ ต่อจาก dawn chime | `PhaseChanged` NightToDay |
| `TIME_TaxWarning` | เตือนใกล้วันเก็บภาษี | P1 | Proc | ระฆังหนัก 392 Hz + fifth 587 Hz ตีช้า 2 ครั้ง (0 / 0.6 วิ) + sub 60 Hz | Plan 4 — ต้นวันก่อนครบกำหนดภาษี (ดูหมวด I) |

> หมายเหตุ: `DayNightHud` เป็น HUD ขั้นต่ำ ไม่มีปุ่ม จึงยังไม่มี UI sound ในแผน 2 — `TIME_*` ทั้งหมดเล่นผ่าน `AudioDirector` ที่ผูก `DayNightCycle` แบบอ่านค่าจาก `PhaseRemainingSeconds`

### C. ฟาร์ม (ทำนา)

จุดผูก: `FarmManager` เก็บ state ต่อแปลงใน `NetworkList<FarmPlotState>` (client อ่านได้ผ่าน `GetPlot(i)`) แต่ event `PlotChanged`/`Harvested` ยิงฝั่ง **server เท่านั้น** → ฝั่ง client ใช้วิธี **poll diff** แบบเดียวกับ `FarmPlotView` (อยู่ใน `AudioDirector`/`FarmAudioBinder`) และ **adopt snapshot แรกแล้วเงียบ**

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Trigger (จาก state change) |
|---|---|---|---|---|---|
| `FARM_Sow` | หว่านเมล็ดลงดิน | P0 | Proc | noise granular 4–6 เม็ด (bandpass 1.5–4 kHz, 12–25 ms/เม็ด, ห่าง 25–45 ms) + soft thud 90 Hz ท้าย; รวม 0.25–0.35 วิ; pitch ±8% | `Empty → Seeded` (FarmAction.Sow) |
| `FARM_Water` | รดน้ำ | P0 | Proc | noise 500–3000 Hz + AM 14 Hz, 0.7 วิ + droplet sine 700–1200 Hz 50 ms 2–3 ครั้งท้าย; pitch ±5% | `Seeded → Watered` (FarmAction.Water) |
| `FARM_Fertilize` | ใส่ปุ๋ย (bag rustle + เทเม็ด) | P0 | Proc | rustle lowpass noise 300–1200 Hz 0.15 วิ → เทเม็ด bandpass 800–2000 Hz granular 6–10 เม็ด 0.3 วิ → soft thud ปิด | `Watered → Grown` **ตอนกลางวัน** (FarmAction.Fertilize) |
| `FARM_Harvest` | เก็บข้าว (ตัด + มัด) | P0 | Proc | rustle สูง bandpass 2–6 kHz 0.22 วิ + pluck thump 150 Hz 0.1 วิ + pop 660→990 Hz 0.08 วิเบา ๆ; ถ้า fertilized เพิ่ม pitch +2 semitone | `Grown → Empty` (FarmAction.Harvest) |
| `FARM_Grow_Dawn` | ข้าวโตข้ามคืน (ประกายเบา ๆ) | P1 | Proc | sparkle 3–5 chime 1.2–2.4 kHz สุ่ม ห่าง 60–90 ms, fade out 0.4 วิ; ดังเฉพาะระยะ ≤ 20 m (3D, เบา −20 dB) | `Watered → Grown` **ตอนรอยต่อ Night→Day** (EnvironmentActor) |
| `FARM_Denied` | ทำไม่ได้ (เมล็ดหมด/ปุ๋ยหมด/นาปิด) | P1 | Proc | low muted double thud 180 Hz ×2 ห่าง 0.09 วิ, lowpass, −16 dB | `FarmInteractor`: กด E ขณะ `prompt.HasTarget && !IsActionable` (ฝั่ง local เท่านั้น) |

### D. UI / HUD

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `UI_Click` | กดปุ่ม | P0 | Proc | sine 1.2 kHz + noise 15 ms, exp decay 40 ms, −12 dB; pitch ±3% | ปุ่มทุกปุ่ม (`ConnectionMenu`, HUD ใน Plan 10) |
| `UI_Hover` | ชี้ปุ่ม | P1 | Proc | sine 1.8 kHz 10 ms, −22 dB | ปุ่ม (เฉพาะถ้าเปิดใช้) |
| `UI_Confirm` | ยืนยัน/เชื่อมต่อสำเร็จ | P1 | Proc | two-tone 660→990 Hz 0.12 วิ | `ConnectionMenu` / อาคารซื้อขาย |
| `UI_Back` | ย้อนกลับ/ปิด | P1 | Proc | 660→440 Hz 0.1 วิ | เมนู |
| `UI_Error` | ผิดพลาด/ทำไม่ได้ | P1 | Proc | 220 Hz soft square 2 pulse ห่าง 0.09 วิ | `ConnectionMenu` error status, `FARM_Denied` แบบ 2D |
| `UI_PanelOpen` / `UI_PanelClose` | เปิด/ปิดแผง | P1 | Proc | airy noise swipe 120 ms + soft click | เมนู/กระเป๋า (Plan 5/10) |
| `UI_Notification` | แจ้งเตือน HUD (เช่น วันใหม่) | P1 | Proc | bell-ish 1175 Hz decay 0.25 วิ, −16 dB | `DayNightHud`/`FarmHud` banners (Plan 10) |

### E. ผู้เล่น (การเคลื่อนไหว / stamina)

Hook: `FirstPersonController` — มี `HorizontalSpeed`, `IsGrounded`, ปุ่ม Walk/Sprint (Shift)/Jump (Space) อยู่แล้ว; เสียง local เป็น 2D เพื่อความชัด

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `PLR_Footstep_Walk` | ฝีเท้าเดิน (ดิน/พื้นทั่วไป) | P0 | Proc | thud 70–110 Hz 50–70 ms + noise bandpass 300–1200 Hz 25 ms; ช่วงก้าว ~0.50 วิ; สลับเท้า pitch ±2%, สุ่ม ±6%, −18 dB | `grounded && speed > 0.5` ขณะเดิน |
| `PLR_Footstep_Sprint` | ฝีเท้าวิ่ง | P0 | Proc | เหมือน walk + transient คมขึ้น (bandpass center ×1.4) ดังขึ้น +2 dB, ช่วงก้าว ~0.33 วิ | ขณะวิ่ง (`HorizontalSpeed > walkSpeed`) |
| `PLR_Jump` | กระโดด | P0 | Proc | cloth whoosh: noise bandpass 400–1200 Hz 0.12 วิ envelope ขึ้น-ลง + small thump | ตอน jump ถูก trigger |
| `PLR_Land` | ลงพื้น | P0 | Proc | thud 80 Hz + noise 0.1 วิ; ความดังและ pitch ตาม fall speed (clamp 0.5–1.2) | `IsGrounded` false→true |
| `PLR_Stamina_Breath` | หายใจหนักเมื่อ stamina ต่ำ | P1 | Proc | noise bandpass 500–1500 Hz, AM ~1.6 Hz เข้า/ออก, fade ตาม stamina (0–1), loop | Plan 5 — `Stamina` < 35% |
| `PLR_Stamina_Heartbeat` | ใจเต้นเมื่อ stamina วิกฤต | P1 | Proc | 55 Hz lub-dub (0 / 0.18 วิ) ทุก ~0.8 วิ, เบา | Plan 5 — `Stamina` < 15% |
| `PLR_Hurt` | เจ็บ | P1 | Proc/Hybrid | FM sine 220→140 Hz 0.18 วิ + noise burst สั้น | Plan 7 — รับดาเมจ |
| `PLR_Death_Thud` | ล้มตาย | P1 | Proc | heavy thud 60 Hz + descending 3-note (G4→E4→C4) 0.5 วิ | Plan 7 — ตาย |
| `PLR_Ghost_Spawn` | กลายเป็นร่าง (วิญญาณ) | P1 | Proc | whoosh + detuned chime สั้น 0.5 วิ | Plan 7 — ตายแล้วเป็นร่าง |
| `PLR_BodyDrag_Loop` | ลาก/แบกร่างเพื่อน | P1 | Proc | low scrape noise 100–600 Hz loop 1.2 วิ (3D ที่ร่าง) | Plan 7 — ขณะลากร่าง |
| `PLR_Revive` | ชุบชีวิตเพื่อน | P1 | Proc | chime ขึ้น C5→E5→G5→C6 0.7 วิ | Plan 7 — ชุบสำเร็จ |
| `PLR_Bucket_Slosh` | ถือถังน้ำ (น้ำกระเพื่อม) | P1 | Proc | slosh สั้น 0.5 วิ ทุก ~0.6 วิ ขณะเคลื่อนที่เร็ว, เบา | Plan 5/8 — ถือถังน้ำ |
| `PLR_Item_Equip` | หยิบ/สวมไอเทม | P1 | Proc | cloth + tick ไม้/โลหะ 0.12 วิ | Plan 5 |

### F. ไอเทม / มานา (Plan 5, 8)

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `ITEM_Pickup` | เก็บของ | P1 | Proc | blip ขึ้น 520→780 Hz 0.09 วิ + tick; pitch ตาม rarity เบา ๆ | Plan 5 — เข้ากระเป๋า |
| `ITEM_Equip` / `ITEM_Unequip` | สวม/ถอดไอเทม | P1 | Proc | cloth + tick 0.12 วิ / ย้อนกลับ | Plan 5 |
| `MANA_Drink` | ดื่มยามานา | P1 | Proc | gulp 2–3 ครั้ง (sine 180→120 Hz + noise 0.08 วิ ห่าง 0.14 วิ) | Plan 5 — ใช้ยา |
| `MANA_Restore` | มานาฟื้น/เต็ม | P1 | Proc | chime ขึ้น 784→1047 Hz 0.3 วิ เบา | Plan 5 — มานาเพิ่ม |
| `MANA_Empty` | มานาไม่พอ | P1 | Proc | dry click + low buzz 110 Hz 0.15 วิ | Plan 5 — ใช้สกิลไม่ได้ |
| `ITEM_Rarity_Stinger` | สติงเกอร์ตาม rarity (Common→Mythic) | P2 | Proc | จำนวน partial/โน้ตเพิ่มตาม rarity (1→4), 0.25–0.6 วิ | Plan 5 — รับไอเทม rarity สูง |
| `ITEM_Passive_Loop` | เสียงพาสซีฟเบา ๆ (ไม่บังคับ) | P2 | Proc | shimmer 2–4 kHz เบามาก, ตั้งปิดได้ | Plan 5 |
| `CRAFT_Workbench` | คราฟต์ที่โต๊ะทำงาน | P1 | Proc | hammer/thump train 2–3 ครั้ง (120 Hz + tick โลหะ) 0.5 วิ | Plan 8 — คราฟต์สำเร็จ |
| `SKILL_Storm` | สกิลคทาพายุ (กวาดทั้งแปลง) | P1 | Proc | wind whoosh bandpass sweep 300→1200→400 Hz 1.2 วิ + rustle หลายชั้น | Plan 8 — ใช้สกิลพายุ |
| `SKILL_WaterSpray` | สกิลพ่นน้ำเป็นบริเวณ | P1 | Proc | spray noise 800–4000 Hz 0.9 วิ + droplet ปลาย | Plan 8 — ใช้สกิลพ่นน้ำ |
| `SKILL_FertilizeTransform` | สกิลแปรรูปชิ้นส่วนเป็นปุ๋ย | P1 | Proc | squish → granular → pop 0.6 วิ | Plan 8 |

### G. ดันเจี้ยน (Plan 6)

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `DNG_Ambience_OnEnter` | เข้าดันเจี้ยน (crossfade + เสียงประตูหนัก) | P1 | Proc | crossfade `AMB_Night_Bed` → `AMB_Dungeon_Bed` 2 วิ + sub thud 50 Hz ตอนเริ่ม | Plan 6 — เข้าโซนดันเจี้ยน |
| `DNG_Stairs_Descend` | ลงบันไดชั้นถัดไป | P1 | Proc | ฝีเท้า 3–4 ก้าวบนหิน + low whoosh 0.5 วิ + pitch ลง 1 semitone | Plan 6 — ใช้บันไดลง |
| `DNG_Door_Open` / `DNG_Door_Close` | ประตูเปิด/ปิด | P1 | Proc | creak FM saw 180→140 Hz 0.4 วิ + thud / thud เดี่ยว | Plan 6 — ประตูห้อง |
| `DNG_Exit_Whoosh` | ทางออกชั้น 1 (หนีออกได้) | P1 | Proc | airy whoosh 0.8 วิ + relieved chime สั้น | Plan 6 — ผู้เล่นเดินออก |
| `DNG_NPC_Mystery_Greet` | NPC ลึกลับทัก | P1 | Hybrid | whisper-like noise formant + bell ting ตลกปนลึกลับ | Plan 6 — เข้าใกล้ NPC ชั้น 1 |
| `DNG_Room_Clear` | ห้องปลอดภัย/เคลียร์แล้ว | P2 | Proc | soft chime ลง 2 โน้ต | Plan 6 |
| `DNG_Secret_Reveal` | เจอทางลับ/ห้องลับ | P2 | Proc | sparkle arpeggio 5 โน้ตขึ้น | Plan 6 |
| `DNG_BossGate` | ประตูด่านท้ายชั้น 5 | P2 | Hybrid | low horn/drone swell 2 วิ | Plan 6/7 |

### H. มอน / ต่อสู้ / ตาย-ชุบ-ไวป์ (Plan 7)

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `CBT_Swing` | ฟันอาวุธ | P1 | Proc | whoosh noise bandpass sweep 400→1800→600 Hz 0.18 วิ | Plan 7 — คลิกซ้าย |
| `CBT_Hit` | ตีโดน | P1 | Proc | impact thud 120 Hz + noise 0.08 วิ; pitch ±8% | Plan 7 — โดนเป้า |
| `CBT_Hit_Crit` | ตีคริติคอล | P2 | Proc | เหมือน `CBT_Hit` + ping 2.4 kHz สั้น | Plan 7 |
| `CBT_Block` | กัน/ปัด | P2 | Proc | metallic clank partial 800/1370 Hz decay 0.12 วิ | Plan 7 |
| `MON_Blob_Idle` | มอนสไลม์ส่งเสียงเบา ๆ | P1 | Proc | wobble sine 140–180 Hz vibrato 6 Hz 0.25 วิ ทุก 3–6 วิ | Plan 7 — มอน idle (3D) |
| `MON_Blob_Alert` | มอนรู้ตัวผู้เล่น | P1 | Proc | pitch ขึ้น 180→320 Hz 0.18 วิ (squeak คมขึ้น) | Plan 7 — aggro |
| `MON_Attack` | มอนโจมตี | P1 | Proc | squelch: noise + pitch drop 0.2 วิ | Plan 7 — โจมตี |
| `MON_Hit` | มอนโดนตี | P1 | Proc | wet thump + squish noise 0.1 วิ | Plan 7 — รับดาเมจ |
| `MON_Die` | มอนตาย | P1 | Proc | descending wobble 300→80 Hz 0.45 วิ + pop | Plan 7 — ตาย |
| `MON_Elite_Cue` | มอนเลเวลสูง/อีลิทปรากฏ | P2 | Hybrid | low growl saw 70 Hz + squeak สูง | Plan 7 — เจออีลิท |
| `WIPE_Stinger` | ไวป์ (ทุกคนตาย) | P1 | Proc | low boom 45 Hz + discordant bell (tritone) + silence 0.5 วิ | Plan 7 — ไวป์/ล้างเซฟ |
| `NPC_Mystery_Buy` | NPC ลึกลับรับซื้อของ | P1 | Proc | coin + eerie ting | Plan 4/6 — ขายของ |

### I. ภาษี / เศรษฐกิจ (Plan 4)

| ID | เสียง | P | วิธีทำ | ตัวแปร / เอนวอยล์ | Hook |
|---|---|---|---|---|---|
| `ECO_Coin_Gain` | ได้เงิน | P1 | Proc | metallic ching: partial 2.6 kHz + 3.9 kHz decay 0.25 วิ; ถ้าได้เยอะ เล่น 2–3 ครั้งถี่ขึ้น | Plan 4 — รับเงิน |
| `ECO_Coin_Spend` | จ่ายเงิน/ซื้อของ | P1 | Proc | clink ต่ำกว่า 1.8 kHz + 2.7 kHz 0.15 วิ | Plan 4 — ซื้อเมล็ด/ของ |
| `ECO_Sell_Rice` | ขายข้าว | P1 | Proc | sack thump + coin stinger | Plan 4 — ขายข้าว |
| `ECO_Purchase_Deny` | เงินไม่พอ | P1 | Proc | `UI_Error` variant | Plan 4 |
| `TAX_Reminder` | เตือนภาษีใกล้ครบกำหนด | P1 | Proc | ระฆังหนัก 392 Hz + fifth 587 Hz ตี 2 ครั้ง (0 / 0.6 วิ) + sub 60 Hz | Plan 4 — ต้นวันสุดท้ายก่อนครบกำหนด |
| `TAX_Paid_Success` | จ่ายภาษีครบ | P1 | Proc | coin cascade + cadence C5-E5-G5 | Plan 4 — จ่ายสำเร็จ |
| `TAX_Debt_Incurred` | จ่ายไม่ครบ → เป็นหนี้ | P1 | Proc | low boom + 2 โน้ตลง (392→370 Hz) + coin drop | Plan 4 — หนี้งอก |
| `TAX_Interest_Tick` | ดอกเบี้ยทบ | P1 | Proc | dark tick + coin สั้น | Plan 4 — คิดดอกเบี้ย |
| `TAX_Defeat_Sting` | โดนยึดนา/แพ้ | P1 | Proc/Hybrid | drone collapse ลง + ระฆัง detuned ปิดท้าย | Plan 4 — เงื่อนไขแพ้ |
| `SAVE_Confirm` | บันทึกเกมสำเร็จ | P2 | Proc | soft click + chime | Plan 9 |
| `ENDING_Reveal` | เปิดตอนจบซ่อน | P2 | Hybrid/Asset | motif ระฆัง G4→C5 เวอร์ชันเต็ม + pad | Plan 9/10 |

---

## 5. สถาปัตยกรรมระบบเสียงใน Unity

### 5.1 ภาพรวมองค์ประกอบ

```text
Coop_Test.unity (scene)
├── NetworkManager (มีอยู่)
│   ├── DayNightBootstrap ──► DayNightHud / DayNightBell / DayNightAtmosphere   (มีอยู่แล้ว)
│   ├── FarmBootstrap     ──► FarmHud / FarmPlotView[]                          (มีอยู่แล้ว)
│   └── [ใหม่] AudioBootstrap ──► AudioDirector, AudioSettingsStore
├── [ใหม่] AudioManager (DontDestroyOnLoad ได้/ไม่ได้ก็ได้)
│   ├── AudioPool2D  (16 × AudioSource spatialBlend=0)
│   ├── AudioPool3D  (16 × AudioSource spatialBlend=1)
│   ├── AmbienceA / AmbienceB (2 × looping AudioSource สำหรับ crossfade)
│   └── MusicA / MusicB       (2 × looping AudioSource, Phase C)
└── DayNightBell (มีอยู่) ── ใช้ AudioSource ของตัวเองเล่นระฆัง (ไม่ต้องแก้)
```

- **`AudioManager`** — singleton ประจำฉาก (สร้างอัตโนมัติถ้าไม่มี), ถือ pool + cache คลิป + ตาราง `SfxDef`; API หลัก:
  - `Sfx.Play2D(SfxId id, float volumeScale = 1f)` → UI, ระฆัง, เสียงของผู้เล่นตัวเอง, ambience
  - `Sfx.PlayAt(SfxId id, Vector3 position, float volumeScale = 1f)` → เสียงโลก 3D
  - `Sfx.Register(SfxId id, Func<AudioClip> factory)` สำหรับเทสต์/ลงทะเบียนคลิปเอง
  - **ถ้าไม่มี `AudioManager` ในฉาก → no-op เงียบ ๆ** (สำคัญ: เทสต์เดิม/ซีนเก่าที่ไม่ผูกเสียงต้องไม่พัง)
- **`SfxId`** — enum `int` คงที่ (0, 1, 2, …) ใช้ทั้ง local call และ network RPC; ห้ามสลับค่าระหว่างเวอร์ชัน
- **`SfxCatalog`** — `ScriptableObject` (Phase C ค่อยสร้าง) map `SfxId → AudioClip` override + `SfxDef` (volumeDb, pitchJitter, volumeJitterDb, spatialBlend, minDistance, maxDistance, cooldownSeconds, maxConcurrent, variants); ถ้าไม่กำหนด override → ใช้ `ProceduralSynth` สร้างคลิปจากโค้ด
- **`ProceduralSynth`** — static ล้วน: `float[] Render(SfxId id, int seed)` + `AudioClip Get(SfxId id, int variant)`; ใช้ helper: bell partial, filtered noise (one-pole lowpass/highpass), granular train, FM/sine sweep, ADSR envelope, deterministic RNG; **แยกการ render เป็น pure function** เพื่อให้ PlayMode test ตรวจ sample ได้โดยไม่ต้องมี audio device
- **`AudioPool`** — จอง `AudioSource` ล่วงหน้า; `PlayOneShot` / `PlayScheduled`; ถ้าเต็มให้ steal ช่องที่เก่าที่สุด; ไม่ต้องใช้ package เพิ่ม
- **`AudioDirector`** — `MonoBehaviour` ประจำฉาก ผูก lifecycle แบบ `DayNightBootstrap`:
  - bind `DayNightCycle` → crossfade `AMB_Day_Bed` ↔ `AMB_Night_Bed` ตาม `Phase` (fade 2 วิ / 1.5 วิ), **adopt snapshot แรกเงียบ** (ไม่เล่น `TIME_DayToNight_Swell` ตอน bind)
  - bind `FarmManager` → `FarmAudioBinder` (poll `GetPlot(i)` เทียบ state ที่จำไว้ทุกเฟรม, ยิง SFX เมื่อเปลี่ยน stage — **ไม่ต้องแก้ `FarmManager`/`FarmPlotView`**)
  - ตรวจ `PhaseRemainingSeconds` → `TIME_Warning_60s/30s/Countdown_Tick` (ข้ามค่าเฉพาะตอนเล่นจริง, ตอน late join ที่เริ่มกลางวันไม่ยิงย้อนหลัง)
  - unbind เมื่อ prefab despawn / ออกจากเซิร์ฟเวอร์ (คืน ambience เป็นค่าเริ่มต้น)
- **`AudioBootstrap`** — สร้าง/ผูกทุกอย่างจาก `NetworkManager` แบบเดียวกับ `DayNightBootstrap`/`FarmBootstrap` แล้วสร้างใน `CoopTestSceneBuilder.Build()` (เพิ่มเฉพาะบรรทัดสร้าง `AudioManager`/`AudioDirector` + serialized field)
- **`AudioSettingsStore`** — (Phase B) อ่าน/เขียน `PlayerPrefs` (`mh.audio.master`, `.music`, `.sfx`, `.ambience`, `.ui`) → ตั้ง exposed parameter ของ AudioMixer (ถ้าไม่มี mixer ก็คุม `AudioListener.volume`/group volume ในโค้ด)

### 5.2 AudioMixer และ bus (Phase B)

สร้าง `Assets/Settings/AudioMixer.mixer` ผ่าน Editor (ไม่ต้องเพิ่ม package — เป็น built-in):

```text
Master
 ├── Music       (MUS_*, duck −4 dB ตอน stinger)
 ├── Ambience    (AMB_*)
 ├── SFX         (PLR_*, FARM_*, DNG_*, CBT_*, MON_*, ITEM_*, SKILL_*)
 └── UI          (UI_*, TIME_* เตือนเบา ๆ, TAX_* UI)
```

- Exposed parameters: `MasterVol`, `MusicVol`, `AmbienceVol`, `SfxVol`, `UiVol` (0–100 → แปลงเป็น dB ด้วย `AudioMixer.SetFloat(name, Mathf.Log10(v) * 20f)`; v=0 → −80 dB)
- Snapshots: `Default`, `Day`, `Night`, `Dungeon`, `TaxTension` (ลด ambience ลง 3 dB, เพิ่ม music), `Menu`
- **Phase A ไม่มี mixer ก็ทำงานได้**: `AudioManager` คุม volume group ด้วยตัวคูณในโค้ด (fallback) แล้วสลับไปใช้ mixer เมื่อ asset มี

### 5.3 การซิงก์เสียงในโหมด co-op

หลักการ: **เสียงคือ presentation ล้วน — server ตัดสิน state, client ทุกคนเล่นเสียงเองจาก state/event ที่ replicate**

| ประเภทเหตุการณ์ | ตัวอย่าง | วิธีส่งถึง client | หมายเหตุ |
|---|---|---|---|
| เปลี่ยนเฟสวัน/คืน | ระฆัง, ambience swap, วันใหม่ | `DayNightCycle.PhaseChanged` (ยิงทั้ง server และ client อยู่แล้ว) | late join ไม่ยิง — ใช้กฎ adopt-first-quiet กับ `DayNightBell` เดิมเป็นแบบอย่าง |
| เปลี่ยน state ที่ replicate อยู่ | ฟาร์ม (Sow/Water/Fertilize/Harvest/Grow) | ทุก client ผูก `AudioDirector` poll `FarmManager.GetPlot(i)` เทียบ snapshot ตัวเอง | **ไม่ต้องแก้ไฟล์ของ Cindy/Dr.animal**; ทำงานกับเพื่อนร่วมทีมทุกคนเพราะ `NetworkList` replicate ถึงทุก client |
| เหตุการณ์ชั่ววินาทีที่ไม่มี state ค้าง (Phase B+) | ฟันอาวุธ, มอนโจมตี, ใครกดขายของ | เพิ่ม `AudioNet : NetworkBehaviour` มี `[ClientRpc] void PlayClientRpc(int sfxId, Vector3 pos, float pitchScale)` — server เรียกตอนเหตุการณ์เกิด | component เดียวใช้ได้ทุก prefab/ระบบ; `SfxId` เป็น int คงที่ |
| UI/เสียงของผู้เล่นตัวเอง | ปุ่ม, ฝีเท้า, เก็บของ, มานา | เล่น local ล้วน (2D) | ไม่ต้องส่ง network; ผู้เล่นคนอื่นมี `AudioNet` เล่นฝีเท้าแบบ 3D ให้ถ้าต้องการ (Phase B) |

ข้อควรระวัง:
- **ห้ามเล่นเสียงในโค้ดฝั่ง server-only** (เช่นใน `ServerApplyAction` โดยตรง) — ถ้าจำเป็นให้เรียกผ่าน `AudioNet.PlayClientRpc(...)` (Phase B)
- **ห้ามเพิ่ม `AudioListener`** ใน prefab/วัตถุใหม่ — remote player ปิด Camera/AudioListener ไว้แล้ว (แผน 1)
- **late join**: binder ทุกตัวต้อง "adopt state แรกแบบเงียบ" — เทียบ `DayNightBellTests` (`PlayCount == 0` หลัง bind)
- **ไม่ต้อง sync เวลาเสียงข้ามเครื่อง**: ambience แต่ละเครื่องเล่นตาม clock ของตัวเอง ไม่ต้องตรงกันเป๊ะ; เฉพาะ event one-shot ที่ทุกคนต้องได้ยินพร้อมกัน (เช่น ระฆัง) มาจาก event เดียวกัน (`PhaseChanged`) จึงตรงกันโดยธรรมชาติ

### 5.4 โครงสร้างไฟล์ที่เสนอ (Phase A–C)

```text
Assets/
  Scripts/Audio/
    SfxId.cs              // enum + ชื่อ
    SfxDef.cs             // ค่าคอนฟิกต่อเสียง (readonly struct/class)
    ProceduralSynth.cs    // render คลิปล้วน ๆ (pure) + helper envelope/noise/partial
    ProceduralSfxTable.cs // ตัวเลขต่อ SfxId (frequency, durations, …)
    AudioManager.cs       // singleton + pool + Play2D/PlayAt + cache
    AudioDirector.cs      // DayNight/Farm/time-warning binder + ambience crossfade
    FarmAudioBinder.cs    // poll diff FarmManager (client ทุกฝั่ง)
    AudioBootstrap.cs     // wire เหมือน DayNightBootstrap
    AudioNet.cs           // Phase B — ClientRpc one-shot
    AudioSettingsStore.cs // Phase B — PlayerPrefs ↔ mixer
    BellToneV2.cs         // Phase A — ระฆังเวอร์ชันปรับปรุง (ไม่แตะ BellTone.cs เดิม)
  Editor/
    CoopTestSceneBuilder.cs   // เพิ่ม AudioManager/AudioBootstrap/AudioDirector (แก้ไฟล์นี้ไฟล์เดียว)
  Settings/
    AudioMixer.mixer          // Phase B (สร้างด้วยมือ/Editor script)
  Tests/PlayMode/
    ProceduralSynthTests.cs
    AudioManagerTests.cs
    AudioDirectorTests.cs
```

> สิ่งที่ **ไม่แตะ**: `BellTone.cs`, `DayNightBell.cs`, `DayNight*`, `Farm*`, `Network*`, `FirstPersonController.cs` ใน Phase A (Phase B ผูกฝีเท้าโดยเพิ่ม component แยก `PlayerFootstepsAudio` ที่อ่าน `HorizontalSpeed`/`IsGrounded` จาก `FirstPersonController` โดยไม่แก้ตัว controller)

### 5.5 การผูกกับแผน 4–10 ของ Cindy

| แผน | จุดต่อยอดเสียง | Sound IDs | เฟส |
|---|---|---|---|
| **Plan 1 Co-op Foundation** (เสร็จ) | AudioListener ตัวเดียว, remote ปิดกล้อง | — (ยึดข้อกำหนด) | — |
| **Plan 2 Day/Night** (เสร็จ) | `DayNightCycle.PhaseChanged`, `DayNightBell`, `PhaseRemainingSeconds` | `BELL_NightCurfew`, `BELL_DawnChime` (มีแล้ว), `TIME_*`, `AMB_Day_Bed`, `AMB_Night_Bed` | A (P0) + B (P1) |
| **Plan 3 Farming** (กำลังทำ) | `FarmManager.GetPlot(i)` / `FarmPlotStage` / `FarmAction` | `FARM_Sow`, `FARM_Water`, `FARM_Fertilize`, `FARM_Harvest`, `FARM_Grow_Dawn`, `FARM_Denied` | A (P0) |
| **Plan 4 เศรษฐกิจ+ภาษี** | เหตุการณ์ซื้อเมล็ด/ขายข้าว/ขาย NPC/จ่ายภาษี/หนี้/แพ้ | `ECO_*`, `TAX_*`, `NPC_Mystery_Buy` | B |
| **Plan 5 ไอเทม/มานา/น้ำหนัก/Stamina** | `FarmManager.Harvested`, stamina, กระเป๋า, ยามานา | `PLR_Stamina_Breath/Heartbeat`, `PLR_Bucket_Slosh`, `ITEM_*`, `MANA_*` | B |
| **Plan 6 ดันเจี้ยน** | ทางออก, บันได, NPC ลึกลับ, `ServerEndNight()` | `DNG_*`, `AMB_Dungeon_Bed` | B |
| **Plan 7 มอน/ต่อสู้/ตาย-ชุบ/ไวป์** | การโจมตี, สถานะมอน, ร่าง/ชุบ, ไวป์ | `CBT_*`, `MON_*`, `PLR_Hurt/Death/Ghost/BodyDrag/Revive`, `WIPE_Stinger` | B |
| **Plan 8 คราฟต์+สกิล** | โต๊ะทำงาน, สกิลพายุ/พ่นน้ำ/แปรรูปปุ๋ย | `CRAFT_Workbench`, `SKILL_*` | B |
| **Plan 9 เซฟ/โหลด/ตอนจบ** | บันทึกสำเร็จ, เปิดตอนจบ | `SAVE_Confirm`, `ENDING_Reveal` | B/C |
| **Plan 10 HUD/เมนู/ศิลป์/เสียง** | แทน `BellTone` procedural ด้วยไฟล์จริง, ดนตรี, mixer, หน้าตั้งค่าความดัง | `MUS_*`, `UI_*` ครบ, `AudioMixer` | C |

---

## 6. ลำดับการลงมือทำแบบเป็นเฟส (ไม่ต้องมีไฟล์เสียงภายนอก)

### Phase A — พื้นฐานระบบเสียง + เสียง P0 (ทำได้ทันที, ไม่แตะไฟล์ของคนอื่น)

**เป้าหมาย:** เปิดเกมแล้วได้ยิน ambience กลางวัน/คืน, ระฆัง, ฟาร์มครบ 4 ท่า, ฝีเท้า/กระโดด/ลงพื้น, ปุ่มกด — ทั้งหมดจากโค้ด

**งาน:**
1. `ProceduralSynth` + `ProceduralSfxTable` — คลิป P0: `AMB_Day_Bed`, `AMB_Night_Bed`, `FARM_Sow/Water/Fertilize/Harvest`, `PLR_Footstep_Walk/Sprint/Jump/Land`, `UI_Click` (+ `BellToneV2` เป็นทางเลือก)
2. `SfxId`, `SfxDef`, `AudioManager` (pool 2D/3D, cache, `Play2D`/`PlayAt`, no-op เมื่อไม่มี manager), `AudioBootstrap`
3. `AudioDirector` + `FarmAudioBinder` (bind `DayNightCycle`/`FarmManager`, adopt-first-quiet, poll diff, crossfade ambience)
4. `PlayerFootstepsAudio` — component แยก ผูกกับ local player prefab ผ่าน `NetworkPlayerPrefabBuilder` (Phase A อาจเลือกทำเฉพาะเสียง local 2D)
5. `CoopTestSceneBuilder.Build()` เพิ่ม `AudioManager` + `AudioBootstrap`/`AudioDirector`
6. PlayMode tests: `ProceduralSynthTests` (ความยาวคลิป, peak ≤ 1, ไม่เงียบ, deterministic, variant ต่างกัน), `AudioManagerTests` (pool ไม่เกิน, no-op), `AudioDirectorTests` (bind → ambience ตาม phase, late join ไม่มี transient, farm transition ยิงเสียงตาม transition โดยไม่ยิงตอน adopt)

**เกณฑ์ผ่าน (Acceptance):**
- Unity Test Runner: เทสต์เดิมทั้งหมดผ่าน + เทสต์ใหม่ผ่าน (ไม่มีการแก้เทสต์เดิม)
- รัน `Coop_Test` เป็น host: กลางวันได้ยิน ambience อบอุ่น + เสียงทำนาแต่ละท่า; ถึงเวลา → ระฆัง + ambience เปลี่ยนเป็นคืน (fade)
- ผู้เล่นที่ join ช้ากลางคืน: ambience เป็นโหมดคืนทันที **ไม่มีระฆัง/ไม่มีเสียง whoosh ย้อนหลัง**
- ไม่มี warning/error ใน Console ตอนเล่น; ไม่มี `AudioListener` ซ้อน

### Phase B — ขยาย procedural ให้ครอบคลุม Plan 4–8 + AudioMixer + การตั้งค่า

**งาน:**
1. เพิ่ม `TIME_*` (เตือน 60/30/10 วิ, swell, new-day sting), `FARM_Grow_Dawn`, `FARM_Denied`, `UI_*` ที่เหลือ
2. `AudioNet` (ClientRpc one-shot) + ต่อฝีเท้า 3D ของเพื่อนร่วมทีม (ถ้ามี)
3. `Assets/Settings/AudioMixer.mixer` + snapshot `Day/Night/Dungeon/TaxTension` + `AudioSettingsStore` (PlayerPrefs) + หน้าตั้งค่าความดัง (ต่อกับ HUD/เมนูใน Plan 10)
4. ทำคลิป procedural ให้ครบตาม Plan ที่เสร็จก่อน: 4 (ECO/TAX), 5 (ITEM/MANA/STAMINA), 6 (DNG), 7 (CBT/MON/DEATH/WIPE), 8 (CRAFT/SKILL) — เรียงตามลำดับแผนที่ Cindy ส่งมอบ
5. เทสต์เพิ่มต่อหมวด: transition table (state → SfxId), ไม่มีเสียงซ้อนเกิน `maxConcurrent`, volume/dB mapping

**เกณฑ์ผ่าน:**
- ทุก event สำคัญใน Plan 4–8 ที่ระบุในตารางข้อ 5.5 มีเสียงเล่นจริง (verifiable ด้วย `PlayCount`/log แบบ `DayNightBell.PlayCount`)
- ตั้งค่าความดังแล้วบันทึกข้ามการเปิดเกม; ปิด SFX หมดแล้ว ambience/UI ยังทำงานตาม bus
- สลับ snapshot ตาม phase/dungeon ได้โดยไม่ crackle (fade ≥ 0.5 วิ)

### Phase C — ไฟล์เสียงจริง + ดนตรี + ขัดเกลา (Plan 10)

**งาน:**
1. สร้าง `SfxCatalog` ScriptableObject + โฟลเดอร์ `Assets/Audio/…` (convention ด้านล่าง) — สลับคลิปทีละ `SfxId` โดยไม่แก้โค้ดที่เรียก
2. ดนตรี `MUS_Day_Loop`, `MUS_Night_Loop` (2 layer explore/tension), `MUS_Menu_Loop`; ตรวจลำดับ duck/stinger
3. แทนระฆัง procedural ด้วยไฟล์อัดจริง (คง motif G4→C5) — เก็บ `BellTone.cs` ไว้เป็น fallback/เทสต์
4. ขัดเกลา mix: วัด loudness, จำกัด voice, spatial curve ต่อโซน, accessibility (ปิด tick, ปิดเสียงพาสซีฟ)
5. `DNG_*`, `MON_Elite_Cue`, `ENDING_Reveal` แบบ Hybrid/Asset ตามที่ตัดสินใจ

**Convention ไฟล์เสียงจริง (Phase C):**
```text
Assets/Audio/
  Ambience/  amb_day_bed.wav, amb_night_bed.wav, amb_dungeon_bed.wav
  Farm/      farm_sow.wav, farm_water.wav, farm_fertilize.wav, farm_harvest.wav
  UI/        ui_click.wav, ...
  Music/     mus_day_loop.ogg, mus_night_explore.ogg, mus_night_tension.ogg
```
- ตั้ง import: mono (SFX), 44.1 kHz, `Load Type: Decompress On Load` (SFX สั้น), `Compressed In Memory`/`Streaming` (ดนตรี/ambience ยาว), `Preload Audio Data` ปิดสำหรับไฟล์ไกล
- ชื่อไฟล์ snake_case ตรงกับ `SfxId.ToString()` แบบตัวพิมพ์เล็ก เพื่อ map อัตโนมัติได้

---

## 7. สูตรสังเคราะห์เสียงเบื้องต้น (สรุปให้ทำต่อได้ทันที)

| ชนิดเสียง | สูตร / ส่วนประกอบ | ใช้กับ |
|---|---|---|
| Bell (ระฆัง) | ผลรวม sine partial `[1×, 0.45×2×, 0.22×3.01×, 0.10×4.2×]` × envelope `0.32 × attack(5 ms) × exp(−4t) × fadeOut(25% ท้าย)` (มีอยู่แล้วใน `BellTone`) — v2 เพิ่ม partial 2.76×/5.4× และตีซ้ำห่าง 0.45 วิ | `BELL_*`, `TIME_Warning_*`, `TAX_*`, `UI_Notification` |
| Woodblock / tick | sine 900–1200 Hz, attack 1 ms, exp decay ~30 ms, + noise click 5 ms | `TIME_Countdown_Tick`, `UI_Click`, `ITEM_Equip` |
| Noise burst (ฝุ่น/เมล็ด/rustle) | white noise → bandpass (หนึ่งหรือสองขั้วกรอง one-pole) + envelope สี่เหลี่ยมมน (attack 3–8 ms, decay ตามชนิด) | `FARM_Sow/Fertilize/Harvest`, `PLR_Footstep` |
| Granular train (เทเม็ด/เม็ดข้าว) | 4–10 ก้อน noise 12–25 ms สุ่มเวลา/ความกว้าง/level; ผลรวม + thud sine 90–150 Hz ปิดท้าย | `FARM_Sow`, `FARM_Fertilize` |
| Water pour | noise band 500–3000 Hz × AM 12–18 Hz + droplet sine 700–1200 Hz (90→40 Hz glide ใน 40 ms) 2–4 ครั้ง | `FARM_Water`, `PLR_Bucket_Slosh`, `SKILL_WaterSpray` |
| Whoosh | noise bandpass center sweep (เช่น 400→1800→600 Hz) 0.15–1.2 วิ, envelope ขึ้น-ลง hann | `PLR_Jump`, `CBT_Swing`, `SKILL_Storm`, `TIME_DayToNight_Swell` |
| Blip/Squeak (มอน/UI) | sine หรือ FM (mod ratio 1.5–2) glide ขึ้น/ลง 60–400 ms, envelope exp | `MON_*`, `ITEM_Pickup`, `MANA_*` |
| Drone (ambience) | sine/saw 2 ตัว detuned ±0.3–0.8 Hz + lowpass noise ช้า ๆ + LFO 0.05–0.3 Hz | `AMB_Day_Bed`, `AMB_Night_Bed`, `AMB_Dungeon_Bed`, `MUS_*` placeholder |
| Coin | inharmonic partial สูง 2–4 kHz (2.6k, 3.9k) decay 0.15–0.3 วิ + noise tick 5 ms | `ECO_Coin_*`, `TAX_*` |

Helper ที่ควรมีใน `ProceduralSynth`: `Sine(freq, t)`, `Saw/Square(freq, t)`, `Noise(seed)`, `OnePoleLowPass(samples, cutoff)`, `OnePoleHighPass`, `BandPass` (LP+HP), `EnvelopeADSR`, `Hann`, `Sweep(f0, f1, t, dur)`, `Mix/add`, `NormalizePeak(0.85)`, `ApplyFadeInOut`, `SeedFrom(id, variant)`.

---

## 8. ความเสี่ยงและข้อจำกัด

| ความเสี่ยง | ผลกระทบ | แนวทางลด |
|---|---|---|
| เสียง procedural ฟังดู "สังเคราะห์/แข็ง" | ลดคุณภาพอารมณ์เกม | ใช้ filter/envelope/variation ให้ดี; ระบุชัดว่าเป็น placeholder จนถึง Phase C; เก็บ API ให้สลับไฟล์จริงได้ |
| ไม่มีโมเดลสร้างเสียง/ดนตรีบนแพลตฟอร์ม (มีแค่ image/video) | ทำดนตรี/เสียงพูด NPC คุณภาพสูงไม่ได้ในตอนนี้ | ดนตรี/เสียงบรรยายเป็น Phase C (Asset/Hybrid); ระหว่างนี้ใช้ procedural + motif ระฆัง |
| Procedural loop อาจมี click/คลื่นซ้ำ | รำคาญหูเมื่อเล่นนาน | crossfade ปลาย loop, loop ยาว 16–24 วิ, fade 20–50 ms, หลีกเลี่ยง pattern สั้นซ้ำ ๆ |
| Farm events ไม่ replicate ถึง client (event server-only) | client อื่นไม่ได้ยินเสียงเพื่อนทำนา ถ้าผูก server event ตรง ๆ | ใช้ poll diff ฝั่ง client (Phase A) + `AudioNet` ClientRpc สำหรับ one-shot ที่ไม่มี state (Phase B) |
| เสียงซ้อนถล่ม (สกิลพายุ/หลายคนทำนาพร้อมกัน) | distort/หนวกหู | `maxConcurrent`, `cooldown`, stagger `PlayScheduled`, duck |
| แก้ไฟล์ที่คนอื่นกำลังทำ (Plan 3 farming กำลังเดินอยู่) | ชนกัน/เทสต์พัง | Phase A **ไม่แตะ** `Farm*`, `DayNight*`, `BellTone.cs`, `FirstPersonController.cs`; เพิ่มไฟล์ใหม่ใน `Assets/Scripts/Audio/` + แก้แค่ `CoopTestSceneBuilder.cs` (และ `NetworkPlayerPrefabBuilder.cs` เฉพาะตอนผูก footsteps — ทำหลัง Plan 3 ส่งมอบ) |
| Unity Test Runner ไม่มี audio output ในบางสภาพแวดล้อม | เทสต์เสียงจริงไม่ได้ | ทดสอบ pure `float[]` จาก `ProceduralSynth` (แบบ `BellToneTests`) + นับ `PlayCount` ของ pool แทนการฟัง |
| `PlayMode` เทสต์เดิมอาจได้รับผลจาก `AudioManager` auto-create | เทสต์เดิมพัง | `AudioManager` ต้อง no-op ถ้าไม่ได้ถูกสร้าง/ผูกในซีน; ไม่มี `[RuntimeInitializeOnLoadMethod]` สร้างเองในเทสต์ |

---

## 9. สิ่งที่ต้องให้ผู้ใช้/เจ้าของเกมตัดสินใจ

1. **โทนกลางคืน**: GDD เขียนว่า "มืด แต่ตลกปนสยองแบบ REPO" — ต้องการให้เสียงกลางคืน **ตลกมากกว่าขนลุก** หรือ **ขนลุกมากกว่าตลก** (เช่น สัดส่วนมุก squeak/kazoo เทียบกับ drone/heartbeat)?
2. **ดนตรี**: ยอมรับดนตรี procedural/placeholder ใน Phase A หรือรอไฟล์ดนตรีจริงใน Phase C อย่างเดียว? (ข้อเสนอ: รอ Phase C — Phase A ทำแค่ ambience + SFX)
3. **เสียงพากย์/NPC**: ต้องการเสียงพูดจริง (ต้องใช้ TTS/อัดเสียงเพิ่ม ซึ่งยังไม่มีโมเดลเสียงในแพลตฟอร์ม) หรือใช้เสียง "อมเสียง" แบบ procedural พอ?
4. **ภาษาของเสียง/ข้อความ**: ข้อความ HUD ตอนนี้เป็นอังกฤษ (`Plot 1: [E] Sow seed`) — เสียงไม่มีข้อความ แต่ถ้าจะมีเสียงพากย์/ประกาศภายหลัง ใช้ไทยหรืออังกฤษ?
5. **ลำดับการทำ Phase A**: ให้ lusiO เริ่มลงมือโค้ด Phase A ต่อเลยหลังเอกสารนี้ผ่าน (ต้องแตะ `CoopTestSceneBuilder.cs` และสร้างไฟล์ใน `Assets/Scripts/Audio/` + `Assets/Tests/PlayMode/`) หรือให้ Cindy/Dr.animal เป็นคน integrate? — ต้องยืนยันว่าไม่ชนกับงาน Plan 3 ที่ยังเดินอยู่
6. **ระดับเสียงเริ่มต้น**: ข้อเสนอ Master 80%, Music 60%, Ambience 50%, SFX 80%, UI 70% — ปรับได้ตอนทำหน้าตั้งค่า (Plan 10)

---

## 10. ภาคผนวก

### 10.1 สถานะโค้ดปัจจุบันที่เกี่ยวข้อง (ตรวจเมื่อ 2026-12-15)

- `Assets/Scripts/DayNight/BellTone.cs` — `BellTone.CreateNightBell()` (392 Hz, 2.0 วิ), `CreateDawnChime()` (523.25 Hz, 1.2 วิ); `SampleRate = 44100`; partial 1×, 2×, 3.01×, 4.2×
- `Assets/Scripts/DayNight/DayNightBell.cs` — `Bind(cycle)` ผูก `PhaseChanged`; `PlayFor(change)` เล่น `NightBell` เมื่อ `NewPhase == Night` และ `DawnChime` เมื่อเป็น Day; มี `PlayCount`, `LastClip`; `Awake` สร้าง `AudioSource` เองถ้าไม่มี (playOnAwake=false, loop=false, spatialBlend=0)
- `Assets/Scripts/DayNight/DayNightCycle.cs` — `PhaseChanged` event (`DayNightChange { PreviousPhase, NewPhase, DayNumber }`) ยิงทั้ง server (ตอน tick เปลี่ยน) และ client (`DayNightReplica.Apply`); `PhaseRemainingSeconds`; `ServerEndNight()` (hook ให้ Plan 6/7)
- `Assets/Scripts/DayNight/DayNightBootstrap.cs` — ผูก HUD/Bell/Atmosphere; `SetActiveCycle` → `bell.Bind(cycle)`
- `Assets/Scripts/Farm/FarmTypes.cs` — `FarmPlotStage { Empty, Seeded, Watered, Grown }`, `FarmAction { None, Sow, Water, Fertilize, Harvest }`, `FarmPlotChange` (มี `EnvironmentActor = ulong.MaxValue`), `FarmHarvest { PlotIndex, ActorClientId, Amount, Fertilized }`
- `Assets/Scripts/Farm/FarmManager.cs` — server-authoritative; `GetPlot(i)`, `PlotCount`, `IsFarmOpen`, `RiceStock`; events `PlotChanged`, `Harvested` (ยิงฝั่ง server เท่านั้น)
- `Assets/Scripts/Farm/FarmRules.cs` — `DefaultPlotCount = 8`, `BaseYieldPerPlot = 4`, `FertilizerYieldMultiplier = 1.5`, `SeedsPerSow = 1`, `FertilizerPerUse = 1`, `InteractRange = 4`; transition: `Empty→(Sow)→Seeded→(Water)→Watered→(Fertilize)→Grown→(Harvest)→Empty`; `Watered`→`Grown` ข้ามคืนที่ `ServerStartNewDay` (Action.None, EnvironmentActor)
- `Assets/Scripts/Farm/FarmPlotView.cs` — poll `GetPlot(plotIndex)` ใน `Update` แล้ว `ApplyVisual` เมื่อ stage/fertilized เปลี่ยน (เป็นแพตเทิร์นที่ `FarmAudioBinder` ลอกได้)
- `Assets/Scripts/Farm/FarmInteractor.cs` — raycast 4 ม. กด E → `FarmManager.RequestInteract(plotIndex)`; `CurrentPrompt` (`IsActionable`); `CursorAllowsInteraction`
- `Assets/Scripts/Player/FirstPersonController.cs` — WASD, Shift วิ่ง, Space กระโดด, Esc ปลดล็อกเมาส์, คลิกซ้ายล็อก; `HorizontalSpeed`, `IsGrounded`; walkSpeed 4, sprintSpeed 6.5, jumpHeight 1.2, gravity −20
- `Assets/Editor/CoopTestSceneBuilder.cs` — สร้าง `Coop_Test.unity`: NetworkManager, ConnectionMenu, DayNight{Hud,Bell,Atmosphere,Bootstrap}, FarmHud/FarmArea/FarmBootstrap; เป็นจุดเดียวที่ต้องเพิ่ม AudioManager/AudioBootstrap
- `Assets/Scripts/Network/NetworkPlayer.cs` — remote player ปิดกล้อง/AudioListener; local player เท่านั้นที่มี AudioListener
- เทสต์ที่มีอยู่: 25 ไฟล์ใน `Assets/Tests/PlayMode/` รวม `BellToneTests.cs`, `DayNightBellTests.cs`, `FarmManagerHostTests.cs` ฯลฯ — **ห้ามแก้เทสต์เดิม**

### 10.2 นิยามคำย่อ

| คำ | ความหมาย |
|---|---|
| Proc | Procedural — สังเคราะห์คลิปจากโค้ด (`AudioClip.Create`) |
| P0/P1/P2 | ลำดับความสำคัญของเสียง (ดูข้อ 4) |
| Adopt-first-quiet | กฎว่าเมื่อเพิ่ง bind กับ state ที่มีอยู่ (join ช้า) ให้ตั้งค่าตาม state ทันทีโดยไม่เล่นเสียงเปลี่ยนเฟส/one-shot ย้อนหลัง |
| Duck | ลดระดับเสียง bus อื่นชั่วคราวเมื่อมีเสียงสำคัญดังขึ้น |
| Stagger | หน่วงเวลาเล่นเสียงหลายอันพร้อมกันเล็กน้อยเพื่อไม่ให้ทับจนดังเกิน |
| `SfxDef` | โครงสร้างค่าคอนฟิกต่อเสียงหนึ่งรายการ (volume, jitter, cooldown, ฯลฯ) |

---

*จบเอกสาร — ข้อเสนอแนะ: อนุมัติหัวข้อ 9 ข้อ 1–3 แล้วให้เริ่ม Phase A ได้ทันทีโดยไม่ต้องรอไฟล์เสียงใด ๆ*
