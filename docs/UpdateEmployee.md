# แก้ไขพนักงาน (`PUT /UserManagement/UpdateEmployee`) สำหรับ Frontend

ใช้บันทึกฟอร์ม **แก้ไขผู้ใช้งาน** ในหน้า admin: ชื่อ เพศ วันเกิด เบอร์ติดต่อ ตำแหน่ง บทบาท หน่วยงาน
วันเริ่มงาน วันหมดอายุ ภาษา จำนวนแถวต่อหน้า และ **เปิด/ปิดใช้งาน**

**ไม่แก้:** ชื่อผู้ใช้ (`userName`), รหัสผ่าน และรูปโปรไฟล์ ส่งมาก็ไม่มีผล

> **ปรับ 30 พ.ย. 2026:** แก้**กลุ่มของพนักงาน**ได้ด้วย `groupIds` (ข้อ 2.4) ไม่ส่ง = กลุ่มเดิมไม่เปลี่ยน หน้าจอเดิมจึงใช้ต่อได้โดยไม่ต้องแก้
> ต้อง restart backend ก่อน

> **ปรับ 24 ธ.ค. 2026:** เพิ่มกฎสิทธิ์ (ข้อ 4): เปลี่ยนบทบาทของตัวเองไม่ได้, ตั้งบทบาทที่ชั้นความลับสูงกว่าตัวเองไม่ได้,
> คนที่ไม่มีสิทธิ์หน้า `Employee` แก้ได้แค่โปรไฟล์ตัวเอง และเปลี่ยนบทบาทใคร คนนั้นต้อง login ใหม่ รูปแบบ request ไม่เปลี่ยน

> อ้างอิงโค้ด: `Controllers/UserManagementController.cs` (`UpdateEmployee`), `Dtos/UpdateEmployeeRequest.cs`

---

## 1. ภาพรวม

| | |
|---|---|
| Method | `PUT` |
| Auth | **ต้องใช้ token**: `Authorization: Bearer <token>` แก้ตัวเองได้ทุกคน แก้คนอื่นต้องมีสิทธิ์หน้า `Employee` (ข้อ 4) |
| Query | `id` (บังคับ) = `TblEmployee.Id` ส่งตามที่ได้จาก API (ตัวพิมพ์ต้องตรง) |
| Body | JSON (`Content-Type: application/json`) ดูข้อ 2 |
| Backend (dev) | `http://localhost:5018/UserManagement/UpdateEmployee?id=…` |
| URL จาก Next.js | `/api/backend/UserManagement/UpdateEmployee?id=…` |

**ลำดับที่แนะนำ**

1. เลือกพนักงาน (เช่น จาก `GET /ListOfValues/GetEmployee`) แล้วโหลดข้อมูลด้วย `GET /UserManagement/GetEmployeeById?id=…` ([GetEmployeeById.md](GetEmployeeById.md))
2. โหลด drop-down: `GET /ListOfValues/GetGender`, `GetRole?assignable=true`, `GetOrganization`
3. แปลงข้อมูลเป็นค่าเริ่มต้นของฟอร์ม (**แปลงวันที่ด้วย** ข้อ 2.2) ให้ผู้ใช้แก้
4. ส่ง **ทุก field** กลับด้วย `PUT` แล้วใช้ response แสดงผลต่อได้เลย (รูปแบบเดียวกับ `GetEmployeeById`)

---

## 2. Request body

### 2.1 ส่งครบทุก field (แทนที่ทั้งก้อน)

เป็น `PUT` แบบ **แทนที่ทั้งก้อน** เหมือน `UpdateAccountById`:

- **field ที่ไม่ส่งมาจะถูกบันทึกเป็น `null`** ยกเว้นที่มีค่าเริ่มต้นในตาราง (และ `dateHire` กับ `groupIds` ที่ไม่ส่ง = คงค่าเดิม)
- **วิธีที่ปลอดภัย:** เอา object จาก `GetEmployeeById` มาแปลงด้วย `toUpdateBody` (ข้อ 5) แก้ แล้วส่งกลับทั้งก้อน

