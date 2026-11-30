# ข้อมูลของฉัน (`GET /UserManagement/GetEmployeeProfile`) สำหรับ Frontend

ใช้แสดงข้อมูลของ **พนักงานที่ login อยู่** เช่น หน้า "ข้อมูลของฉัน" (`/profile`) และชื่อ/รูปบนแถบเมนูผู้ใช้
backend ระบุตัวจาก token เอง frontend **ไม่ต้องส่ง id**

> อ้างอิงโค้ด: `Controllers/UserManagementController.cs` (`GetEmployeeProfile`), `Dtos/EmployeeResponse.cs`

---

## 1. ภาพรวม

| | |
|---|---|
| Method | `GET` |
| Auth | **ต้องใช้ token**: `Authorization: Bearer <token>` |
| Request body / query | ไม่มี (ใช้ claim `sub` ของ token = `TblEmployee.Id`) |
| Backend (dev) | `http://localhost:5018/UserManagement/GetEmployeeProfile` |
| URL จาก Next.js | `/api/backend/UserManagement/GetEmployeeProfile` |

- ได้ข้อมูลของ **ตัวเองเท่านั้น** ดูข้อมูลพนักงานคนอื่นด้วย endpoint นี้ไม่ได้
- **ไม่มี endpoint สำหรับแก้ข้อมูลตัวเอง** (และยังเปลี่ยนรหัสผ่านไม่ได้) ให้ออกแบบหน้านี้เป็น **อ่านอย่างเดียว**
  ส่วน admin แก้ข้อมูลพนักงานได้ที่หน้า admin ด้วย `GetEmployeeById` + `PUT /UserManagement/UpdateEmployee`
  ([GetEmployeeById.md](GetEmployeeById.md), [UpdateEmployee.md](UpdateEmployee.md))

## 2. Response (200)

ตัวอย่าง (ข้อมูลสมมติ รูปแบบค่าตรงกับข้อมูลจริง):

```json
{
  "statusCode": 200,
  "id": "A279A78DFDF442F6B6CD1D2BE13555B4",
  "userName": "somchai",
  "genderId": "C833A9E6D354B2AC350A50CFB41852A8",
  "salutationTh": "นาย",
  "firstnameTh": "สมชาย",
  "lastnameTh": "ใจดี",
  "salutationEn": "Mr.",
  "firstnameEn": "Somchai",
  "lastnameEn": "Jaidee",
  "birthdate": "05/26/1990 00:00",
  "contactDetail": "0812345678",
  "position": "",
  "dateHire": "05/26/2026 10:28",
  "dateExpire": "5/25/2036 0:00",
  "roleId": "1CE9D7882842E515C9292D42A3CC8E2F",
  "organizationId": "",
  "defaultLanguage": "T",
  "defaultRowPerPage": "20",
  "pictureProfile": "",
  "isEnable": "T",
  "created": "05/26/2026 10:28",
  "createdBy": "5002EEF582684F6C9DEC3A3D06D21422",
  "updated": "05/26/2026 10:28",
  "updatedBy": "5002EEF582684F6C9DEC3A3D06D21422",
  "groups": [
    { "id": "5", "refId": "45", "name": "การคลัง… - Agent.", "isEnable": "T" }
  ]
}
```

**ทุก field เป็น string หรือ `null`** (ยกเว้น `statusCode` และ `groups` ซึ่งเป็น array เพิ่มเมื่อ 30 พ.ย. 2026) และ **ไม่มีรหัสผ่าน**
ค่าว่างมาได้ทั้ง `null` และ `""` ให้ถือว่าเหมือนกันคือ "ไม่มีข้อมูล"

### 2.1 ความหมายของแต่ละ field และวิธีแสดง

