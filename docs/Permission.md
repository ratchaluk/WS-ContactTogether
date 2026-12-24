# สิทธิ์ตามบทบาท (role) สำหรับ Frontend

ใช้สร้างเมนูตามสิทธิ์ของผู้ที่ login, ทำหน้าผู้ดูแลระบบ **สิทธิ์** (role) / **กำหนดสิทธิ์** (role-page) / **หน้า** (page)
และทำหน้า **ยกเลิกเคส**

> - ต้อง restart backend ก่อน
> - ตอนนี้ `Permissions:Enforce = false`: เรียก API เดิมโดยไม่มีสิทธิ์ยัง**ไม่ถูกปฏิเสธ** (backend แค่ log ไว้) แต่
>   `GetMyPermission` ส่งสิทธิ์จริงแล้ว จึงทำเมนูได้เลย
> - สิทธิ์ของ QA, หน้ายกเลิกเคส และหน้าตรวจข้อมูล จะมีหลังทีมรัน [sql/patch-role-permission.sql](sql/patch-role-permission.sql)

> อ้างอิงโค้ด: `Auth/RequirePageAttribute.cs`, `Auth/PagePermissionService.cs`, `Controllers/UserManagementController.cs`
> (`GetMyPermission`), `Controllers/AdminController.cs` (Role, RolePage, Page), `Controllers/ServicesController.cs` (`CancelServices`)
> · ที่มาของกฎ: [plan-role-permission.md](plan-role-permission.md)

---

## 1. ภาพรวม

URL จาก Next.js ขึ้นต้นด้วย `/api/backend/` ทุกตัว**ต้องใช้ token** (`proxy.ts` แนบให้)

| Method + path | ใช้ทำอะไร | สิทธิ์ที่ต้องมี |
|---|---|---|
| `GET /UserManagement/GetMyPermission` | สิทธิ์ของผู้ที่ login | ทุกคน |
| `GET /Admin/GetPage` | ทะเบียนหน้า | `Page` |
| `GET /Admin/GetRole` | รายการบทบาท รวมที่ปิด | `Role` |
| `POST /Admin/AddRole` | เพิ่มบทบาท | `Role` + `isInsert` **ตรวจเสมอ** |
| `PUT /Admin/UpdateRole?id=` | แก้บทบาท | `Role` + `isUpdate` **ตรวจเสมอ** |
| `DELETE /Admin/DeleteRole?id=` | ปิดใช้งานบทบาท | `Role` + `isDelete` **ตรวจเสมอ** |
| `GET /Admin/GetRolePage?roleId=` | สิทธิ์ต่อหน้าของบทบาท | `RolePage` |
| `PUT /Admin/UpdateRolePage` | บันทึกสิทธิ์ทั้งชุด | `RolePage` + `isUpdate` **ตรวจเสมอ** |
| `POST /Services/CancelServices` | ยกเลิกเคสหลายเรื่อง | `CancelCase` **ตรวจเสมอ** |
| `GET /ListOfValues/GetRole?assignable=true` | บทบาทที่ตั้งให้พนักงานได้ | ทุกคน |

**ตรวจเสมอ** = ตอบ 403 แม้ `Permissions:Enforce` ยังเป็น `false` เพราะถ้าเปิดให้ทุกคนที่ login จะมีคนตั้งสิทธิ์ให้ตัวเองได้ก่อนเปิดใช้จริง

---

## 2. สร้างเมนูจาก `GetMyPermission`

เรียกหลัง login และทุกครั้งที่เปิดแอปใหม่

```json
{
  "roleId": "DA48453D87C0448B97F796245B57D2A8",
  "roleNameTh": "Chief",
  "roleNameEn": "Chief",
  "pages": [
    { "code": "Report", "nameTh": "รายงาน", "nameEn": "Report", "pageAdmin": "F",
      "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" },
    { "code": "Admin", "nameTh": "ผู้ดูแลระบบ", "nameEn": "Admin", "pageAdmin": "T",
      "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
      "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" }
  ]
}
```

- มีเฉพาะหน้าที่**เปิดได้** หน้าที่ไม่อยู่ในรายการ = ไม่มีสิทธิ์
- จับคู่ด้วย **`code`** เท่านั้น (ตัวพิมพ์ต้องตรง) ชื่อหน้าแก้ได้ในฐานข้อมูล
- `pages: []` = บทบาทไม่มีสิทธิ์หน้าใด ให้แสดงหน้า "ไม่มีสิทธิ์ใช้งาน" แทนหน้าว่าง

### 2.1 `code` กับเมนู