| Field | Type | บังคับ | ยาวสุด | ความหมาย |
|---|---|---|---|---|
| `genderId` | string | **ใช่** | 50 | `id` จาก `GetGender` |
| `firstnameTh` | string | **ใช่** | 50 | ชื่อภาษาไทย |
| `salutationTh` / `lastnameTh` | string \| null | | 50 | คำนำหน้า / นามสกุล ภาษาไทย |
| `salutationEn` / `firstnameEn` / `lastnameEn` | string \| null | | 50 | ชื่อภาษาอังกฤษ (`firstnameEn` ไม่ส่ง = เก็บเป็น `""`) |
| `birthdate` | string \| null | | | **ISO** `yyyy-MM-ddTHH:mm:ss` (ข้อ 2.2) `null` = ล้างค่า |
| `contactDetail` | string \| null | | 200 | เบอร์ติดต่อ ข้อความอิสระ |
| `position` | string \| null | | 150 | ตำแหน่ง |
| `dateHire` | string \| null | | | ISO วันเริ่มงาน **`null` = คงค่าเดิม** |
| `dateExpire` | string \| null | | | ISO วันที่บัญชีหมดอายุ **`null` = ไม่หมดอายุ** |
| `roleId` | string | **ใช่** | 50 | `id` จาก `GetRole` |
| `organizationId` | string \| null | | 50 | `id` จาก `GetOrganization` หรือ `null` / `""` = ไม่ระบุ |
| `defaultLanguage` | `"T"` \| `"E"` | | | ภาษาเริ่มต้น ไทย / English ไม่ส่ง = `"T"` |
| `defaultRowPerPage` | number | | 1–1000 | จำนวนแถวต่อหน้า ส่งเป็น string (`"20"` แบบที่ GET ให้มา) ก็ได้ ไม่ส่ง = `100` |
| `isEnable` | `"T"` \| `"F"` | | | `"F"` = ปิดใช้งาน (login ไม่ได้) ไม่ส่ง = `"T"` |
| `groupIds` | string[] \| null | | | กลุ่มทั้งหมดหลังแก้ (ข้อ 2.4) **ไม่ส่ง / `null` = คงเดิม** |

**ส่งแล้วไม่มีผล:** `id`, `userName`, `pictureProfile`, `created`, `createdBy`, `updated`, `updatedBy`, `statusCode`

**backend ตั้งให้เอง:** `updated` = เวลาปัจจุบัน, `updatedBy` = พนักงานใน token ส่วน `created` / `createdBy` ไม่เปลี่ยน

**ค่า lookup เดิมผ่านเสมอ:** ถ้าพนักงานมี `genderId` / `roleId` / `organizationId` เก่าที่ไม่อยู่ในตารางแล้ว
ส่งค่าเดิมกลับมาได้ (บันทึกฟอร์มโดยไม่แก้ช่องนั้นไม่ error) แต่เปลี่ยนเป็น id อื่นที่ไม่มีอยู่ = 400

### 2.2 วันที่: GET ให้ข้อความแบบเก่า แต่ PUT รับ ISO

- `GetEmployeeById` ส่งวันที่เป็นข้อความ **เดือนขึ้นก่อน** เช่น `05/26/2026 10:28` หรือ `5/25/2036 0:00`
- `UpdateEmployee` รับ **ISO 8601 เวลาไทย** `yyyy-MM-ddTHH:mm:ss` (ไม่มี `Z` / offset) เหมือน `AddEmployee`
- **ส่ง object จาก GET กลับไปตรง ๆ จะได้ 400** ที่ `errors["$.birthdate"]` ต้องแปลงก่อน:
  `toApiDateTime(parseLegacyDateTime(text))` (สองฟังก์ชันนี้มีใน `lib/date/thai.ts` แล้ว) แปลงไม่ได้ = ส่ง `null`