| Field | ความหมาย | วิธีแสดงที่แนะนำ |
|---|---|---|
| `id` | `TblEmployee.Id` (32 ตัวอักษร hex ตัวพิมพ์ใหญ่) | ไม่ต้องแสดง ใช้เป็น key (เช่น สีของ avatar) |
| `userName` | ชื่อที่ใช้ login | แสดงได้ เช่น `@somchai` |
| `salutationTh` `firstnameTh` `lastnameTh` | คำนำหน้า ชื่อ นามสกุล ภาษาไทย | **ชื่อหลัก** ต่อกันด้วยช่องว่าง ข้ามส่วนที่ว่าง |
| `salutationEn` `firstnameEn` `lastnameEn` | ชื่อภาษาอังกฤษ | ชื่อรอง (ตัวเล็กใต้ชื่อไทย) หลายคนไม่มี |
| `genderId` | id ของ `TblGender` | แปลงเป็นชื่อด้วย `GetGender` (ข้อ 3) |
| `birthdate` | วันเกิด ข้อความวันที่แบบเก่า (ข้อ 2.2) | แสดงเฉพาะวันที่ ไม่ต้องแสดงเวลา |
| `contactDetail` | เบอร์ติดต่อ (ข้อความอิสระ สูงสุด 200 ตัว) | แสดงตามที่ได้ ไม่ต้องจัดรูปแบบ อาจไม่ใช่เบอร์โทรล้วน |
| `position` | ตำแหน่ง (ข้อความอิสระ) | ว่างได้บ่อย แสดง "-" |
| `roleId` | id ของ `TblRole` (บทบาท/สิทธิ์) | แปลงเป็นชื่อด้วย `GetRole` (ข้อ 3) |
| `organizationId` | id ของ `TblOrganization` (กรมหรือกระทรวง) | แปลงด้วย `GetOrganization` (ข้อ 3) ว่างได้ |
| `dateHire` | วันเริ่มงาน (ข้อ 2.2) | วันที่ |
| `dateExpire` | วันที่บัญชีหมดอายุ (ข้อ 2.2) | ว่าง = **ไม่หมดอายุ** ใกล้หมด (เช่น ไม่ถึง 30 วัน) อาจเน้นสี |
| `defaultLanguage` | ภาษาเริ่มต้น `T` = ไทย, `E` = English (ตามระบบเดิม) | แสดงเป็น "ไทย" / "English" |
| `defaultRowPerPage` | จำนวนแถวต่อหน้าที่ตั้งไว้ **เป็น string** เช่น `"20"` | ใช้เป็นค่าเริ่มต้นของ `pageSize` ในตารางได้ (`Number(...)`) |
| `pictureProfile` | ดูข้อ 2.3 | **ไม่ใช่รูป** ให้ใช้ avatar ตัวอักษรย่อ |
| `isEnable` | `T` = เปิดใช้งาน, `F` = ปิด | badge "ใช้งานอยู่" (คนที่ login ได้จะเป็น `T` เกือบเสมอ) |
| `created` `updated` | เวลาสร้าง/แก้ล่าสุด (ข้อ 2.2) | ไม่จำเป็นต้องแสดง ถ้าแสดงให้อยู่ส่วนท้าย |
| `createdBy` `updatedBy` | `TblEmployee.Id` ของผู้สร้าง/ผู้แก้ | ไม่ต้องแสดง (ไม่มี endpoint แปลงเป็นชื่อรายคน) |
| `groups` | กลุ่มของพนักงาน (`TblEmployeeGroup`) เรียงตามชื่อ **มีได้หลายกลุ่ม** รวมกลุ่มที่ปิดแล้ว (`isEnable: "F"`) ไม่มีกลุ่ม = `[]` | แสดง `name` เป็น chip ยุบช่องว่างซ้อนก่อน **ไม่ต้องเรียก API เพิ่มเพื่อแปลงชื่อ** |
| `statusCode` | `200` | ไม่ต้องใช้ |

### 2.2 วันที่เป็นข้อความแบบเก่า **เดือนขึ้นก่อน**

คอลัมน์วันที่ของ `TblEmployee` เป็นข้อความ ไม่ใช่ ISO 8601:

- รูปแบบปกติ `MM/dd/yyyy HH:mm` เช่น `05/26/2026 10:28` = **26 พ.ค. 2026** (ไม่ใช่ 5 ของเดือน 26)
- **แถวเก่าอาจไม่เติม 0** เช่น `5/25/2036 0:00` ตัว parse ต้องรับเลข 1–2 หลัก
- ปีเป็น **ค.ศ.** ถ้าจะแสดง พ.ศ. ให้ +543 ตอนแสดง
- เวลาเป็นเวลาไทยอยู่แล้ว ไม่ต้องแปลง time zone
- ว่าง (`null` / `""`) หรือ parse ไม่ได้ ให้แสดง "-" (สำหรับ `dateExpire` แสดง "ไม่หมดอายุ")
- **อย่าใช้ `new Date(text)`** ผลขึ้นกับ browser ให้ parse เอง (มี `parseLegacyDateTime` ใน `lib/date/thai.ts` อยู่แล้ว ใช้ได้ทั้งสองแบบ)