| แท็บ | code | | เมนูย่อยผู้ดูแลระบบ | code |
|---|---|---|---|---|
| หน้าแรก | `Home` | | gender | `Gender` |
| รับสาย | `Calls` | | channel | `Channel` |
| ค้นหา | `Search` | | status | `Status` |
| ผู้ติดต่อ | `Account` | | level | `Level` |
| บริการ | `Service` | | category | `Category` |
| รายงาน | `Report` | | group, group-manage | `Group` |
| ผู้ดูแลระบบ | `Admin` | | organization | `Organization` |
| | | | employee | `Employee` |
| | | | page / role / role-page | `Page` / `Role` / `RolePage` |
| | | | session | `Session` |
| | | | broadcast | `Broadcast` |
| | | | cancel | `CancelCase` |
| | | | ตรวจข้อมูล (เมนูโปรไฟล์) | `Secret` |

- แสดงแท็บผู้ดูแลระบบเมื่อมี `Admin` แล้วแสดงเฉพาะเมนูย่อยที่มี `code`
- **QA และ Quality Service มี `CancelCase` แต่ไม่มี `Admin`** frontend ต้องเลือกว่าจะวางทางเข้าไว้ที่ไหน
  เช่น แสดงแท็บผู้ดูแลระบบที่มีเมนูเดียว หรือย้ายไปแท็บบริการ
- `Activity` ไม่ใช่เมนู (สิทธิ์ของงานในเรื่อง) ข้ามได้
- ซ่อนปุ่มเพิ่ม/แก้/ลบของเมนูย่อยด้วย `isInsert` / `isUpdate` / `isDelete` backend ตรวจ flag ชุดเดียวกัน

### 2.2 สิทธิ์เปลี่ยนเมื่อไร

| เปลี่ยนอะไร | ผู้ใช้ที่ login อยู่ |
|---|---|
| แก้สิทธิ์ของบทบาท (`UpdateRolePage`) | มีผลภายใน 60 วินาที เรียก `GetMyPermission` ใหม่เพื่อปรับเมนู |
| เปลี่ยนบทบาทของพนักงาน (`UpdateEmployee`) | ถูกออกจากระบบทุกเครื่อง คำขอถัดไปได้ 401 แล้ว login ใหม่ |

### 2.3 เมื่อได้ 403

```json
{ "statusCode": 403, "message": "ไม่มีสิทธิ์ใช้งานส่วนนี้" }
```

แสดง `message` ให้ผู้ใช้ได้เลย **ห้ามพาออกจากระบบ** (401 เท่านั้นที่หมายถึง session หมด)

---

## 3. หน้าสิทธิ์ (role)

`GET /Admin/GetRole?isEnable=T|F` (ไม่ส่ง = ทั้งหมด)

```json
[ { "id": "93E0…2A52", "nameTh": "Agent", "nameEn": "Agent",
    "levelSecretId": "859E…93A5", "levelSecretName": "ปกติ",
    "isDefault": "T", "isAdmin": "F", "isEnable": "T", "employeeCount": 309 } ]
```

| Field ของ `AddRole` / `UpdateRole` | บังคับ | ความหมาย |
|---|---|---|
| `nameTh` | **ใช่** | ไม่เกิน 200 ตัวอักษร |
| `nameEn` | | ไม่ส่ง = ใช้ `nameTh` |
| `levelSecretId` | **ใช่** | `id` จาก `GET /ListOfValues/GetLevel?levelType=SECRET` |
| `isDefault` | **ใช่** ตอนแก้ | `"T"` = บทบาทเริ่มต้นเดิมจะกลายเป็น `"F"` |
| `isAdmin` | **ใช่** ตอนแก้ | เก็บค่าอย่างเดียว **ไม่ให้สิทธิ์อะไร** |
| `isEnable` | **ใช่** (เฉพาะ `UpdateRole`) | `"F"` = ปิดใช้งาน |

- บทบาทใหม่**ยังไม่มีสิทธิ์หน้าใด** ควรพาไปหน้ากำหนดสิทธิ์ต่อ
- **409** (แสดง `message` ได้): ปิดบทบาทของตัวเอง หรือบทบาทที่ยังมีพนักงานใช้อยู่ (`employeeCount` > 0)
- **ควรเตือนเมื่อแก้ `nameEn`** ของ `System Admin`, `Supervisor`, `Super User` เพราะกฎเปิดเรื่องซ้ำหลัง 60 นาทีจับจากชื่อนี้

---

## 4. หน้ากำหนดสิทธิ์ (role-page)

`GET /Admin/GetRolePage?roleId=…` คืน**ทุกหน้าที่เปิดใช้งาน** หน้าที่บทบาทยังไม่มีสิทธิ์ได้ `hasRow: false` และ flag เป็น `"F"`

```json
{ "roleId": "DA48…D2A8", "roleNameTh": "Chief", "roleNameEn": "Chief",
  "pages": [ { "pageId": "06D2…ED51", "hasRow": true, "code": "Report", "nameTh": "รายงาน", "nameEn": "Report",
    "pageAdmin": "F", "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
    "isSearch": "F", "isDownload": "F", "isPrint": "F", "isAdmin": "F" } ] }
```

