# Plan: สิทธิ์ผู้ใช้ตาม role (TblRole / TblPage / TblRolePage)

> **สถานะ (2026-12-24):** ตัดสินครบแล้ว และ backend ทำเสร็จตามแบบนี้ (คู่มือ frontend: [Permission.md](Permission.md))
> - ทีมนำเข้า `TblPage`, `TblRole` และ `TblRolePage` จากระบบเก่าเมื่อ 23 ธ.ค. แล้ว
> - สคริปต์เติมข้อมูล [sql/patch-role-permission.sql](sql/patch-role-permission.sql) ทดสอบบน LocalDB แล้ว **ยังไม่ได้รันบน DB จริง**
> - `Permissions:Enforce` ยังเป็น `false` เปิดหลังรันสคริปต์และ frontend พร้อม (ข้อ 7)

## Context

ผู้ใช้ส่งรูปที่กำหนดว่าแต่ละกลุ่มเห็นแท็บใดบ้าง และให้ยึดเงื่อนไขของระบบเก่า (`2022GCC_Production`)

| กลุ่มในรูป | หน้าแรก | รับสาย | ค้นหา | ผู้ติดต่อ | บริการ | รายงาน | ผู้ดูแลระบบ |
|---|---|---|---|---|---|---|---|
| Sup และ Chief | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| QA&QS และ Report (ทีมรายงาน) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | – |
| Agent | ✓ | ✓ | ✓ | ✓ | ✓ | – | – |

รูปยังมีข้อกำหนดเพิ่มอีกข้อ คือ "เพิ่มสิทธิ์ให้ QA@QS สามารถยกเลิกเคสได้" ซึ่งหมายถึงเมนูย่อย "ยกเลิกเคส ( Cancel )" ใต้แท็บผู้ดูแลระบบ

**สิ่งที่ผู้ใช้ตัดสินแล้ว**

| วันที่ | เรื่อง | ข้อสรุป |
|---|---|---|
| 22 ธ.ค. | System Admin และ Super User | ได้ทุกแท็บ และยกเลิกเคสได้ |
| 23 ธ.ค. | แท็บผู้ดูแลระบบ | ตรวจสิทธิ์**รายเมนูย่อย**ตามข้อมูลที่นำเข้า (แบบระบบเก่า) แทนข้อตกลงเดิมเมื่อ 22 ธ.ค. ที่นับทั้งแท็บเป็นหน้าเดียว |
| 23 ธ.ค. | ข้อมูลที่ไม่ตรงกับรูป | เขียนสคริปต์ SQL ให้ทีมตรวจแล้วรันเอง |
| 23 ธ.ค. | ยกเลิกเคส | ให้ System Admin, Super User, QA และ QS เท่านั้น ไม่ให้ Supervisor และ Chief |
| 24 ธ.ค. | สถานะเมื่อยกเลิกเคส | ทางที่ 2 ในข้อ 6: "ทำซ้ำ" เป็นประเภท `CANCEL` และตั้ง `DateClosed` |
| 24 ธ.ค. | เมนูย่อยของ Super User | 5 หน้าตามข้อมูลเก่า ไม่เพิ่ม |
| 24 ธ.ค. | Supervisor - OTO | นับเป็น "Sup" ได้สิทธิ์ชุดเดียวกับ Supervisor |
| 24 ธ.ค. | QA | ใช้ flag ชุดเดียวกับ QS |

**สภาพของระบบใหม่ก่อนทำ (23 ธ.ค.)**
- token มี claim `role` (= `TblEmployee.RoleId`) อยู่แล้ว แต่ยังไม่มี endpoint ไหนตรวจสิทธิ์รายหน้า
- `AdminController` มีแค่ `[Authorize]` คือ login แล้วเรียกได้ทุกคน
- `ReportController` เรียกได้โดยไม่ต้อง login เพราะ `[Authorize]` ถูก comment ไว้ระหว่างทดสอบ
- [UserManagementController.cs](../Controllers/UserManagementController.cs) `UpdateEmployee` เปลี่ยน role ของตัวเองได้ ผู้ใช้ทุกคนจึงยกระดับสิทธิ์ตัวเองได้
- frontend (`mui-next-gcc` `lib/data/nav.ts`) แสดงทุกแท็บให้ทุกคน

---

## 1. ระบบเก่าทำงานอย่างไร

### 1.1 ตาราง
| ตาราง | หน้าที่ | คอลัมน์สำคัญ |
|---|---|---|
| `TblPage` | ทะเบียนหน้า | `PageFileName` (ชื่อไฟล์หรือโฟลเดอร์ที่ใช้จับกับ URL), `ControlId` (id ของเมนูที่จะแสดง คั่นหลายค่าด้วย `,` ได้), `PageAdmin` |
| `TblRole` | บทบาท | `LevelSecretId` (ระดับชั้นความลับ), `IsDefault`, `IsAdmin` |
| `TblRolePage` | role × หน้า | flag 8 ตัว: `IsOpen`, `IsInsert`, `IsUpdate`, `IsDelete`, `IsSearch`, `IsDownload`, `IsPrint`, `IsAdmin` และ `IsEnable` |

### 1.2 ตอน login
`Authentication/Authentication.aspx.cs` `SetSession` ทำงานดังนี้
- โหลดแถว `TblRolePage` ของ role ที่ `Is_Open = T` และหน้าที่เปิดใช้งาน
- เก็บแต่ละแถวเป็น `"{Control_ID}:{Page_Name}:{Page_ID}"` ไว้ใน session
- **ผลคือ** role และสิทธิ์ถูกจำไว้ตั้งแต่ตอน login ถ้าเปลี่ยน role จะมีผลเมื่อ login รอบถัดไป

### 1.3 การแสดงเมนู
- **แท็บบน** (`Share/BackEnd_V1.Master` `menuControl()`)
  - แสดง div `home`, `contact` (รับสาย), `search`, `account` (ผู้ติดต่อ), `service`, `report` และ `admin`
  - div จะแสดงเมื่อ id ของมันปรากฏอยู่ในข้อความ `Control_ID` ที่ต่อกันไว้ (จับแบบ substring)
- **เมนูย่อยของผู้ดูแลระบบ** (`Share/admin_V1.Master.cs:43-55`)
  - `trGender` … `trCancel` จะแสดงเมื่อ `Control_ID` ของแถวใดแถวหนึ่งระบุชื่อนั้น
- **ปลายทางของแต่ละเมนู** (`Share/Script/masterScript.js`)

  | เมนู | ปลายทาง |
  |---|---|
  | รับสาย | `../Calls/Calls.aspx` |
  | ค้นหา | `../Search/` |
  | ผู้ติดต่อ | `../Account/` |
  | บริการ | `../Service/` |
  | ยกเลิกเคส | `Admin/CancelCase.aspx` |

