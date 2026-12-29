# POE2Triage — ตัวคัดไอเทม Path of Exile 2 (เกมภาษาไทย)

ชี้ไอเทมในเกมแล้วกดปุ่ม → แถบผลขึ้นข้างหน้าต่างไอเทม: **PRICELESS** (ขาย vendor) / **CHECK** (ควรเช็คราคา) / **VALUABLE** (น่าแพง) / **CRAFT** (เก็บไว้คราฟ) ตามคะแนน MOD
มีแถบอัตราแลกเปลี่ยน 5 หน้า (Best Exchange Rate / Best Selling Rate / Simplifying Ratios / Currency Rankings / Low Trading Volume, ราคาจาก poe2scout (ของที่ไม่มีใช้ poe.ninja) และเว็บตลาดทางการ, สลับหน่วย Div / Ex / Chaos ได้), อ่านหน้า "ชุดรูปอักขระ" และ "ค้าเงินตรา" จากจอ, แคปจอ/ภาพลอย (ครอบ, ปากกา, ย้อนกลับ/ทำซ้ำ), Waystone Regex (สร้างคำค้นศิลานำทางไปวางในช่องค้นหาของคลัง ใช้กับเกมไทยและอังกฤษ · ตารางม็อดบอกรางวัล % เรียงลำดับ/ค้นหาชื่อได้ · ชุดที่เก็บเอง แก้ เปลี่ยนชื่อ เพิ่ม ลบได้), Item Mods (ม็อดทั้งหมดของไอเทม 75 ชนิด พรีฟิกซ์ซ้าย ซัฟฟิกซ์ขวา กรองตามธาตุ ติ๊กประกอบไอเทมจำลองได้ อันที่ซ้ำตระกูลกันจะเลือกไม่ได้ · สแกนไอเทมแล้วทาสีม็อดที่มี) · ปุ่มรีสตาร์ทอยู่ในเมนู Exit (เปิดใหม่ = เช็กอัปเดตด้วย)

## ใช้งาน (ไม่ต้องแก้โค้ด)
โหลด `POE2Triage.exe` จากหน้า **Releases** (ด้านขวาของหน้านี้) → ดับเบิลคลิกเปิดได้เลย (ไฟล์เดียว แตกตัวเองตอนเปิดครั้งแรก)
หรือโหลด `POE2Triage.zip` แตกไว้ในโฟลเดอร์ที่เขียนไฟล์ได้ แล้วเปิด `POE2Triage.exe` · วิธีใช้อยู่ใน `อ่านก่อนใช้.txt` ใน zip
ทุกครั้งที่เปิด โปรแกรมเช็ครุ่นล่าสุดจาก Releases แล้วอัปเดตให้เอง (ตั้งแต่รุ่น 2026.12.24 · การตั้งค่าไม่หาย · ไม่มีเน็ต = เปิดรุ่นเดิม)
Windows ขึ้น "Windows ป้องกันพีซีของคุณ" → "ข้อมูลเพิ่มเติม" → "เรียกใช้" (โปรแกรมไม่มีลายเซ็นบริษัท)

