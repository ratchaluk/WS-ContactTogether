# หน่วยงาน: `Created` / `Updated` เปลี่ยนเป็นวันที่ (10 ธ.ค. 2026) — ผลกระทบ Frontend

**สรุป: frontend ไม่ต้องแก้โค้ด** รูปแบบ request / response ของทุก API เหมือนเดิม
ที่ต้องรู้มีเรื่องเดียว คือช่วงก่อน deploy backend ตัวใหม่ (ข้อ 2)

> อ้างอิงโค้ด: `Models/TblOrganization.cs`, `Models/TblOrganizationGroup.cs`, `Data/ApplicationDbContext.cs`,
> `Controllers/AdminController.cs` (`NowToSecond`) — branch `organization-datetime2`

## 1. อะไรเปลี่ยน

ใน DB คอลัมน์ `Created` / `Updated` ของ `TblOrganization` และ `TblOrganizationGroup` เปลี่ยนจากข้อความ
(`02/17/2014 14:41`) เป็นวันที่ `datetime2(0)` (เวลาไทย เต็มวินาที) ข้อมูลเดิมแปลงครบทุกแถว backend ปรับ model ให้ตรงแล้ว

## 2. ผลต่อหน้าจอ

| API | ก่อน deploy backend ตัวใหม่ | หลัง deploy |
|---|---|---|
| `GET /Admin/GetOrganization` | ใช้ได้ | ใช้ได้ เหมือนเดิม |
| `GET /ListOfValues/GetOrganization` (drop-down) | ใช้ได้ | ใช้ได้ เหมือนเดิม |
| `POST /Admin/AddOrganization` | ใช้ได้ | ใช้ได้ เหมือนเดิม |
| `PUT /Admin/UpdateOrganization` | **500** (backend อ่านแถวไม่ได้ เพราะ DB เปลี่ยนก่อนโค้ด) | ใช้ได้ เหมือนเดิม |
| `DELETE /Admin/DeleteOrganization` | **500** สาเหตุเดียวกัน | ใช้ได้ เหมือนเดิม |
| หน้าเปิด/แก้/ค้นหาเรื่อง, รายงาน | ใช้ได้ | ใช้ได้ เหมือนเดิม |

ถ้าทดสอบหน้า admin หน่วยงานแล้วแก้ไขหรือลบได้ 500 ให้เช็กก่อนว่า backend ที่เรียกเป็นตัวที่มีการแก้นี้แล้วหรือยัง
**ไม่ต้องแก้ฝั่ง frontend** และไม่ต้องเปลี่ยนข้อความ error (ข้อความ 500 เดิมใช้ได้)

## 3. ทำไมไม่ต้องแก้

- ไม่มี API ไหนส่ง `created` / `updated` ของหน่วยงานออกไป: `AdminOrganization` มีแค่
  `id`, `refId`, `nameTh`, `nameEn`, `remark`, `isDefault`, `isEnable` (+ `refNameTh` ในตาราง) ดู [Organization.md](Organization.md)
- ไม่มี API ไหนรับวันที่ของหน่วยงานจาก frontend backend ใส่ให้เองตอนเพิ่ม/แก้/ลบ
- `TblOrganizationGroup` ไม่มี API ไหนใช้ (`organizationGroup` ในหน้าค้นหาเรื่องคือ id กระทรวงใน `TblOrganization` คนละตาราง)
- `types/` และ `lib/` ของ `mui-next-gcc` ไม่มี field `created` / `updated` ของหน่วยงาน (ตรวจ 10 ธ.ค.)

## 4. การเปลี่ยนแปลงอื่นของวันเดียวกันที่ frontend ต้องทำ (คนละเรื่องกับไฟล์นี้)

- ลบกระทรวง = ปิดกรมใต้มันทั้งหมด, `AddNewService` / `UpdateService` ตอบ 400 `errors.OrganizationId` เมื่อส่งหน่วยงานที่ปิดแล้ว
  ดู [Organization.md](Organization.md) ข้อ 3.4, [AddNewService.md](AddNewService.md), [UpdateService.md](UpdateService.md)
- `GET /ListOfValues/GetServiceType` ถูกลบ (frontend ใช้ `GetCategory` อยู่แล้ว) — branch `remove-getservicetype-alias`