### 1.4 การตรวจสิทธิ์รายหน้า
ทุกหน้ามี `CheckSettingRolePage()` เหมือนกัน (ตัวอย่างที่ `Admin/Employee.aspx.cs:136-181`)
1. ตัด URL เอาชื่อไฟล์ เช่น `Employee.aspx` ถ้าเป็น `Default.aspx` จะใช้ชื่อโฟลเดอร์แทน เช่น `Admin`
2. หา `TblPage` ด้วย `PageRepo.GetPageIDbyName` (`PageRepo.cs:52-59`) ซึ่งเลือกแถวแรกที่ชื่อจาก URL มี `Page_File_Name` เป็นส่วนหนึ่ง (substring)
3. หาแถว `TblRolePage` ของ role นั้น ถ้าไม่มีแถว หรือ `Is_Open = F` จะพาไป `~/Home/`
4. flag อื่นถูกเก็บลง hidden field เพื่อซ่อนหรือแสดงปุ่ม
   - ตัวอย่าง: หน้ายกเลิกเคสแสดงปุ่มบันทึกเมื่อ `Is_Insert = T`
   - **หน้ารายงานตรวจแค่ `Is_Open`** ใครเข้าหน้านี้ได้จะเห็นรายงานทุกตัว

บางหน้าอ่านสิทธิ์ของหน้าอื่นด้วย
- หน้ารับสายใช้สิทธิ์ Insert ของ Account และ Service
- หน้า ViewService และ DeleteSR ใช้ flag ของหน้า Activity
- `BroadcastRepo` ใช้ `Is_Admin` ของหน้า Broadcast ในการตัดสินว่าจะเห็นประกาศทั้งหมดหรือไม่

### 1.5 หน้าจัดการสิทธิ์
- **Role** (`Admin/Role.aspx.cs`)
  - ถ้าไม่กรอก `Name_EN` จะใช้ชื่อไทยแทน
  - ระดับชั้นความลับเลือกได้เฉพาะระดับประเภท SECRET
  - default มีได้ role เดียว (`RoleRepo.SetIsDefaultF`)
  - `Is_Admin` เก็บและแสดงอย่างเดียว ไม่มีโค้ดส่วนใดใช้ตัดสินสิทธิ์
  - ลบ = ตั้ง `Is_Enable = F`
- **RolePage** (`Admin/RolePage.aspx.cs`): แก้สิทธิ์ทั้งชุดต่อ role ตอนบันทึกจะลบแถวเดิมของ role นั้นทิ้งจริงทั้งหมดแล้วใส่ชุดใหม่
- **Page** (`Admin/Page.aspx.cs`): เพิ่มและแก้ทะเบียนหน้า ลบ = ตั้ง `Is_Enable = F`
- **Employee** (`Admin/Employee.aspx.cs:328-351`): รายการ role ให้เลือกเฉพาะ role ที่ `TblLevel.Multiplier` ของระดับชั้นความลับ**ไม่สูงกว่า**ของผู้ทำรายการ
  - ระดับที่มี: ปกติ = 1, ลับ = 2, ลับที่สุด = 4
  - ระบบเก่าใช้วิธีนี้กันไม่ให้คนระดับต่ำตั้ง role ที่สูงกว่าตัวเองให้คนอื่น

### 1.6 โปรไฟล์ของตัวเอง
`Home/Default.aspx.cs`
- **แก้ได้:** รหัสผ่าน (ต้องใส่รหัสเดิม), เพศ, คำนำหน้า, ชื่อไทยและอังกฤษ, ตำแหน่ง, ข้อมูลติดต่อ, ภาษา, จำนวนแถวต่อหน้า, วันเกิด, รูป
- **แก้ไม่ได้:** role, หน่วยงาน, วันเริ่มงานและวันสิ้นสุด, สถานะ, กลุ่ม

### 1.7 ยกเลิกเคส
`Admin/CancelCase.aspx.cs` `btnSave_Click` → `ServiceRepo.cancelListCase` (`ServiceRepo.cs:1110`)
- รับรหัสเรื่องที่คั่นด้วย `,` แล้วทำ SQL นี้ทีละรหัส
  ```sql
  update tbl_service set Status_ID = 'ED219C0783D7F81CC6B4E2466A678480', Updated = sysdate(), Updated_By = '{user}' where Code = '{code}'
  ```
- สถานะ `ED219C…` คือ **"ทำซ้ำ"** ซึ่งอยู่ใต้สถานะหลัก "ยกเลิก"
- ไม่กรอง `Is_Enable` และไม่ตรวจสถานะเดิม ยกเลิกเรื่องที่ปิดแล้วก็ได้
- ไม่ตั้ง `Date_Closed` และไม่เพิ่มบรรทัดงาน
- ข้อความตอบกลับ: "ปรับปรุงข้อมูลเรียบร้อยแล้ว จำนวน {0} เคส"

### 1.8 สิ่งที่ไม่ยกมาระบบใหม่
- `ServiceRepo.CheckSecretByID` ซ่อนเรื่องตามระดับชั้นความลับ แต่ไม่มีโค้ดไหนเรียกใช้
- การจับคู่หน้าแบบ substring มีจุดผิดพลาดได้ ระบบใหม่จะอ้างหน้าด้วย code ที่ตรงกันทุกตัวอักษร

---

## 2. ข้อมูลที่นำเข้า (ตรวจเมื่อ 2026-12-23 ด้วย query แบบอ่านอย่างเดียว)

**จำนวนแถว:** `TblPage` 24, `TblRole` 15 (id เดิมทุกแถว พนักงานจึงไม่ต้องย้าย role), `TblRolePage` 94

### 2.1 หน้า (`TblPage`)
| ประเภท | `PageFileName` (= code ที่ระบบใหม่ใช้) |
|---|---|
| แท็บ 7 หน้า | `Home`, `Calls` (ชื่อในตาราง "การติดต่อ" = รับสาย), `Search`, `Account`, `Service`, `Report`, `Admin` |
| ไม่ใช่แท็บ | `Activity` (สิทธิ์ของงานในเรื่อง ระบบเก่าใช้ในหน้า ViewService) |
| เมนูย่อยของผู้ดูแลระบบ เปิดใช้งาน 14 หน้า | `Area`, `Broadcast`, `Category`, `Channel`, `Employee`, `Gender`, `Group`, `Level`, `Organization`, `Page`, `Role`, `RolePage`, `Session`, `Status` |
| เมนูย่อยของผู้ดูแลระบบ ปิดใช้งาน | `Marital`, `Religion` |
| **ไม่มี** | `CancelCase` (`trCancel`) |

- `ControlId` เป็น id ชุดเก่า เช่น `pnlMHome,imgHome,tdHome` หรือ `tdAdmin` ซึ่ง frontend ใหม่ไม่ได้ใช้
- **ระบบใหม่อ้างหน้าด้วย `PageFileName`**

### 2.2 role และผู้ใช้
| role (NameEn) | ระดับชั้นความลับ | ผู้ใช้ที่เปิดใช้งาน | แถวสิทธิ์ |
|---|---|---|---|
| Agent | ปกติ | 309 | 6 |
| Chief | ปกติ | 48 | 9 |
| Super User | ปกติ | 27 | 12 |
| System Admin | ลับที่สุด | 19 | 21 |
| QA | ปกติ | 6 | **0** |
| Quality Service (QS) | ปกติ | 6 | 7 |
| Supervisor | ลับ | 5 | 9 |
| Reporter (ผู้ดูแลรายงาน) | ปกติ | 0 | 2 |
| Manager | ลับที่สุด | 0 (ที่ปิดใช้งานแล้ว 1) | 11 (ซ้ำ 1) |
| Portal, Test | ปกติ | 0 | 6, 11 |
| Killer, Network Admin, Supervisor - OTO, s | ปกติ (`s` มี `LevelSecretId = 'T'` ซึ่งไม่ใช่ id ของระดับใด) | 0 | 0 |