- backend เก็บกลับเป็นรูปแบบเก่า `MM/dd/yyyy HH:mm` เสมอ ค่าที่ไม่ได้เติม 0 (`5/25/2036 0:00`) จะกลายเป็น `05/25/2036 00:00` วันเดียวกัน

### 2.3 ตัวอย่าง

```http
PUT /UserManagement/UpdateEmployee?id=A279A78DFDF442F6B6CD1D2BE13555B4
Content-Type: application/json
Authorization: Bearer <token>

{
  "genderId": "C833A9E6D354B2AC350A50CFB41852A8",
  "salutationTh": "นาย",
  "firstnameTh": "สมชาย",
  "lastnameTh": "ใจดี",
  "salutationEn": "Mr.",
  "firstnameEn": "Somchai",
  "lastnameEn": "Jaidee",
  "birthdate": "1990-05-26T00:00:00",
  "contactDetail": "0812345678",
  "position": "เจ้าหน้าที่",
  "dateHire": "2026-05-26T10:28:00",
  "dateExpire": null,
  "roleId": "1CE9D7882842E515C9292D42A3CC8E2F",
  "organizationId": "",
  "defaultLanguage": "T",
  "defaultRowPerPage": 20,
  "isEnable": "T",
  "groupIds": ["5", "70"]
}
```

### 2.4 กลุ่ม (`groupIds`)

หนึ่งคนมีได้หลายกลุ่ม และไม่มีกลุ่มก็ได้ ค่าเริ่มต้นของฟอร์มมาจาก `groups` ของ `GetEmployeeById` ตัวเลือกมาจาก
`GET /ListOfValues/GetEmployeeGroup` ([GetEmployeeGroup.md](GetEmployeeGroup.md))

| ส่ง | ผล |
|---|---|
| ไม่ส่ง / `null` | คงกลุ่มเดิม |
| `[]` | **เอาออกทุกกลุ่ม** |
| `["5", "70"]` | เหลือแค่สองกลุ่มนี้ |

- ส่งเป็น **string** ตาม `id` ที่ได้ (ส่งตัวเลข `[5]` = 400) ซ้ำได้ ระบบตัดให้
- กลุ่มที่**เพิ่มใหม่**ต้องอยู่ใน `GetEmployeeGroup` ไม่งั้น 400 `errors.GroupIds` และไม่มีอะไรถูกบันทึก
- กลุ่มที่**มีอยู่แล้ว**ส่งกลับมาได้เสมอ แม้ถูกปิดไปแล้ว กลุ่มแบบนี้ไม่อยู่ใน `GetEmployeeGroup`
  ให้ต่อท้ายตัวเลือกเป็น "(ค่าเดิม)" แบบเดียวกับเพศ/บทบาท **อย่าตัดทิ้งเอง** เพราะเอาออกแล้วเลือกกลับไม่ได้
  (ดูจากการไม่อยู่ใน `GetEmployeeGroup` อย่าดูจาก `isEnable` อย่างเดียว กลุ่มย่อยที่กลุ่มหลักปิดมี `isEnable: "T"`)
- **มีผลทันทีกับ:** drop-down ผู้รับงาน (`GetEmployeeByGroup`) และรายงาน 05/06 ซึ่งดูกลุ่ม**ปัจจุบัน** ตัวเลขย้อนหลังจึงเปลี่ยนได้
- หน้า `/profile` ควร**แสดงกลุ่มอย่างเดียว** ไม่ส่ง `groupIds`
- `AddEmployee` รับ `groupIds` เหมือนกัน ไม่ส่ง / `null` / `[]` = ไม่มีกลุ่ม

---

## 3. Response