`PUT /Admin/UpdateRolePage`

```json
{ "roleId": "DA48…D2A8",
  "pages": [ { "pageId": "06D2…ED51", "isOpen": "T", "isInsert": "F", "isUpdate": "F", "isDelete": "F",
               "isSearch": "T", "isDownload": "T", "isPrint": "T", "isAdmin": "F" } ] }
```

- **แทนที่ทั้งชุด หน้าที่ไม่ได้ส่งมาจะเสียสิทธิ์** ให้ส่งทุกหน้าที่ติ๊กไว้ หน้าที่ไม่ติ๊กอะไรเลยไม่ต้องส่ง
- flag ต้องส่งครบทั้ง 8 ตัว
- `isOpen: "F"` = เปิดหน้านั้นไม่ได้ ไม่ว่า flag อื่นจะเป็นอะไร
- **409** ถอด `isOpen` หรือ `isUpdate` ของหน้า `RolePage` ออกจากบทบาทของตัวเอง (จะไม่มีใครแก้สิทธิ์คืนได้)

---

## 5. หน้ายกเลิกเคส

`POST /Services/CancelServices` ส่งเลขเรื่องได้ครั้งละ 1–100 เลข (ถ้าใช้ช่องกรอกคั่นด้วย `,` แบบระบบเดิม ให้ frontend แยกเป็นรายการ)

```json
{ "codes": ["69122200007", "69122200008", "69000000000"] }
```
```json
{ "message": "ปรับปรุงข้อมูลเรียบร้อยแล้ว จำนวน 1 เคส",
  "cancelledCodes": ["69122200007"],
  "notFoundCodes": ["69000000000"],
  "skippedCodes": [ { "code": "69122200008", "reason": "เรื่องนี้ปิดหรือยกเลิกไปแล้ว" } ] }
```

- ได้ **200 แม้ไม่มีเรื่องใดถูกยกเลิก** ให้แสดงทั้ง 3 รายการ ทุกเลขอยู่ในรายการใดรายการหนึ่ง
- เรื่องที่ยกเลิกได้สถานะ "ทำซ้ำ" และมีวันปิด จึงหายจากหน้าแรกและรายการรับ (InboxStream แจ้งให้เอง)
- `skippedCodes` มี 2 เหตุผล: เรื่องปิดหรือยกเลิกไปแล้ว หรือ**เลขเดียวกันมีเรื่องที่ยังเปิดอยู่มากกว่า 1 เรื่อง**
  (ในฐานข้อมูลมีเลขเรื่องซ้ำกันบางส่วน) กรณีหลังให้เปิดหน้าเรื่องที่ต้องการแล้วเปลี่ยนสถานะเอง
- **409** ฐานข้อมูลยังไม่ได้รันสคริปต์ ไม่มีอะไรถูกบันทึก

---

## 6. ฟอร์มพนักงาน

รายละเอียดอยู่ใน [UpdateEmployee.md](UpdateEmployee.md) ข้อ 4
- drop-down บทบาทใช้ `GetRole?assignable=true` ได้เฉพาะบทบาทที่ชั้นความลับไม่สูงกว่าของผู้ใช้ เลือกตัวอื่นจะได้ 403 ตอนบันทึก
  (บทบาทเดิมของพนักงานที่ไม่อยู่ในรายการ ให้ต่อท้ายเป็น "(ค่าเดิม)" ส่งค่าเดิมกลับได้เสมอ)
- แก้ตัวเอง: ช่องบทบาทเป็นแบบอ่านอย่างเดียว

---

## 7. API เดิมกับสิทธิ์ที่ต้องมี (เมื่อ `Permissions:Enforce = true`)

| API | code | flag |
|---|---|---|
| `Admin/*Gender`, `*Channel`, `*Status`, `*Level`, `*Group`, `*Organization`, `*Broadcast` | ชื่อเดียวกัน | Get = `isOpen`, Add = `isInsert`, Update = `isUpdate`, Delete = `isDelete` |
| `Admin/*ServiceType` | `Category` (`GetServiceType` ใช้ `Report` แทนได้) | เหมือนข้างบน |
| `Admin/Secret/*` | `Secret` | `isOpen` |
| `UserManagement/AddEmployee`, `GetAllEmployee` | `Employee` | `isInsert`, `isOpen` |
| `UserManagement/GetEmployeeById`, `UpdateEmployee` ของ**คนอื่น** | `Employee` | `isOpen`, `isUpdate` |
| `Report/*` รวม export | `Report` | `isOpen` (ไม่ตรวจ `isDownload` / `isPrint`) |

`Services` อื่น ๆ, `Account`, `Contact`, `Home` และ `ListOfValues` ยังไม่ตรวจสิทธิ์รายหน้า ใช้แค่ token