### 2.3 แท็บที่ได้ เทียบกับรูป
| role | ที่นำเข้า | ตามรูปและที่ตัดสินแล้ว | ส่วนที่ไม่ตรง |
|---|---|---|---|
| System Admin | 7 แท็บ | 7 แท็บ + ยกเลิกเคส | ขาด CancelCase |
| Super User | 6 แท็บ (ไม่มี Report) | 7 แท็บ + ยกเลิกเคส | ขาด Report และ CancelCase |
| Supervisor | 6 แท็บ (ไม่มี Report) | 7 แท็บ | ขาด Report |
| Chief | 7 แท็บ | 7 แท็บ | ตรง |
| QA | **ไม่มีเลย** | 6 แท็บ + ยกเลิกเคส | ขาดทั้งหมด ถ้าเปิดการตรวจสิทธิ์ ผู้ใช้ 6 คนจะเข้าระบบไม่ได้ |
| Quality Service | 6 แท็บ | 6 แท็บ + ยกเลิกเคส | ขาด CancelCase |
| Reporter | Home, Report | 6 แท็บ | ขาด Calls, Search, Account, Service |
| Agent | 5 แท็บ | 5 แท็บ | ตรง |

### 2.4 เมนูย่อยของผู้ดูแลระบบที่นำเข้า
| role | เมนูย่อย |
|---|---|
| System Admin | Broadcast, Category, Channel, Employee, Gender, Group, Level, Organization, Page, Role, RolePage, Session, Status (ไม่มี Area) |
| Super User | Broadcast, Employee, Group, Organization, Session |
| Supervisor | Broadcast, Session |
| Chief | Broadcast |
| Manager | Broadcast (2 แถว), Employee, Session |
| Test | Employee, Gender, Session |

**ข้อสรุปจากตารางนี้**
- ถ้านับทั้งแท็บผู้ดูแลระบบเป็นหน้าเดียว Chief 48 คนจะแก้ role, สิทธิ์, สถานะ และประเภทบริการได้ทันที ซึ่งระบบเก่าไม่ให้ทำ
- เหตุนี้จึงตัดสินเมื่อ 23 ธ.ค. ให้ตรวจสิทธิ์รายเมนูย่อย

### 2.5 คุณภาพข้อมูล
- **ใช้ได้**
  - ไม่มีแถวที่ชี้ไปหา role หรือหน้าที่ไม่มีอยู่จริง
  - id ทุกแถวเป็นเลขฐานสิบหกตัวพิมพ์ใหญ่ 32 ตัว
  - flag มีค่าแค่ `T`/`F`
  - `PageFileName` ไม่ซ้ำกัน
  - พนักงานที่เปิดใช้งานอยู่ทุกคนมี role ที่มีอยู่จริง
- **ไม่เรียบร้อย:** Manager / Broadcast มี 2 แถว (`464342660B524D88AA4F156B23C64AA2` และ `A52A3F720C014D0FB1E0DE8DC052DD0A`) flag เหมือนกันทั้งสองแถว
- **flag แต่ละ role ต่างกัน ซึ่งเป็นค่าจริงจากระบบเก่า** ตัวอย่างเช่น
  - Report ของ Chief: `IsDownload = F`, `IsPrint = F`
  - Page ของ System Admin: `IsDelete = F`
  - Account ของ QS: `IsInsert = F`

---

## 3. สิทธิ์เป้าหมายหลังรันสคริปต์

สคริปต์ [sql/patch-role-permission.sql](sql/patch-role-permission.sql) ทำงานดังนี้
- เพิ่มเฉพาะแถวที่ยังไม่มี ไม่แก้แถวที่นำเข้ามา
- ลบแถวซ้ำ
- แก้ `IsType` ของสถานะ "ทำซ้ำ" (ข้อ 6)
- รันซ้ำได้ รอบที่สองจะไม่มีแถวเพิ่ม

| role | Home | Calls | Search | Account | Service | Report | Admin | CancelCase | เมนูย่อยของผู้ดูแลระบบ |
|---|---|---|---|---|---|---|---|---|---|
| System Admin | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | **+** | 13 หน้าเดิม และ **+ Secret** |
| Super User | ✓ | ✓ | ✓ | ✓ | ✓ | **+** | ✓ | **+** | Broadcast, Employee, Group, Organization, Session |
| Supervisor | ✓ | ✓ | ✓ | ✓ | ✓ | **+** | ✓ | – | Broadcast, Session |
| Supervisor - OTO | **+** | **+** | **+** | **+** | **+** | **+** | **+** | – | **+** Broadcast, Session (และ **+ Activity**) |
| Chief | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | – | Broadcast |
| QA | **+** | **+** | **+** | **+** | **+** | **+** | – | **+** | – (และ **+ Activity**) |
| Quality Service | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | – | **+** | – |
| Reporter | ✓ | **+** | **+** | **+** | **+** | ✓ | – | – | – |
| Agent | ✓ | ✓ | ✓ | ✓ | ✓ | – | – | – | – |

`+` คือแถวที่สคริปต์เพิ่ม
- **หน้าใหม่ 2 หน้า**
  - `CancelCase` (ยกเลิกเคส, `ControlId` = `trCancel`)
  - `Secret` (ตรวจข้อมูล ซึ่งเป็นหน้าของระบบใหม่)
  - ทั้งสองหน้ามี `PageAdmin = T`
- **flag ของแถวที่เพิ่ม** เขียนไว้ทีละแถวในสคริปต์
  - QA และ Reporter ใช้ flag ชุดเดียวกับ Quality Service
  - Supervisor - OTO ใช้ flag ชุดเดียวกับ Supervisor
  - CancelCase: Open, Insert, Update = T
  - Report ของ Super User และ Supervisor: Open, Search, Download, Print = T
- **role อื่น** (Manager, Portal, Test, Killer, Network Admin, s) คงตามข้อมูลที่นำเข้า ทุก role ไม่มีผู้ใช้ที่เปิดใช้งานอยู่

---

## 4. API

ทุก endpoint ใช้ house style เดิม
- flag เป็นข้อความ `"T"`/`"F"`
- ตอบ error ด้วย `ValidationProblem` หรือ `MessageResponse`
- `CreatedBy`/`UpdatedBy` เอาจาก claim `sub`
- มี `[EndpointSummary]`/`[EndpointDescription]` ภาษาไทย

### 4.1 `GET /UserManagement/GetMyPermission`
- **ผู้ที่เรียกได้:** ทุกคนที่ login แล้ว
- **ใช้ทำอะไร:** frontend เรียกหลัง login และเมื่อเปิดแอปใหม่ เพื่อสร้างเมนูและกันหน้าที่ไม่มีสิทธิ์
- **ข้อมูลที่ส่งกลับ:** ทุกหน้าที่ role ของผู้เรียกเปิดได้ คือแถวที่ `IsOpen = T` และ `IsEnable = T` ซึ่งหน้าเปิดใช้งานอยู่ ครอบคลุมแท็บ เมนูย่อย และ Activity
- **role ที่ใช้:** อ่านจาก claim `role` ของ token เหมือนระบบเก่าที่จำ role ไว้ตอน login (ดูข้อ 5.4)