### 2.3 `pictureProfile` ไม่มีรูปให้แสดง

- ในระบบเดิม (MySQL) คอลัมน์นี้เก็บไฟล์รูปเป็น binary แต่ใน DB ปัจจุบันเป็น `varchar(50)` จึงไม่มีข้อมูลรูปจริง
  ค่าที่ได้จะว่างเกือบทั้งหมด และ **ยังไม่มี endpoint อัปโหลดหรือดึงรูป**
- ให้ออกแบบ avatar เป็น **ตัวอักษรย่อ** จากชื่อไทย (เช่น "สช" หรืออักษรแรกของชื่อ) + สีที่คำนวณจาก `id`
  (ใช้ `id` ตัวพิมพ์ใหญ่เสมอ เพื่อให้ได้สีเดียวกับที่คิดจาก `employeeId` ตอน login)
- ถ้าวันหลังมีรูปจริง backend จะแจ้งรูปแบบใหม่ (เช่น URL) อย่าเอาค่าปัจจุบันไปใส่ `<img src>`

## 3. แปลง id เป็นชื่อ (เพศ / บทบาท / หน่วยงาน)

response ให้แค่ id ใช้ endpoint ของ `ListOfValues` เหล่านี้แปลง (ทุกตัวต้องใช้ token, ไม่มี query):

| ข้อมูล | Endpoint | Response (array) | จับคู่กับ |
|---|---|---|---|
| เพศ | `GET /ListOfValues/GetGender` | `{ id, nameTh, nameEn, isDefault, isEnable }` ([Gender.md](Gender.md)) | `genderId` |
| บทบาท | `GET /ListOfValues/GetRole` | `{ id, nameTh, nameEn, levelSecretId, isDefault, isAdmin }` | `roleId` |
| หน่วยงาน | `GET /ListOfValues/GetOrganization` | `{ id, refId, nameTh, nameEn }` ([GetOrganization.md](GetOrganization.md)) | `organizationId` |

- ทั้งสามตัวคืนเฉพาะแถวที่เปิดใช้งาน (`IsEnable = 'T'`) ถ้าหา id ไม่เจอ (ถูกปิดไปแล้ว หรือข้อมูลเก่าไม่ตรง)
  ให้แสดง "-" **อย่าแสดง id ดิบ**
- **หน่วยงาน 2 ชั้น:** ถ้าแถวที่ได้มี `refId !== id` แปลว่าเป็นกรม หากระทรวงจาก `refId` แล้วแสดงเป็น "กระทรวง › กรม" ได้
  ถ้า `refId === id` เป็นกระทรวงเอง
- id เทียบแบบตรงตัว (ตัวพิมพ์ใหญ่ทั้งคู่) ถ้าจะกันพลาดให้ `toUpperCase()` ทั้งสองฝั่ง
- เรียกพร้อมกับ `GetEmployeeProfile` ได้ (`Promise.all`) และ cache ไว้ระหว่างใช้งานได้ ข้อมูลเปลี่ยนไม่บ่อย

> **หมายเหตุสำหรับโค้ด frontend ปัจจุบัน:** `lib/data/employee-lookups.ts` ยัง hard-code รายการเพศ/บทบาท/หน่วยงาน
> เพราะตอนเขียนยังไม่มี endpoint และ `EMPLOYEE_ROLE_OPTIONS` ว่างอยู่ หน้า `/profile` จึงแสดงบทบาทไม่ได้
> ตอนนี้ backend มี `GetGender` / `GetRole` / `GetOrganization` แล้ว ควรเปลี่ยนไปโหลดจาก API (ใช้กับฟอร์ม AddEmployee ได้ด้วย)

## 4. Error