| HTTP | เมื่อไร | Body |
|---|---|---|
| 200 | บันทึกสำเร็จ | พนักงานหลังแก้ **รูปแบบเดียวกับ `GetEmployeeById`** (ไม่มีรหัสผ่าน วันที่เป็นข้อความแบบเก่า) |
| 400 | ไม่ส่ง `id`, ขาด field บังคับ, ยาวเกิน, `defaultLanguage` / `isEnable` ไม่ใช่ค่าที่กำหนด, `defaultRowPerPage` นอกช่วง, id ของ lookup ไม่มีอยู่, กลุ่มใน `groupIds` เลือกไม่ได้, วันที่ไม่ใช่ ISO, **ปิดใช้งานบัญชีของตัวเอง**, JSON ผิดรูป | ProblemDetails (`errors.<Field>`) |
| 401 | ไม่มี token, token หมดอายุ หรือ logout แล้ว | ว่าง |
| 403 | ไม่มีสิทธิ์แก้คนอื่น, เปลี่ยนบทบาทของตัวเอง หรือตั้งบทบาทที่ชั้นความลับสูงกว่าตัวเอง (ไม่มีอะไรถูกบันทึก) | `{ "statusCode": 403, "message": "…" }` แสดง `message` ได้ |
| 404 | ไม่มีพนักงาน `id` นี้ | `{ "statusCode": 404, "message": "ไม่พบข้อมูลพนักงาน" }` |
| 500 | ข้อผิดพลาดฝั่ง server | อย่าพึ่งรูปแบบ |

ตัวอย่าง 400 (ข้อความเป็นภาษาอังกฤษ ไม่ควรแสดงให้ผู้ใช้ตรง ๆ ให้ map จากชื่อ field):

```json
{
  "status": 400,
  "errors": {
    "FirstnameTh": ["The FirstnameTh field is required."],
    "GenderId": ["No TblGender row with Id 'NOPE'."],
    "IsEnable": ["You cannot disable your own account."]
  }
}
```

---

## 4. ข้อควรรู้ (ณ 24 ธ.ค. 2026)

| เรื่อง | ผลกับ frontend |
|---|---|
| **แก้คนอื่น** | ต้องมีสิทธิ์หน้า `Employee` (`isUpdate`) ไม่มี = 403 เมื่อเปิด `Permissions:Enforce` ([Permission.md](Permission.md)) |
| **แก้ตัวเองโดยไม่มีสิทธิ์หน้านั้น** (หน้า `/profile`) | บันทึกเฉพาะเพศ คำนำหน้า ชื่อ วันเกิด ข้อมูลติดต่อ ตำแหน่ง ภาษา และจำนวนแถวต่อหน้า ส่วน `roleId`, `organizationId`, `dateHire`, `dateExpire`, `isEnable`, `groupIds` ที่ส่งมา**ไม่มีผล** ได้ 200 และค่าเดิมคงอยู่ จึงส่งทั้งก้อนแบบเดิมได้ ควรทำช่องเหล่านี้เป็นอ่านอย่างเดียว |
| **เปลี่ยนบทบาทของตัวเองไม่ได้** | คนที่มีสิทธิ์หน้า `Employee` ก็ได้ 403 |
| **ตั้งบทบาทให้คนอื่น** | ชั้นความลับของบทบาทต้องไม่สูงกว่าบทบาทของผู้แก้ ไม่งั้น 403 ใช้ `ListOfValues/GetRole?assignable=true` เป็นตัวเลือก (`AddEmployee` ใช้กฎเดียวกัน) ส่งบทบาทเดิมกลับมาผ่านเสมอ |
| **เปลี่ยนบทบาท = ออกจากระบบ** | session ทุกเครื่องของพนักงานคนนั้นจบทันที คำขอถัดไปได้ 401 |
| **ปิดใช้งาน = `isEnable: "F"`** | ไม่มี endpoint ลบพนักงาน คนที่ปิดแล้ว login ไม่ได้ แต่ยังเปิดดูด้วย `GetEmployeeById` และเปิดกลับได้ (หายจาก `ListOfValues/GetEmployee` ซึ่งให้เฉพาะคนที่เปิดใช้งาน) |
| **ปิดบัญชีตัวเองไม่ได้** | ส่ง `isEnable: "F"` กับ `id` ของคนที่ login อยู่ = 400 ควร disable ช่องนี้เมื่อแก้ตัวเอง |
| **มีผลตอน login ครั้งถัดไป** | ปิดใช้งาน / เปลี่ยน `dateExpire` ไม่ตัด session ที่ใช้อยู่ token เดิมยังใช้ได้จนหมดอายุ |
| **ไม่มีตรวจการแก้ชนกัน** | สองคนแก้คนเดียวกันพร้อมกัน คนที่บันทึกทีหลังทับของคนแรก |
| **ข้อความไม่ถูกตัดช่องว่าง** | ตัดช่องว่างหน้า/หลังก่อนส่ง |
| **ชื่อผู้ใช้ / รหัสผ่าน / รูป** | ยังไม่มี endpoint แก้ แสดง `userName` เป็นช่องอ่านอย่างเดียว |