```json
{
  "roleId": "DA48453D87C0448B97F796245B57D2A8",
  "roleNameTh": "Chief",
  "roleNameEn": "Chief",
  "pages": [
    { "code": "Home", "nameTh": "หน้าหลัก", "nameEn": "Home", "pageAdmin": "F",
      "isOpen": "T", "isInsert": "T", "isUpdate": "T", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" },
    { "code": "Admin", "nameTh": "ผู้ดูแลระบบ", "nameEn": "Admin", "pageAdmin": "T",
      "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" },
    { "code": "Broadcast", "nameTh": "ประชาสัมพันธ์", "nameEn": "Broadcast", "pageAdmin": "T",
      "isOpen": "T", "isInsert": "T", "isUpdate": "T", "isDelete": "T",
      "isSearch": "T", "isDownload": "F", "isPrint": "F", "isAdmin": "F" }
  ]
}
```
ตัวอย่างนี้ตัดหน้า Calls, Search, Account, Service, Report และ Activity ออกเพื่อให้สั้น

**วิธีที่ frontend ควรใช้**
- จับคู่ `code` กับเมนูของตัวเอง เช่น `Calls` → `/calls` และ `Category` → เมนู category
- แสดงแท็บผู้ดูแลระบบเมื่อมี `Admin` และในแท็บนั้นแสดงเฉพาะเมนูย่อยที่มี `code`
- ถ้า `pages` ว่าง ให้แสดงหน้าแจ้งว่าไม่มีสิทธิ์ใช้งาน

### 4.2 `GET /Admin/GetPage`
- **สิทธิ์ที่ต้องมี:** `Page`
- **ข้อมูลที่ส่งกลับ:** ทะเบียนหน้าทั้งหมด รวมหน้าที่ปิดใช้งาน ไว้ใช้เป็นหัวตารางของหน้ากำหนดสิทธิ์
- **อ่านอย่างเดียว ไม่มี Add/Update/Delete:** โค้ดอ้างหน้าด้วย code อยู่แล้ว การเพิ่มหน้าใหม่จึงต้องแก้โค้ดด้วยทุกครั้ง

```json
[ { "id": "8AAE99D2FE974A98B8D8B5C2EBAB9D2D", "code": "Admin", "nameTh": "ผู้ดูแลระบบ", "nameEn": "Admin",
    "pageAdmin": "T", "isEnable": "T" } ]
```

### 4.3 Role: `GetRole` / `AddRole` / `UpdateRole` / `DeleteRole` (ใน `AdminController`)
- **สิทธิ์ที่ต้องมี:** หน้า `Role` โดยใช้ flag ตาม action (Open / Insert / Update / Delete)
- **`GET /Admin/GetRole`**
  - คืนทุก role รวมที่ปิดใช้งาน
  - มี `employeeCount` (จำนวนพนักงานที่เปิดใช้งานอยู่) ให้หน้าจอเตือนก่อนปิด role
  - เป็นคนละตัวกับ `ListOfValues/GetRole` ซึ่งเป็น drop-down ที่คืนเฉพาะ role ที่เปิดใช้งาน
- **body ของ `POST AddRole` และ `PUT UpdateRole?id=`:** `{ "nameTh", "nameEn"?, "levelSecretId", "isDefault", "isAdmin", "isEnable" (เฉพาะแก้) }`
- **กฎที่ยกมาจากระบบเก่า**
  - ถ้า `nameEn` ว่างจะใช้ `nameTh`
  - `levelSecretId` ต้องเป็น `TblLevel` ที่ `LevelType = SECRET` และเปิดใช้งาน
  - `isDefault = "T"` จะล้างค่า default ของ role อื่น ภายใต้ app lock แบบเดียวกับ `ClearOtherDefaultGendersAsync`
  - `isAdmin` เก็บค่าอย่างเดียว
  - `Created`/`Updated` เป็นข้อความ `MM/dd/yyyy HH:mm` (`AdminController.LegacyNow()`)
- **กฎที่เพิ่มใหม่**
  - **ปิด role ไม่ได้ถ้ายังมีพนักงานที่เปิดใช้งานอยู่** ตอบ 409 พร้อมจำนวนพนักงาน
  - ปิด role ของตัวเองไม่ได้
  - **ตอนแก้ `nameEn` ต้องแสดงคำเตือน:** กฎเปิดเรื่องซ้ำหลัง 60 นาที (`ServicesController.LateReopenRoleNames`) จับ role จาก `NameEn` ว่า "System Admin", "Supervisor" หรือ "Super User" ถ้าเปลี่ยนชื่อ กฎนี้จะใช้ไม่ได้

### 4.4 สิทธิ์ต่อหน้า: `GET /Admin/GetRolePage` และ `PUT /Admin/UpdateRolePage`
- **สิทธิ์ที่ต้องมี:** หน้า `RolePage`
- **`GET /Admin/GetRolePage?roleId=`** คืนทุกหน้าที่เปิดใช้งาน พร้อม flag ของ role นั้น หน้าที่ role ยังไม่มีแถวจะมี `hasRow: false` และ flag เป็น `"F"` ทั้งหมด

```json
{
  "roleId": "DA48453D87C0448B97F796245B57D2A8", "roleNameTh": "Chief", "roleNameEn": "Chief",
  "pages": [
    { "pageId": "06D2FCD86CB4484C9B4C68558C17ED51", "code": "Report", "nameTh": "รายงาน", "pageAdmin": "F",
      "hasRow": true, "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" },
    { "pageId": "0DF8E0FD66F749FA8C1FABAAA7BC25D6", "code": "Role", "nameTh": "สิทธิ์", "pageAdmin": "T",
      "hasRow": false, "isOpen": "F", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" }
  ]
}
```

- **`PUT /Admin/UpdateRolePage`** แทนที่สิทธิ์ทั้งชุดของ role นั้น หน้าที่ไม่ได้ส่งมาจะถูกลบแถว

```json
{ "roleId": "DA48453D87C0448B97F796245B57D2A8",
  "pages": [ { "pageId": "06D2FCD86CB4484C9B4C68558C17ED51", "isOpen": "T", "isInsert": "F", "isUpdate": "F",
               "isDelete": "F", "isSearch": "T", "isDownload": "T", "isPrint": "T", "isAdmin": "F" } ] }
```
- **วิธีบันทึก**
  - ทำใน transaction เดียว ใต้ app lock `RolePage:{roleId}`
  - ผลเหมือนระบบเก่าที่ลบแล้วใส่ใหม่ทั้งชุด แต่แถวที่ไม่เปลี่ยนคง `Created`/`Updated` เดิม และไม่แตะแถวของหน้าที่ปิดใช้งาน
- **กฎ**
  - role ต้องมีอยู่จริง
  - หน้าต้องมีอยู่จริงและไม่ซ้ำกันในคำขอ
  - flag ต้องเป็น `T`/`F`
  - **ห้ามถอดสิทธิ์เปิดหรือแก้หน้า `RolePage` ออกจาก role ของตัวเอง** ไม่อย่างนั้นจะไม่มีใครแก้สิทธิ์คืนได้ ตอบ 409
- **หลังบันทึก:** ล้าง cache ของ role นั้น (ข้อ 5.1)