## แก้โค้ด / build เอง
- ภาษา C# 5 + WPF (.NET Framework 4) ใช้ตัวคอมไพล์ที่มากับ Windows ไม่ต้องลง Visual Studio
- build: `powershell -ExecutionPolicy Bypass -File build.ps1` (ปิดโปรแกรมก่อน) → ได้ `POE2Triage.exe`
- ตัวอ่านภาษาไทย = Tesseract: เอาโฟลเดอร์ `tesseract\` จาก `POE2Triage.zip` ใน Releases มาวางข้าง exe (หรือติดตั้ง Tesseract + `tha.traineddata` เอง)
- ไฟล์หลัก: `Triage.cs` (ปุ่มลัด/ก๊อปข้อความ/จับภาพ/ถาด), `Engine.cs` (อ่านของ + คิดคะแนน), `Detect.cs` (หาหน้าต่างไอเทมในภาพจอ), `Overlay.cs` (แถบผล), `Price.cs` (แถบราคา), `OrbMenu.cs` (ไอคอนลอย เมนู Elemental Calculator Timer), `Waystone.cs` (Waystone Regex), `ItemMods.cs` (Item Mods + กฎเลือกซ้ำ), `Mana.cs` (รุ้งในหลอดมานาตอนมานาล้นเกินสูงสุด), `Market.cs` (เว็บตลาด), `Runes.cs` + `RuneIcons.cs` (หน้าชุดรูปอักขระ), `Order.cs` (หน้าค้าเงินตรา), `Settings.cs` (ตั้งคะแนน MOD), `Picture.cs` (แคปจอ/ภาพลอย), `Update.cs` (อัปเดตเอง ใช้เฉพาะ exe ที่ build แบบมีเลขรุ่น · build เองไม่ใส่เลขรุ่น = ไม่อัปเดตทับ)
- ข้อมูล `data\`: `categories.json` + `slots.json` (กลุ่ม MOD/น้ำหนัก), `market.json` (คนใส่ของแต่ละประเภท/ฐาน/สาย — สร้างด้วย `python tools/rating/make-rating.py`), `mods\` (ม็อดทุกชนิด + ฐาน + รูปจาก poe2db — สร้างด้วย `tools/mods/`: fetchmods.py → listpics.py → fetchpics.js → compact.py), `waystone.json` (ม็อดศิลานำทาง + คำค้น — สร้างด้วย `python tools/make-waystone.py`), `waystone-presets.json` (ชุดตั้งต้นของ Waystone Regex ก๊อปเข้า price.json ตอนเปิดครั้งแรก), `thai-mod-texts.json`, `names-th.json`, `runeshape.json` (รางวัลชุดรูปอักขระ), `runebook.json` (สมุดจำชุดรูป)
- ทำชุดส่งเพื่อน: ทำโฟลเดอร์ `dist\POE2Triage\` (`data\` + `tesseract\` + `config.json` + `อ่านก่อนใช้.txt`) → `powershell -File setup\build-portable.ps1 -Version 2026.12.24` → ได้ exe, zip และ `update.txt` ใน `dist\` · Release ต้องชื่อ `v<เลขรุ่น>` และแนบครบ 3 ไฟล์
- ทดสอบระบบอัปเดต: `powershell -File test\update\run.ps1`

## สมุดจำชุดรูปอักขระ
โปรแกรมจำรูปอักขระด้านซ้ายของแต่ละแถว ชุดที่ไม่อยู่ในสมุดจะขึ้น "?" ส้ม และเก็บภาพไว้ใน `runes-new\` ข้างโปรแกรม
สร้างสมุดใหม่: วางภาพจอ 1920×1080 ใน `test\runes\book-public\` แล้ว
`POE2Triage.exe --runes-book test/runes/book-public <โฟลเดอร์ผล> test/runes/book-labels.txt` → ก๊อป `runebook.json` ไป `data\`
(`book-labels.txt` = แก้ชื่อแถวที่ตัวหนังสืออ่านผิด) · ภาพในโฟลเดอร์นี้ถมดำด้านขวาไว้ (มีชื่อผู้เล่นคนอื่น)

## หมายเหตุ
- พัฒนาต่อจากโปรแกรม Poe2Triage v1.4 (ข้อมูลกลุ่ม MOD และข้อความไทยของ MOD มาจากโปรแกรมนั้น)
- ไม่เกี่ยวข้องกับ Grinding Gear Games · โปรแกรมกด Ctrl+C ในเกมเพื่อก๊อปข้อความไอเทม ไม่ได้อ่านหรือแก้ไฟล์เกม
- ฟอนต์ Noto Sans Thai (OFL, `data\fonts\OFL.txt`) · Tesseract OCR (Apache 2.0)