---

## 5. โค้ดตัวอย่าง (Next.js + TypeScript)

```ts
// EmployeeResponse มีอยู่แล้วใน types/employee.ts
import { parseLegacyDateTime, toApiDateTime } from "@/lib/date/thai";

export interface UpdateEmployeeBody {
  genderId: string;
  salutationTh: string | null; firstnameTh: string; lastnameTh: string | null;
  salutationEn: string | null; firstnameEn: string | null; lastnameEn: string | null;
  birthdate: string | null; contactDetail: string | null; position: string | null;
  dateHire: string | null; dateExpire: string | null;
  roleId: string; organizationId: string | null;
  defaultLanguage: "T" | "E"; defaultRowPerPage: number; isEnable: "T" | "F";
  groupIds?: string[] | null; // ไม่ส่ง / null = คงกลุ่มเดิม
}

/** ข้อความวันที่แบบเก่า → ISO ที่ PUT รับ; ว่างหรืออ่านไม่ได้ = null */
const legacyToIso = (text: string | null) => {
  const d = parseLegacyDateTime(text);
  return d ? toApiDateTime(d) : null;
};

/** เอาข้อมูลจาก GetEmployeeById มาเป็นค่าเริ่มต้นของฟอร์ม ให้ทุก field ครบ */
export function toUpdateBody(e: EmployeeResponse): UpdateEmployeeBody {
  return {
    genderId: e.genderId ?? "",
    salutationTh: e.salutationTh, firstnameTh: e.firstnameTh ?? "", lastnameTh: e.lastnameTh,
    salutationEn: e.salutationEn, firstnameEn: e.firstnameEn, lastnameEn: e.lastnameEn,
    birthdate: legacyToIso(e.birthdate), contactDetail: e.contactDetail, position: e.position,
    dateHire: legacyToIso(e.dateHire), dateExpire: legacyToIso(e.dateExpire),
    roleId: e.roleId ?? "", organizationId: e.organizationId,
    defaultLanguage: e.defaultLanguage === "E" ? "E" : "T",
    defaultRowPerPage: Number(e.defaultRowPerPage) || 100,
    isEnable: e.isEnable === "F" ? "F" : "T",
  };
}

export async function updateEmployee(
  id: string,
  body: UpdateEmployeeBody,
  opts: { token: string; signal?: AbortSignal },
): Promise<EmployeeResponse> {
  const res = await fetch(`/api/backend/UserManagement/UpdateEmployee?id=${encodeURIComponent(id)}`, {
    method: "PUT",
    headers: { Authorization: `Bearer ${opts.token}`, "Content-Type": "application/json" },
    body: JSON.stringify(body),
    signal: opts.signal,
  });
  if (res.ok) return res.json();
  if (res.status === 400) throw new Error("ข้อมูลไม่ถูกต้อง กรุณาตรวจสอบ");
  if (res.status === 401) throw new Error("กรุณาเข้าสู่ระบบใหม่");
  if (res.status === 403) throw new Error((await res.json()).message);
  if (res.status === 404) throw new Error("ไม่พบข้อมูลพนักงาน");
  throw new Error("บันทึกข้อมูลพนักงานไม่สำเร็จ");
}
```

> `toUpdateBody` ส่ง `isEnable` เดิมกลับไป คนที่ปิดใช้งานอยู่จึงไม่ถูกเปิดกลับโดยไม่ตั้งใจ