### 4.5 `POST /Services/CancelServices`
- **สิทธิ์ที่ต้องมี:** หน้า `CancelCase`
- **ทำไมอยู่ใน `ServicesController`:** ถ้าอยู่ใน `AdminController` QA และ QS ซึ่งไม่มีแท็บผู้ดูแลระบบจะดูผิดที่ แต่เงื่อนไขที่ใช้จริงคือสิทธิ์หน้า `CancelCase` อยู่แล้ว

```json
{ "codes": ["69122200007", "69122200008", "69000000000"] }
```
```json
{
  "message": "ปรับปรุงข้อมูลเรียบร้อยแล้ว จำนวน 1 เคส",
  "cancelledCodes": ["69122200007"],
  "notFoundCodes": ["69000000000"],
  "skippedCodes": [ { "code": "69122200008", "reason": "เรื่องนี้ปิดหรือยกเลิกไปแล้ว" } ]
}
```
- **ข้อมูลที่รับ**
  - ตัดช่องว่างหน้าและหลังรหัส ตัดรหัสที่ซ้ำ
  - รับไม่เกิน 100 รหัสต่อครั้ง เกินจะตอบ 400
  - frontend ตัดข้อความที่คั่นด้วย `,` เป็นรายการเองได้ เหมือนช่องกรอกของระบบเก่า
- **รหัสที่ยกเลิกไม่ได้**
  - ไม่พบรหัส หรือเรื่องมี `IsEnable = F` → อยู่ใน `notFoundCodes`
  - เรื่องที่ปิดหรือยกเลิกไปแล้ว → อยู่ใน `skippedCodes` (ต่างจากระบบเก่า ดูข้อ 6.3)
  - **รหัสที่มีเรื่องเปิดอยู่มากกว่า 1 เรื่อง** → อยู่ใน `skippedCodes` ให้ยกเลิกจากหน้าเรื่อง
    - ตรวจเมื่อ 24 ธ.ค. มีรหัสซ้ำกัน 54 รหัส ในนั้น 13 รหัสมีเรื่องเปิดอยู่มากกว่า 1 เรื่อง
    - ระบบเก่าจะยกเลิกทุกเรื่องของรหัสนั้น ซึ่งอาจปิดเรื่องที่ไม่เกี่ยวข้องไปด้วย
- **ถ้า "ทำซ้ำ" ใน DB ยังไม่ใช่ `CANCEL`** (ยังไม่ได้รันสคริปต์) ตอบ 409 และไม่บันทึกอะไร
- **สิ่งที่เขียนลง DB**
  - สถานะและ `DateClosed` ตามทางเลือกในข้อ 6
  - `Updated` และ `UpdatedBy` (จาก `sub`)
- **หลังบันทึก:** เรียก `NotifyInbox` ด้วย reason `updated` (ค่าที่มีอยู่แล้ว ใช้กับการปิดเรื่อง) ให้เจ้าของงานที่ยังไม่รับงาน ตามกฎใน CLAUDE.md ที่ว่าโค้ดที่เปลี่ยนสถานะเปิด/ปิดของเรื่องต้องแจ้ง inbox

### 4.6 การเปลี่ยน endpoint เดิมของพนักงาน
- **`AddEmployee`** ต้องมีสิทธิ์หน้า `Employee` และ flag Insert
  - **กฎระดับชั้นความลับ** (ตามระบบเก่า): `Multiplier` ของ role ที่จะตั้งให้ ต้องไม่สูงกว่าของ role ผู้ทำรายการ
  - role ที่หาระดับไม่เจอ (เช่น `s`) ห้ามตั้งให้ใคร
  - ผิดกฎตอบ 403
- **`GetAllEmployee`** ต้องมีสิทธิ์หน้า `Employee`
- **`GetEmployeeById`** ถ้าเป็น id ของตัวเองเรียกได้เสมอ ถ้าเป็นคนอื่นต้องมีสิทธิ์หน้า `Employee`
- **`UpdateEmployee`**
  - **แก้ข้อมูลตัวเองโดยไม่มีสิทธิ์หน้า `Employee`:** เปลี่ยนได้เฉพาะช่องโปรไฟล์ตามข้อ 1.6
    - ช่องที่เปลี่ยนได้: `genderId`, คำนำหน้าและชื่อทั้งไทยและอังกฤษ, `birthdate`, `contactDetail`, `position`, `defaultLanguage`, `defaultRowPerPage`
    - ช่องต่อไปนี้จะใช้ค่าเดิมใน DB โดยไม่ตอบ error เพื่อให้ dialog โปรไฟล์ของ frontend ที่ส่งทุกช่องยังใช้ต่อได้: `roleId`, `organizationId`, `dateHire`, `dateExpire`, `isEnable`, `groupIds`
  - **แก้คนอื่น:** ต้องมีสิทธิ์หน้า `Employee` และ flag Update ถ้าเปลี่ยน role ต้องผ่านกฎระดับชั้นความลับเหมือน `AddEmployee`
  - **มีสิทธิ์หน้า `Employee` แต่แก้ตัวเอง:** เปลี่ยน role ของตัวเองไม่ได้ (ตอบ 403) กฎเดิมที่ห้ามปิดบัญชีตัวเองยังอยู่
- **`ListOfValues/GetRole?assignable=true`**
  - คืนเฉพาะ role ที่ผู้เรียกตั้งให้คนอื่นได้ตามกฎระดับชั้นความลับ ใช้เป็น drop-down ในฟอร์มพนักงาน
  - ถ้าไม่ส่ง `assignable` จะทำงานเหมือนเดิม
- **ผลที่เห็นได้จากกฎระดับชั้นความลับ:** Super User (ระดับปกติ) ตั้ง Supervisor (ลับ) หรือ System Admin (ลับที่สุด) ให้ใครไม่ได้ ซึ่งตรงกับระบบเก่า

### 4.7 รูปแบบเมื่อไม่มีสิทธิ์
- ตอบ **403** พร้อม `MessageResponse`
  ```json
  { "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }
  ```
- ไม่มี token, token หมดอายุ หรือ logout แล้ว ยังตอบ 401 แบบไม่มี body เหมือนเดิม

---

## 5. การบังคับใช้สิทธิ์

### 5.1 กลไก
- **attribute `[RequirePage("Code")]`** เลือกระบุ flag ได้ เช่น `[RequirePage("Gender", PageRight.Insert)]` แล้วให้ authorization handler ใน `Auth/` เป็นผู้ตรวจ
- **`IPagePermissionService`**
  - อ่านสิทธิ์ของ role จาก `TblRolePage` ที่ join กับ `TblPage` โดยใช้เฉพาะแถวที่เปิดใช้งาน
  - cache สิทธิ์ทั้งชุดของแต่ละ role ใน `IMemoryCache` ราว 60 วินาที
  - ล้าง cache ของ role นั้นเมื่อมีการบันทึก `UpdateRolePage`, `UpdateRole` หรือ `DeleteRole`
- **`AlwaysEnforce`** ตอบ 403 แม้ `Permissions:Enforce` เป็น `false` ใช้กับ `AddRole`, `UpdateRole`, `DeleteRole`, `UpdateRolePage` และ `CancelServices`
  - **เหตุผล:** เป็น endpoint ใหม่ที่ยังไม่มีใครใช้ ถ้าปล่อยผ่านระหว่างรอ ทุกคนที่ login จะตั้งสิทธิ์ให้ตัวเองไว้ก่อนเปิดใช้จริงได้
