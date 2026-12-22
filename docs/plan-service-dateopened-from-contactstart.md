# Plan: วันที่เปิดเรื่อง = ContactStart ของสายที่เปิดเรื่อง (ตามระบบเดิม)

> **สถานะ (2026-12-22):** ร่างแผน ยังไม่ได้ลงมือ ยังไม่ได้แก้โค้ดหรือเอกสารใด ๆ รอตัดสินใจก่อน

## Context

สายเดียว (`TblContact` แถวเดียว) เปิดได้หลายเรื่อง ตอนนี้แต่ละค่าทำงานแบบนี้:

- **ContactStart**: frontend ส่งมาตอน `AddNewContact` และไม่เปลี่ยนอีก
- **ContactEnd**: `AddNewContact` ตั้งเป็นเวลายืนยันสาย จากนั้น `AddNewService` เลื่อนเป็นเวลาบันทึกเรื่องทุกครั้ง โดยเลื่อนไปข้างหน้าได้อย่างเดียว ค่าสุดท้ายจึงเป็นเวลาบันทึกเรื่องล่าสุด ([ServicesController.cs:784-786](Controllers/ServicesController.cs#L784-L786))
  ส่วนนี้ **ไม่เปลี่ยน**
- **TblService.DateOpened**: ใช้ `request.DateOpened ?? now` ([ServicesController.cs:650](Controllers/ServicesController.cs#L650))
  frontend ส่งเวลาที่เปิดฟอร์มเรื่อง (`startedAt` ใน `mui-next-gcc/app/(portal)/services/new/page.tsx:894`)
  เรื่อง 69122200006 จึงได้ 09:46:20 แทน 09:44:20 ซึ่งเป็น ContactStart ของสาย

ระบบเดิมใช้ `Date_Opened = Contact_Start` ของสายปัจจุบัน และใช้เวลาปัจจุบันเฉพาะเมื่อไม่มีสาย
(`2022GCC_Production/Service/Default.aspx.cs:604`) ทุกเรื่องที่เปิดจากสายเดียวกันจึงมีวันที่เปิดเรื่องเท่ากัน
งานลำดับ 1 "Call Inbound" เริ่มที่ค่านั้น ([ServicesController.cs:766](Controllers/ServicesController.cs#L766) ใช้ `dateOpened` อยู่แล้ว)

เป้าหมาย: ให้ `AddNewService` ตั้ง `DateOpened` ตามระบบเดิม

## แนวทางที่แนะนำ: backend บังคับเอง

`AddNewService` บังคับ `ContactId` อยู่แล้ว จึงมีสายให้อ่านเสมอ

1. **[Controllers/ServicesController.cs](Controllers/ServicesController.cs) `AddNewService`**
   - หลัง `ModelState.IsValid` อ่าน `ContactStart` ของสาย:
     `_db.TblContacts.AsNoTracking().Where(c => c.Id == contactId).Select(c => c.ContactStart).FirstOrDefaultAsync(ct)`
     (ใช้การเทียบ `c.Id == contactId` แบบเดียวกับ `CheckContactAsync` และ `ExecuteUpdateAsync` บรรทัด 785)
   - `var dateOpened = contactStart ?? request.DateOpened ?? now;`
     โดย ContactStart เป็น null เฉพาะข้อมูลเก่าที่ผิดปกติ
   - งานลำดับ 1 (`DateOpened = dateOpened`) ได้ค่าใหม่ไปเองโดยไม่ต้องแก้
   - แก้ XML summary (บรรทัด 613-618) ว่า "เริ่ม = ContactStart ของสาย" และระบุว่า `dateOpened` ใน request ไม่ถูกใช้แล้ว
2. **DTO `CreateServiceRequest.DateOpened`**: คง property ไว้ เพราะ frontend ยังส่งอยู่ และถ้าลบ จะไม่มี error แต่เกิดความสับสน
   ใส่ comment ว่า "ไม่ใช้แล้ว ใช้ ContactStart แทน"
3. **ไม่แตะ**:
   - `UpdateService`: ไม่เปลี่ยน DateOpened แม้จะเปลี่ยน `ContactId`
   - `AddNewServiceOperations` และ ContactEnd

## เอกสาร

- [docs/AddNewService.md](docs/AddNewService.md): แก้แถว `dateOpened` (บรรทัด ~59, 124, 176, 186) ว่าไม่ถูกใช้ และ backend ใช้ `contactStart` ของสาย (ตามระบบเดิม)
  และแก้ข้อ 3.2 ที่เคยแนะนำให้ส่งเวลาเปิดฟอร์ม
- [CLAUDE.md](CLAUDE.md): ส่วน Domain shape ที่อธิบาย ContactEnd ให้เพิ่มประโยคว่า `AddNewService` ตั้ง `DateOpened` = `ContactStart` ของสาย
- `docs/handoff-2026-12-22.md`: สรุปการเปลี่ยนแปลง และแจ้ง frontend ว่าเลิกส่ง `dateOpened` ได้ (ไม่บังคับ)
  พร้อมระบุว่าเรื่องที่บันทึกก่อนวันนี้ยังมีค่าเดิม และไม่มี SQL ย้อนแก้
- `ContactTogetherApi.http`: ถ้าตัวอย่าง AddNewService มี `dateOpened` ให้ใส่ comment ว่าไม่ถูกใช้

## ผลที่ตามมา (รับได้ เพราะระบบเดิมก็เป็นแบบนี้)

- เรื่องที่บันทึกทีหลังในสายเดียวกันจะมีงานลำดับ 1 ที่ยาวขึ้น (ContactStart → เวลาบันทึก)
- สายที่ข้ามเที่ยงคืน: `DateOpened` อาจเป็นวันก่อนหน้า `Code` ซึ่งนับจากวันที่บันทึก
- รายงาน 01–04 และ 07 กรองตาม `Created` จึงไม่ได้รับผลกระทบ
- ตัวนับชั่วโมงที่ผ่านไปของหน้าแรก (นับจาก dateOpened) จะเริ่มนับจากเวลาเริ่มรับสาย

## Verification

1. `dotnet build`
2. `dotnet run` แล้วทดสอบใน `ContactTogetherApi.http`: login → `AddNewContact` (ส่ง `contactStart` ย้อนไป 2 นาที) → `AddNewService` 2 ครั้งด้วย contactId เดียวกัน โดยส่ง `dateOpened` เป็นค่าอื่น
3. ตรวจว่า response ของทั้งสองเรื่องมี `dateOpened` = `contactStart` ของสาย
4. ตรวจใน `GET /Admin/Secret/Service?code=…`:
   - `TblActivity` Line 1 เริ่มที่ ContactStart
   - `GET /Admin/Secret/Contacts`: ContactEnd = เวลาบันทึกเรื่องที่ 2