| HTTP | เมื่อไร | Body | ควรทำ |
|---|---|---|---|
| 200 | สำเร็จ | ข้อ 2 | |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง | ส่งไปหน้า login |
| 401 | token ไม่มี claim `sub` (ไม่ควรเกิดกับ token ที่ได้จาก `/Auth/login`) | `{ statusCode, message }` | ส่งไปหน้า login |
| 404 | ไม่พบพนักงานตาม token (เช่น แถวถูกลบหลัง login) | `{ statusCode, message }` | แสดง "ไม่พบข้อมูลผู้ใช้" + ปุ่มออกจากระบบ |
| 500 | ผิดพลาดภายใน | - | แสดง "โหลดข้อมูลไม่สำเร็จ" + ปุ่มลองใหม่ |

`message` ของ 401/404 เป็นภาษาอังกฤษสำหรับ debug **ไม่ควรแสดงให้ผู้ใช้เห็นตรง ๆ**

## 5. ข้อเสนอสำหรับการออกแบบหน้า "ข้อมูลของฉัน"

แนวทาง ไม่บังคับ:

1. **ส่วนหัว:** avatar ตัวอักษรย่อ, ชื่อเต็มไทย (ตัวใหญ่), ชื่ออังกฤษ (ตัวเล็ก ถ้ามี), `@userName`, badge บทบาท + badge สถานะ
2. **ข้อมูลส่วนตัว:** เพศ, วันเกิด, เบอร์ติดต่อ
3. **ข้อมูลการทำงาน:** ตำแหน่ง, บทบาท, หน่วยงาน (กระทรวง › กรม), วันเริ่มงาน, วันหมดอายุบัญชี
4. **การตั้งค่า:** ภาษาเริ่มต้น, จำนวนแถวต่อหน้า (แสดงอย่างเดียว ยังแก้ไม่ได้)
5. **สถานะระหว่างโหลด:** skeleton ของส่วนหัวและการ์ด ระหว่างนั้นแถบเมนูใช้ `userName` จาก response ของ login ไปก่อน
6. **ค่าว่าง:** ใช้ "-" ให้เหมือนกันทุกช่อง ไม่ซ่อนแถว เพื่อให้ layout คงที่
7. โหลดครั้งเดียวแล้วแชร์ระหว่างแถบเมนูกับหน้า `/profile` (ข้อมูลไม่เปลี่ยนระหว่าง session เพราะยังไม่มีการแก้ไข)
   ล้าง cache ตอน logout

## 6. โค้ดตัวอย่าง (TypeScript)

```ts
export interface EmployeeProfile {
  statusCode: number;
  id: string;
  userName: string | null;
  genderId: string | null;
  salutationTh: string | null;
  firstnameTh: string | null;
  lastnameTh: string | null;
  salutationEn: string | null;
  firstnameEn: string | null;
  lastnameEn: string | null;
  birthdate: string | null;      // "MM/dd/yyyy HH:mm" เดือนขึ้นก่อน
  contactDetail: string | null;
  position: string | null;
  dateHire: string | null;
  dateExpire: string | null;     // ว่าง = ไม่หมดอายุ
  roleId: string | null;
  organizationId: string | null;
  defaultLanguage: string | null; // "T" | "E"
  defaultRowPerPage: string | null; // เช่น "20"
  pictureProfile: string | null;  // ไม่ใช่รูป อย่าใส่ <img>
  isEnable: string | null;        // "T" | "F"
  created: string | null;
  createdBy: string | null;
  updated: string | null;
  updatedBy: string | null;
}

export async function fetchMyProfile(token: string): Promise<EmployeeProfile> {
  const res = await fetch("/api/backend/UserManagement/GetEmployeeProfile", {
    headers: { Authorization: `Bearer ${token}` },
  });
  if (res.status === 401) throw new Error("UNAUTHORIZED"); // ส่งไปหน้า login
  if (res.status === 404) throw new Error("NOT_FOUND");
  if (!res.ok) throw new Error(`โหลดข้อมูลผู้ใช้ไม่สำเร็จ (${res.status})`);
  return res.json();
}

/** ต่อชื่อ ข้ามส่วนที่ว่าง */
export function fullName(...parts: (string | null)[]): string {
  return parts.map((p) => p?.trim()).filter(Boolean).join(" ") || "-";
}

// fullName(p.salutationTh, p.firstnameTh, p.lastnameTh) → "นาย สมชาย ใจดี"
// p.defaultLanguage === "E" ? "English" : "ไทย"
```