- **config `Permissions:Enforce`** (ค่าเริ่มต้น `false`)
  - ระหว่างที่เป็น `false`: `GetMyPermission` ใช้ได้ตามปกติ แต่ `[RequirePage]` ยังไม่ตอบ 403 เพียงแค่ log ไว้
  - เปิดเป็น `true` หลังรันสคริปต์และทดสอบแล้ว
  - **เหตุผล:** ป้องกันปัญหาที่ระบบเปิดการตรวจสิทธิ์ก่อนข้อมูลพร้อม แล้วไม่มีใครเข้าหน้ากำหนดสิทธิ์ได้

### 5.2 endpoint กับหน้าที่ต้องมีสิทธิ์
| endpoint | หน้า | flag ที่ตรวจ |
|---|---|---|
| `Admin/GetGender`, `AddGender`, `UpdateGender`, `DeleteGender` | `Gender` | Open / Insert / Update / Delete ตาม action |
| `Admin/*Channel` | `Channel` | ตาม action |
| `Admin/*Status` | `Status` | ตาม action |
| `Admin/*Level` | `Level` | ตาม action |
| `Admin/*ServiceType` | `Category` | ตาม action (ข้อยกเว้น: `GetServiceType` ใช้สิทธิ์ `Report` แทนได้ ดูข้อ 8.2) |
| `Admin/*Group` | `Group` (ครอบคลุมเมนู group และ group-manage ของ frontend) | ตาม action |
| `Admin/*Organization` | `Organization` | ตาม action |
| `Admin/*Broadcast` | `Broadcast` | ตาม action |
| `Admin/*Role` | `Role` | ตาม action |
| `Admin/GetRolePage`, `UpdateRolePage` | `RolePage` | Open / Update |
| `Admin/GetPage` | `Page` | Open |
| `Admin/Secret/Services`, `Secret/Contacts`, `Secret/Service` | `Secret` | Open |
| `UserManagement/AddEmployee`, `GetAllEmployee` และการแก้หรือดูคนอื่น | `Employee` | Open / Insert / Update |
| `Report/GetReport01`–`08`, `ExportReport01`–`07` | `Report` | Open เท่านั้น |
| `Services/CancelServices` | `CancelCase` | Open |

- **ข้อมูลยืนยันว่าการตรวจ Insert/Update/Delete ไม่ตัดสิทธิ์ใครเพิ่ม:** ทุก role ที่มีเมนูย่อยในข้อมูลที่นำเข้ามี flag เหล่านี้เป็น `T` ครบ ยกเว้น 2 แถวที่ไม่มี API ให้ตรวจอยู่แล้ว
  - Page ของ System Admin: `IsDelete = F`
  - Session ของ Supervisor: `IsUpdate = F`
- **รายงานไม่ตรวจ `IsDownload`/`IsPrint`:** Chief มี `IsDownload = F` จึงจะ export ไม่ได้ และระบบเก่าเองก็ตรวจแค่ `Is_Open`
- **ต้องเปิด `[Authorize]` ของ `ReportController` และ export คืนไปพร้อมกัน**

### 5.3 สิ่งที่ยังไม่ตรวจสิทธิ์ในระยะแรก
- **endpoint ที่ยังไม่ตรวจ:** `Services` (ยกเว้น `CancelServices`), `Account`, `Contact`, `Home`, `ListOfValues` และ `Helper`
- **เหตุผลที่ยังไม่ตรวจ**
  - ทุก role ที่มีผู้ใช้จริงได้ 5 แท็บพื้นฐานอยู่แล้ว การตรวจตอนนี้จึงไม่เปลี่ยนผลกับใคร
  - หน้าในระบบเก่าอ่านสิทธิ์ข้ามหน้ากัน (ข้อ 1.4) การตรวจรายปุ่มต้องเก็บข้อมูลเพิ่ม
- **ระยะ 2** ตรวจ flag ระดับปุ่ม เช่น Insert ของ Account/Service ในหน้ารับสาย และ Delete ของ Activity

### 5.4 เมื่อไรการเปลี่ยนแปลงจะมีผล
| การเปลี่ยนแปลง | มีผลเมื่อไร |
|---|---|
| แก้สิทธิ์ของ role (`UpdateRolePage`) | ภายใน 60 วินาที บน instance ที่บันทึกจะมีผลทันที (cache แยกตาม instance เหมือน `InboxNotifier`) |
| เปลี่ยน role ของพนักงาน | ทันที: session เดิมจบ คำขอถัดไปได้ 401 แล้ว login ใหม่ (role อยู่ใน token) |

**`UpdateEmployee` ปิด session ของพนักงานคนนั้น** (`ISessionService.EndAllAsync`) ทันทีที่เปลี่ยน role คนที่ถูกเปลี่ยนสิทธิ์จึงต้อง login ใหม่ และได้สิทธิ์ใหม่ทันที

---

## 6. ทางเลือกการยกเลิกเคส (เลือกทางที่ 2 เมื่อ 24 ธ.ค.)

### 6.1 ปัญหา
- **สถานะ "ทำซ้ำ" ที่ระบบเก่าใช้**
  - id `ED219C0783D7F81CC6B4E2466A678480`
  - `StatusType = SERVICE`
  - อยู่ใต้สถานะหลัก "ยกเลิก" (`1B751556C1458196BA0EB37037415A25`, `IsType = CANCEL`)
  - ตัวเองมี `IsType = OPEN`
- **สถานะย่อยอื่นในกลุ่มยกเลิก** (โทรผิด, โทรเล่น-*, สัญญาณไม่ชัดเจน, สายหลุด) มี `IsType = CLOSE` ทั้งหมด
- **ผลกระทบในระบบใหม่**
  - หน้าแรก (`HomeController.OpenStatusIsTypes` = OPEN, PENDING) นับเรื่องที่ยกเลิกเป็นเรื่องเปิด เรื่องนั้นจึงยังค้างในแท็บและกล่องงาน
  - `StatusIsTypes.IsFinished` ([Helper/StatusTypes.cs](../Helper/StatusTypes.cs)) ไม่นับว่าปิด
  - `ResolveDateClosed` ([ServicesController.cs:1776](../Controllers/ServicesController.cs#L1776)): ถ้ามีคนส่ง "ทำซ้ำ" ให้เรื่องที่ปิดแล้วผ่าน `UpdateService` จะถือเป็นการเปิดเรื่องซ้ำ และล้าง `DateClosed`
- **ข้อมูลปัจจุบัน**
  - มี 15 เรื่องอยู่ในสถานะ "ทำซ้ำ" (รหัส `57020600015`–`63042800480` คือปี 2014–2020) ทุกเรื่อง `Date_Closed` ว่าง
  - สถานะหลัก "ยกเลิก" มี 1 เรื่อง และ "โทรผิด" มี 1 เรื่อง

### 6.2 ทางเลือก
| ทาง | วิธี | ข้อดี | ข้อเสีย |
|---|---|---|---|
| 1 ตามระบบเก่า | ตั้ง "ทำซ้ำ" ไม่ตั้ง `DateClosed` | ไม่ต้องแก้ข้อมูล | ต้องเพิ่มกฎพิเศษในหน้าแรกและจุดอื่นที่ตัดสินเปิด/ปิดจาก `IsType` เพื่อตัดสถานะในกลุ่มยกเลิกออก และสถานะของเรื่องผ่าน API จะยังขัดกันเอง (เปิดอยู่แต่ถูกยกเลิก) |
| **2 (แนะนำ)** | แก้ `IsType` ของ "ทำซ้ำ" เป็น `CANCEL` 1 แถว แล้วตั้ง "ทำซ้ำ" พร้อม `DateClosed` = เวลาที่ยกเลิก | กฎเดิมทั้งหมด (หน้าแรก, `IsFinished`, `ResolveDateClosed`, กฎเปิดเรื่องซ้ำหลัง 60 นาที) ใช้ได้ทันทีโดยไม่ต้องแก้โค้ดเพิ่ม และยังเก็บความหมายว่าเรื่องซ้ำแบบระบบเก่า | ต้องแก้ข้อมูลด้วย SQL เพราะ Admin API ห้ามแก้ `IsType` นอกจากนี้ 15 เรื่องเก่าจะถูกนับว่าปิด (ซึ่งตรงความหมาย) แต่ `DateClosed` ยังว่าง และถ้าเจ้าหน้าที่เลือก "ทำซ้ำ" ในฟอร์มเรื่อง เรื่องจะปิดทันที เหมือนสถานะย่อยอื่นในกลุ่มยกเลิก |
| 3 | ตั้งเป็นสถานะหลัก "ยกเลิก" (`CANCEL`) พร้อม `DateClosed` | ไม่ต้องแก้ข้อมูล | ต่างจากระบบเก่า และแยกไม่ได้ว่ายกเลิกเพราะเป็นเรื่องซ้ำ |

**สิ่งที่เหมือนกันทั้ง 3 ทาง**
- รายงาน 01 ให้ผลเหมือนกัน เพราะตัดกลุ่มยกเลิกออกอยู่แล้ว (`ReportController.cs:833` `st.RefId != "1B75…"`)
- สถานะหลัก "ยกเลิก" มี `RefId` ชี้ที่ตัวเอง จึงถูกตัดออกด้วย
- ทุกทางต้องเรียก `NotifyInbox`

**SQL ของทางที่ 2** (รวมอยู่ในสคริปต์ [sql/patch-role-permission.sql](sql/patch-role-permission.sql) ขั้นที่ 4 แล้ว ยังไม่ได้รันบน DB จริง)
```sql
DECLARE @By nvarchar(100) = N'';   -- TblEmployee.Id ของผู้รัน
UPDATE TblStatus
SET IsType = N'CANCEL',
    Updated = CONVERT(nvarchar(27), CAST(SYSDATETIME() AS datetime2(7)), 121),   -- รูปแบบเดิมของคอลัมน์นี้
    UpdatedBy = @By
WHERE Id = N'ED219C0783D7F81CC6B4E2466A678480' AND IsType = N'OPEN';

-- (ถ้าต้องการ) เติมวันปิดให้ 15 เรื่องเก่า โดยใช้เวลาแก้ไขล่าสุดของเรื่อง
-- UPDATE TblService SET Date_Closed = Updated
-- WHERE Status_ID = N'ED219C0783D7F81CC6B4E2466A678480' AND Date_Closed IS NULL;
```

### 6.3 คำถามย่อย (ทำตามคำแนะนำทุกข้อ)
1. **ยกเลิกเรื่องที่ปิดหรือยกเลิกไปแล้วได้ไหม**
   - ระบบเก่ายอม
   - ระบบใหม่ยกเลิกได้เฉพาะเรื่องที่สถานะยังไม่ใช่ประเภทปิด/ยกเลิก เพราะการยกเลิกเรื่องที่ปิดแล้วจะเปลี่ยนผลรายงานย้อนหลัง
2. **จะเพิ่มบรรทัดงาน (`TblActivity`) บันทึกว่าใครยกเลิกไหม**
   - ไม่เพิ่ม เหมือนระบบเก่า เก็บแค่ `Updated_By`
   - ถ้าต้องการประวัติ ต้องเลือกสถานะของงานด้วย เช่น ยกเลิก ของ ACTIVITY (`CD6469896CF379C64A2FB75263FD3362`)
3. **รับรหัสได้สูงสุดกี่รหัสต่อครั้ง:** 100

---

## 7. ขั้นตอนเปิดใช้
1. ทีมตรวจ [sql/patch-role-permission.sql](sql/patch-role-permission.sql)
   - ใส่ `@By` แล้วรันบน DB ทดสอบ
   - ตรวจตารางที่สคริปต์แสดงตอนจบว่าตรงกับข้อ 3
   - รันซ้ำอีกรอบ ต้องได้ 0 แถว
   - จากนั้นรันบน DB จริง
2. ~~ทีมเลือกทางของการยกเลิกเคส~~ เลือกแล้ว รวมอยู่ในสคริปต์ข้อ 1
3. ~~ทำโค้ดตามข้อ 4–5 โดยตั้ง `Permissions:Enforce = false`~~ เสร็จ 24 ธ.ค.
4. frontend ทำเมนูจาก `GetMyPermission` และรองรับ 403 (ข้อ 8.2)
5. ทดสอบตามข้อ 10 แล้วตั้ง `Permissions:Enforce = true`

---

## 8. ผลกระทบ

### 8.1 backend (เสร็จ 24 ธ.ค.)
- **โค้ดใหม่**
  - `Auth/PageCodes.cs` (ค่าคงที่ code ของหน้า)
  - `Auth/RequirePageAttribute.cs` และ handler
  - `Auth/PagePermissionService.cs`
  - DTO ใน `Dtos/`
- **controller ที่ต้องแก้**
  - `AdminController`: Role, RolePage, Page และใส่ `[RequirePage]` ทุก action
  - `ReportController`: เปิด `[Authorize]` คืน และใส่ `[RequirePage("Report")]`
  - `UserManagementController`: `GetMyPermission` และกฎในข้อ 4.6
  - `ServicesController.CancelServices`
  - `ListOfValuesController.GetRole?assignable`
- **`Program.cs`:** ลงทะเบียน service และ handler และเขียน body ของ 403
- **เอกสาร**
  - `CLAUDE.md`: Controllers, Authentication และตาราง status code ซึ่งต้องเพิ่ม 403
  - `ContactTogetherApi.http`
  - `[EndpointSummary]`/`[EndpointDescription]`
  - `docs/Permission.md` สำหรับ frontend
  - handoff

### 8.2 frontend (`mui-next-gcc`)
- **เมนูและการกันหน้า**
  - สร้างแท็บใน `lib/data/nav.ts` จาก `GetMyPermission` และกันการเข้าหน้าที่ไม่มีสิทธิ์
  - แท็บผู้ดูแลระบบแสดงเฉพาะเมนูย่อยที่มี `code`
- **การจับคู่ code กับเมนูใน `app/(portal)/admin/_data/master-data.ts`**

  | เมนูของ frontend | code |
  |---|---|
  | gender | `Gender` |
  | channel | `Channel` |
  | status | `Status` |
  | level | `Level` |
  | category | `Category` |
  | group-manage, group | `Group` |
  | organization | `Organization` |
  | employee | `Employee` |
  | page | `Page` |
  | role | `Role` |
  | role-page | `RolePage` |
  | session | `Session` |
  | broadcast | `Broadcast` |
  | cancel | `CancelCase` |

  - **ต้องแก้คำอธิบายเมนู "cancel"** ที่ตอนนี้เขียนว่าเป็นเหตุผลยกเลิกเคส ให้เป็น "ยกเลิกเรื่องตามรหัส"
- **ทางเข้าหน้ายกเลิกเคสของ QA/QS:** สองกลุ่มนี้มี `CancelCase` แต่ไม่มี `Admin` ทีม frontend ต้องเลือกว่าจะทำแบบไหน
  - ก. แสดงแท็บผู้ดูแลระบบที่มีเมนูยกเลิกเคสเพียงเมนูเดียว
  - ข. ย้ายเมนูไปไว้ในแท็บบริการ
- **เมนู "ตรวจข้อมูล" (Secret):** ตอนนี้อยู่ในเมนูโปรไฟล์และทุกคนเห็น ต้องแสดงเฉพาะเมื่อมี `Secret`
- **รายงาน 07:** เรียก `/Admin/GetServiceType` เพื่อดึงประเภทที่ปิดแล้ว (`lib/report/service-types.ts`)
  - frontend มีทางสำรองเมื่อได้ 403 อยู่แล้ว (กลับไปใช้ `GetCategory`)
  - backend จะยอมให้ `GetServiceType` ใช้สิทธิ์ `Report` แทน `Category` ได้ Chief และ QS จึงยังเห็นสวิตช์ "รวมประเภทที่ปิด"
- **รองรับ 403:** แสดง `message` ของ `MessageResponse`
- **ไม่ต้องแก้:** dialog โปรไฟล์ยังเรียก `GetEmployeeById`/`UpdateEmployee` กับ id ของตัวเองได้เหมือนเดิม

---

## 9. ความเสี่ยงและคำถามที่ค้างอยู่
1. ~~Super User ได้เมนูย่อยตามข้อมูลเก่าแค่ 5 หน้า~~ ตอบแล้ว 24 ธ.ค.: ใช้ 5 หน้าตามเดิม (เพิ่มภายหลังได้ในหน้ากำหนดสิทธิ์)
2. ~~Supervisor - OTO นับเป็น "Sup" หรือไม่~~ ตอบแล้ว 24 ธ.ค.: นับ
   - กฎเปิดเรื่องซ้ำหลัง 60 นาที (`LateReopenRoleNames`) ยัง**ไม่**รวม role นี้ เพราะเป็นกฎคนละเรื่อง
3. ~~QA ใช้ flag ชุดเดียวกับ QS~~ ยืนยันแล้ว 24 ธ.ค.
   - Account มี `IsInsert = F` ถ้าทำระยะ 2 สองกลุ่มนี้จะเพิ่มผู้ติดต่อไม่ได้
4. **ชื่อ role ผูกกับกฎเปิดเรื่องซ้ำ** (`LateReopenRoleNames`)
   - ระยะต่อไปควรย้ายกฎนี้มาเป็นสิทธิ์ใน `TblRolePage` เช่น `IsAdmin` ของหน้า `Service`
   - ข้อมูลที่นำเข้ามีค่านี้เป็น `T` ใน Chief, Super User, Supervisor, System Admin, QS และ Test ซึ่งมี Chief และ QS เกินจากกฎปัจจุบัน (System Admin, Supervisor, Super User) จึงต้องตัดสินก่อนย้ายกฎ
5. **cache 60 วินาทีแยกตาม instance** ถ้าในอนาคตมีหลาย instance สิทธิ์ที่แก้แล้วอาจใช้เวลาไม่เกิน 1 นาทีกว่าจะมีผลบน instance อื่น
6. **Area** ไม่มีเมนูในระบบใหม่ แถวสิทธิ์ของหน้านี้จึงไม่ถูกใช้
7. **`CancelCase` คุมเฉพาะการยกเลิกหลายเรื่องพร้อมกัน** ฟอร์มเรื่อง (`UpdateService`) ยังเลือกสถานะในกลุ่มยกเลิกได้ทุกคนเหมือนเดิม
8. **รหัสเรื่องซ้ำ 54 รหัส** ยังไม่ได้หาสาเหตุ ควรแยกเป็นอีกงาน

---

## 10. Verification

**ตรวจเอกสารนี้ (23 ธ.ค.)**
- ตัวเลขและ id ทั้งหมดมาจาก query แบบอ่านอย่างเดียวบน DB จริง
- สคริปต์ผ่านการ compile ด้วย `SET NOEXEC ON` (ไม่ได้รันจริง)

**ทดสอบโค้ดและสคริปต์ (24 ธ.ค.)** บน LocalDB ที่คัดลอกเฉพาะข้อมูลอ้างอิงจาก DB จริง พนักงานและเรื่องเป็นข้อมูลทดสอบ
- สคริปต์: รอบแรก 2 / 28 / 1 / 1 แถว รอบที่สอง 0 ทุกข้อ
- รายการ "ตอนลงมือทำโค้ด" ข้างล่างผ่านทุกข้อ รายละเอียดใน [handoff-2026-12-24.md](handoff-2026-12-24.md)

**ตอนทีมรันสคริปต์ (บน DB ทดสอบก่อน)**
1. รอบแรกต้องเพิ่มหน้า 2 แถว เพิ่มสิทธิ์ 28 แถว ลบแถวซ้ำ 1 แถว และแก้สถานะ 1 แถว
2. รอบที่สองต้องได้ 0 ทุกข้อ
3. ตารางท้ายสคริปต์ต้องตรงกับข้อ 3

**ตอนลงมือทำโค้ด** (`dotnet build` แล้วเรียก API จริง ทั้งตอน `Permissions:Enforce` เป็น `false` และ `true`)
1. login ด้วย Agent, Chief, QA, Super User และ System Admin แล้วตรวจว่า `GetMyPermission` ตรงกับข้อ 3
2. Chief: `Admin/GetBroadcast` และ `AddBroadcast` ต้องได้ 200 ส่วน `Admin/GetRole` และ `AddGender` ต้องได้ 403
3. Agent: `Report/GetReport01` และ `ExportReport01` ต้องได้ 403 ถ้าไม่ส่ง token ต้องได้ 401
4. QA: `CancelServices` ต้องได้ 200
   - สถานะและ `DateClosed` ต้องเป็นไปตามทางที่เลือก
   - เรื่องต้องหายจากหน้าแรก
   - InboxStream ของเจ้าของงานต้องได้รับสัญญาณ
   - Chief และ Agent เรียกเดียวกันต้องได้ 403
5. Agent: `UpdateEmployee` กับตัวเองโดยส่ง `roleId` ของ System Admin role ต้องไม่เปลี่ยน แต่ชื่อเปลี่ยนได้
6. Super User: ตั้ง role System Admin ให้คนอื่นต้องได้ 403 ส่วนตั้ง Agent ต้องได้ 200
7. System Admin: `UpdateRolePage` ถอด `RolePage` ออกจาก role ของตัวเองต้องได้ 409
8. แก้สิทธิ์ของ role แล้วเรียก `GetMyPermission` ด้วย role นั้นภายใน 60 วินาที ต้องเห็นสิทธิ์ใหม่
